using System;
using System.Threading;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Packet;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.MgmtNetworkHandler.Logic_GameMgmt
{
    [PacketImpl(0x10, 0x02, 0x00, 2)]
    public class GAME_MGMT_UPDATE_CHARACTER_STAT : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }
        
        public static Thread TimeOutThread;

        public void ProcessPacket(byte[] buff, CMMUserContext token)
        {
            //if (buff.Length != 4) { SetLastResult(EPacketError.INCORRECT_PACKET_LENGTH); return; }
            //if (?) { SetLastResult(EPacketError.UNAUTHORIZED); return; }

            try
            {
                __DoInternalProcessPacket(new CBufferReader(buff));
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                //SendResultPacket(EResponse.ERROR);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage)
        {
            pPackage.ReadInt();
            var nChannelID = pPackage.ReadUShort();
            var nRoomID = pPackage.ReadUShort();
            var nUSN = pPackage.ReadInt();
            pPackage.Skip(1444);
            var nExp = pPackage.ReadUInt();

            var pRoomInfo = CRoomManager.GetRoomInfo(nChannelID, nRoomID);
            
            CMMUserContext pCorrectUserToken = null;
            foreach (var conn in pRoomInfo.m_gPlayers)
            {
                if (conn != null && conn.tStatInfo.lUSN == nUSN)
                {
                    pCorrectUserToken = conn;
                }
            }

            if (pCorrectUserToken == null)
            {
                CServerLog.GetLogger().warn("GAME_MGMT_UPDATE_CHARACTER_STAT pCorrectUserToken == NULL!!");
                return;
            }

            //SendUpdatedResultToRoom(nUSN, pRoomInfo);
        }
        
        #endregion

        #region Send Result

        private void SendUpdatedResultToRoom(int nUSN, CRoom pRoomInfo)
        {
            try
            {
                foreach (var conn in pRoomInfo.m_gPlayers)
                {
                    if (conn == null || conn.tStatInfo.lUSN != nUSN) continue;
                    
                    if (conn.tStatInfo.bJoined)
                    {
                        conn.tStatInfo.bJoined = false;
                        conn.tStatInfo.bPrepared = false;

                        //if (pRoomInfo.m_pHost.iPlayer.nUSN == conn.iPlayer.nUSN) continue;
                        
                        var packet2 = new CPacket(0x01, 0x58, 0x00); // PROTO_CHANGE_PLAY
                        packet2.WriteString(conn.tStatInfo.szCallName, 13); // NickName
                        packet2.WriteByte(0); // 1 = ingame, 0 = normal
                        
                        //var packet3 = new CPacket(0x0a, 0x33, 0x0c);
                        //packet3.WriteInt(1);

                        foreach (var conn2 in pRoomInfo.m_gPlayers) // send to all
                        {
                            if (conn2 == null || conn2.tStatInfo.lUSN < 0 || conn.tStatInfo.lUSN == conn2.tStatInfo.lUSN)
                                continue;
                            CServerLog.GetLogger().info($"Notify {conn.tStatInfo.szCallName} Quit Game Packet to {conn2.tStatInfo.szCallName}");
                            CServer.SendMessage(conn2, packet2);
                            //CServer.SendMessage(conn2, packet3);
                        }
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