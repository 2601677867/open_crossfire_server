using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x3c, 0x00)]
    public class ROOM_TEAM_CHANGE : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }

        public void ProcessPacket(byte[] buff, CMMUserContext token)
        {
            //if (buff.Length != ?) { SetLastResult(EPacketError.INCORRECT_PACKET_LENGTH); return; }
            if (token.tStatInfo.nUserID == -1)
            {
                return;
            }

            try
            {
                __DoInternalProcessPacket(new CBufferReader(buff), token);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                SendSwapResult(2, 0, 0, token);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            if (token.tStatInfo.nRoomID < 0 || token.tStatInfo.nChannelID < 0)
            {
                CServerLog.GetLogger().warn($"TEAM_CHANGE ROOM NOT EXIST nRoomID {token.tStatInfo.nRoomID} nChannelID {token.tStatInfo.nChannelID}");
                return;
            }

            // one team mode has only one side
            if (CRoomManager.IsOneTeamMode(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID))
            {
                return;
            }
            
            var nTeamIndex = pPackage.ReadShort(); // 0 = BL, 1 = GR
            var nSlotIndex = pPackage.ReadShort();
            
            if (CRoomManager.IsSimMode(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID))
            {
                var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
                
                // ensure it's host doing
                if (pRoomInfo.m_pHost.tStatInfo.nUserID != token.tStatInfo.nUserID)
                {
                    return;
                }
                
                var nSimSwapResult = CRoomManager.SwapOneSideSimModePlayer(token, nTeamIndex, nSlotIndex);

                if (nSimSwapResult != 0)
                {
                    SendSimSwapResult(pRoomInfo, 1, 0, 0, token);
                    return;
                }

                SendSimSwapResult(pRoomInfo, 0, nTeamIndex, nTeamIndex, token);

                return;
            }

            // if nTeamIndex == current player teamindex, do not swap
            if (token.tStatInfo.nTeamIndex == nTeamIndex)
            {
                SendSwapResult(1, 0, 0, token);
                return;
            }
            
            if (nTeamIndex != 0 && nTeamIndex != 1)
            {
                CServerLog.GetLogger().info($"!Invalid team index {nTeamIndex} / USN {token.tStatInfo.nUserID}");
                SendSwapResult(1, 0, 0, token);
                return;
            }
            if (!(nSlotIndex >= 0 && nSlotIndex <= 15))
            {
                CServerLog.GetLogger().info($"!Invalid sit index {nSlotIndex} / USN {token.tStatInfo.nUserID}");
                SendSwapResult(1, 0, 0, token);
                return;
            }

            var nResult = CRoomManager.SwapPlayer(token, nTeamIndex, nSlotIndex);

            if (nResult != 0)
            {
                SendSwapResult(nResult, 0, 0, token); // failed
                return;
            }
            
            token.tStatInfo.nTeamIndex = (byte)nTeamIndex;
            token.tStatInfo.nSlotIndex = (byte)nSlotIndex;

            CServerLog.GetLogger().info($"Change team {nTeamIndex} {nSlotIndex} / USN {token.tStatInfo.nUserID}");
                
            SendSwapResult(0, nTeamIndex, nSlotIndex, token);
        }
        
        #endregion

        #region Send Result
        
        private void SendSimSwapResult(CRoom pRoomInfo, int result, short nNewTeamIndex, short nNewSlotIndex, CMMUserContext token)
        {
            try
            {
                if (result != 0)
                {
                    var ErrPacket = new CPacketWriter(0x01, 0x70, 0x00);
                    ErrPacket.WriteInt(result);
                    //ErrPacket.WriteInt(0);
                    CServer.SendMessage(token, ErrPacket);

                    return;
                }

                // send to same room player
                var packet = new CPacketWriter(0x01, 0x70, 0x00);
                packet.WriteInt(result);
                
                lock (pRoomInfo.m_gPlayers)
                {
                    for (var i = 0; i < 16; i++)
                    {
                        var nTeamIndex = (byte)(i / 8);
                        var userToken = pRoomInfo.m_gPlayers[i];
                        if (userToken == null)
                        {
                            CSharedMethod.AddEmptyPlayerRoomInfo(ref packet);
                        }
                        else if (pRoomInfo.m_pHost.tStatInfo.nUserID == userToken.tStatInfo.nUserID)
                        {
                            CSharedMethod.AddPlayerRoomInfo(ref packet, userToken, nTeamIndex, 1);
                        }
                        else if (userToken.tStatInfo.nUserID == -1)
                        {
                            CSharedMethod.AddBotRoomInfo(ref packet, nTeamIndex);
                        }
                        else
                        {
                            CSharedMethod.AddPlayerRoomInfo(ref packet, userToken, nTeamIndex, 0);
                        }
                    }
                }
                
                //packet.WriteInt(0); // count

                CRoomUtil.BroadcastToRoomPlayers(packet, token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        private void SendSwapResult(int result, short nTeamIndex, short nSlotIndex, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x3d, 0x00);
                packet.WriteInt(result);
                packet.WriteShort(nSlotIndex);
                packet.WriteByte(0); // bObserverState
                
                //packet.WriteShort(0);
                CServer.SendMessage(token, packet);

                if (result != 0) return;
                
                // send to same room player
                // PROTO_CHANGE_TEAMINDEX
                packet = new CPacketWriter(0x01, 0x55, 0x00);
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteShort(nTeamIndex);
                packet.WriteShort(nSlotIndex);
                packet.WriteShort(0);

                CRoomUtil.BroadcastToRoomPlayers(packet, token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, token.tStatInfo.nUserID);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}