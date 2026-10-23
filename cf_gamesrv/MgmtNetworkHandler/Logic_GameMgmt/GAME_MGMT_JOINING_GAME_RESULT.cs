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
    [PacketImpl(0x02, 0x0a, 0x00, 2)]
    public class GAME_MGMT_JOINING_GAME_RESULT : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }
        
        public enum JOIN_HOST_RESULT
        {
            JOINHOST_SUCCESS,
            JOINHOST_FAILED,
            JOINHOST_UNKNOWNERROR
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
            var GMSIP_Section1 = pPackage.ReadByte();
            var GMSIP_Section2 = pPackage.ReadByte();
            var GMSIP_Section3 = pPackage.ReadByte();
            var GMSIP_Section4 = pPackage.ReadByte();
            
            var mmKey = pPackage.ReadUInt();
            var nChannel = pPackage.ReadUShort();
            var nRoom = pPackage.ReadUShort();
            var nUSN = pPackage.ReadInt();
            var AppPort = pPackage.ReadUInt();
            var AppIP_Section1 = pPackage.ReadByte();
            var AppIP_Section2 = pPackage.ReadByte();
            var AppIP_Section3 = pPackage.ReadByte();
            var AppIP_Section4 = pPackage.ReadByte();
            var result = pPackage.ReadUInt();

            CServerLog.GetLogger().info($"INSERT_PLAYER_RESULT RECVED nUSN {nUSN} ({mmKey}, {nChannel}, {nRoom})");

            var pRoomInfo = CRoomManager.GetRoomInfo(nChannel, nRoom);

            if (result != 0)
            {
                CServerLog.GetLogger().info($"INSERT_PLAYER_RESULT Error / USN: {nUSN}");
                return;
            }

            if (AppIP_Section1 == 127 && AppIP_Section2 == 0 && AppIP_Section3 == 0 && AppIP_Section4 == 1)
            {
                SendHostStartInfoToPlayer(AppPort, 
                    GMSIP_Section1, GMSIP_Section2, GMSIP_Section3,
                    GMSIP_Section4, pRoomInfo, nUSN);
                return;
            }
            
            SendHostStartInfoToPlayer(AppPort,
                AppIP_Section1, AppIP_Section2, AppIP_Section3, AppIP_Section4, pRoomInfo, nUSN);
        }
        
        #endregion

        #region Send Result

        private void SendHostStartInfoToPlayer(uint AppPort,
            byte AppIP_Section1, byte AppIP_Section2, byte AppIP_Section3, byte AppIP_Section4, CRoom pRoomInfo,
            int nUSN)
        {
            try
            {
                CMMUserContext pCorrectUserToken = null;
                foreach (var conn in pRoomInfo.m_gPlayers)
                {
                    if (conn != null && conn.tStatInfo.lUSN == nUSN)
                    {
                        pCorrectUserToken = conn;
                    }
                }

                if (pCorrectUserToken != null)
                {
                    var packet = new CPacket(0x01, 0x9a, 0x00);
                
                    packet.WriteShort(pRoomInfo.m_nMapIndex);
                    
                    packet.WriteUInt(AppPort);

                    packet.WriteByte(AppIP_Section1);
                    packet.WriteByte(AppIP_Section2);
                    packet.WriteByte(AppIP_Section3);
                    packet.WriteByte(AppIP_Section4);

                    packet.WriteInt((int) JOIN_HOST_RESULT.JOINHOST_SUCCESS);
                    packet.WriteInt(0); // nGhostPlayCnt
                    // PROTO_MAIN_BADGE_INFO
                    packet.WriteInt(0);
                    packet.WriteInt(0);
                    
                    packet.WriteBytes(0, 1); // rankmatch
                
                    packet.WriteString("1000000000000", 16); // GameLogSerial
                    
                    CServer.SendMessage(pCorrectUserToken, packet);

                    var packet3 = new CPacket(0x01, 0x4f, 0x00);
                    packet3.WriteShort(0);
                    packet3.WriteShort(0x16b);
                    packet3.WriteShort(0);

                    //CServer.SendMessage(pCorrectUserToken, packet3);
                
                    pCorrectUserToken.tStatInfo.bJoined = true;
                    
                    // notify others user has joined

                    var packet2 = new CPacket(0x01, 0x58, 0x00); // PROTO_CHANGE_PLAY
                    packet2.WriteString(pCorrectUserToken.tStatInfo.szCallName, 13); // NickName
                    packet2.WriteByte(1);
                    
                    foreach (var conn in pRoomInfo.m_gPlayers)
                    {
                        if (conn != null && conn.tStatInfo.lUSN != -1 && conn.tStatInfo.lUSN != pCorrectUserToken.tStatInfo.lUSN)
                        {
                            CServerLog.GetLogger().info($"Notify {pCorrectUserToken.tStatInfo.szCallName} Join Game Packet to {conn.tStatInfo.szCallName}");
                            //CServer.SendMessage(conn, packet3);
                            CServer.SendMessage(conn, packet2);
                        }
                    }
                }
                else
                {
                    CServerLog.GetLogger().info("[MGMT_JOINING_GAME_RESULT] No Such USER in ROOM");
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