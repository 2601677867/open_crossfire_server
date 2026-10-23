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
    [PacketImpl(0x10, 0x00, 0x00, 2)]
    public class GAME_MGMT_KICK_USER : IPacketImplement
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
            var nNewState = pPackage.ReadInt(); // 10???
            var nChannelID = pPackage.ReadShort(); 
            var nRoomID = pPackage.ReadShort(); 
            var nUSN = pPackage.ReadInt();
            var nUnk2 = pPackage.ReadInt(); // 0
            var nUnk3 = pPackage.ReadInt(); // 0
            var nUnk4 = pPackage.ReadInt(); // 0

            CServerLog.GetLogger().debug(CServer.ByteArr2Hex(pPackage.GetData()));
            // for debug purposes
            CServerLog.GetLogger().debug($"{nNewState} {nUnk2} {nUnk3} {nUnk4}");
            
            if (nRoomID == -1) // probably game end
            {
                return;
            }

            var pRoomInfo = CRoomManager.GetRoomInfo(nChannelID, nRoomID);
            SendUpdatedResultToRoom(nUSN, pRoomInfo);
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

                    if (!conn.tStatInfo.bJoined) continue;
                    
                    conn.tStatInfo.bJoined = false;
                    conn.tStatInfo.bPrepared = false;

                    if (pRoomInfo.m_pHost.tStatInfo.lUSN == conn.tStatInfo.lUSN) continue;
                        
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
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}