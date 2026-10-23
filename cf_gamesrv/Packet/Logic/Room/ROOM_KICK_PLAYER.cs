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
    [PacketImpl(0x01, 0x45, 0x00)]
    public class ROOM_KICK_PLAYER : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }
        
        private enum FORCE_ROOMLEAVE_RESULT
        {
            FROOMLEAVE_SUCCESS,
            FROOMLEAVE_WRONGUSER,
            FROOMLEAVE_NOTBOSS,
            FROOMLEAVE_WRONGTARGET,
            FROOMLEAVE_BANNED,
            FROOMLEAVE_UNKNOWNERROR,
            FROOMLEAVE_TIMEOUT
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
                //SendResultPacket(EResponse.ERROR);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            if (token.tStatInfo.nRoomID == -1)
            {
                return;
            }
            
            var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            
            var sPlayerName = pPackage.ReadString(13);
            
            // ensure it's host doing
            if (pRoomInfo.m_pHost.tStatInfo.nUserID != token.tStatInfo.nUserID)
            {
                return;
            }

            SendKickPlayer(pRoomInfo, sPlayerName, token);
        }
        
        #endregion

        #region Send Result

        private void SendKickPlayer(CRoom pRoomInfo, string sPlayerName, CMMUserContext token)
        {
            try
            {
                // leave result
                var packet = new CPacketWriter(0x01, 0x46, 0x00);
                packet.WriteInt((int) FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_BANNED);

                for (var i = 0; i < 16; i++)
                {
                    var cContext = pRoomInfo.m_gPlayers[i];
                    if (cContext != null && cContext.tStatInfo.szCallName == sPlayerName)
                    {
                        if (!pRoomInfo.AddBanUser(cContext.tStatInfo.nUserID))
                        {
                            return;
                        }
                        
                        cContext.tStatInfo.nRoomID = -1;
                        cContext.tStatInfo.bPrepared = false;
                        cContext.tStatInfo.bJoined = false;
                        cContext.tStatInfo.nRoomMemberSeq = -1;

                        lock (CSharedVariable.Channels[token.tStatInfo.nChannelID].Players)
                        {
                            CSharedVariable.Channels[token.tStatInfo.nChannelID].Players.Add(cContext);
                        }
                        
                        //CChannelUtil.NotifyPlayerEnter(cContext);
                        
                        CRoomManager.RemovePlayer(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID,
                            cContext.tStatInfo.nTeamIndex, cContext.tStatInfo.nSlotIndex);
                        CRoomUtil.NotifyRoomPlayerQuit(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID,
                            cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName);

                        CServer.SendMessage(cContext, packet);
                        
                        CBuddyUtil.OnLocalUserLocationChanged(cContext);
                    }
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}