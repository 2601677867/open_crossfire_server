using System;
using System.Threading;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Packet;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.MgmtNetworkHandler.Logic_GameMgmt
{
    [PacketImpl(0x02, 0x03, 0x00, 2)]
    public class GAME_MGMT_STARTING_GAME_RESULT : IPacketImplement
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
            var GMSIP_Section1 = pPackage.ReadByte();
            var GMSIP_Section2 = pPackage.ReadByte();
            var GMSIP_Section3 = pPackage.ReadByte();
            var GMSIP_Section4 = pPackage.ReadByte();
            
            var mmKey = pPackage.ReadUInt();
            var nChannel = pPackage.ReadUShort();
            var nRoom = pPackage.ReadUShort();
            var AppPort = pPackage.ReadUInt();
            var AppIP_Section1 = pPackage.ReadByte();
            var AppIP_Section2 = pPackage.ReadByte();
            var AppIP_Section3 = pPackage.ReadByte();
            var AppIP_Section4 = pPackage.ReadByte();
            var unk4 = pPackage.ReadUInt();
            var result = pPackage.ReadUInt();
            
            CServerLog.GetLogger().info($"MGMT_STARTING_GAME_RESULT" +
                                        $" gmsIP {GMSIP_Section1}.{GMSIP_Section2}.{GMSIP_Section3}.{GMSIP_Section4}" +
                                        $" appIP {AppIP_Section1}.{AppIP_Section2}.{AppIP_Section3}.{AppIP_Section4}" +
                                        $" appPort {AppPort}" +
                                        $" eResult {result}");

            var pRoomInfo = CRoomManager.GetRoomInfo(nChannel, nRoom);
            
            CRoomManager.SetStarted(nChannel, nRoom);
            //pRoomInfo.bStarted = true;
                
            // broadcast to others that the room has started (channel)
            var packet = new CPacket(0x01, 0x52, 0x00);
            packet.WriteInt((int) CHANNELROOM.CHANNELROOM_CHANGE);
            CSharedMethod.AddRoomInfo(ref packet, pRoomInfo, (short)nRoom);
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var pPlayer = (CMMUserContext) userTokenBase;
                if (pPlayer.tStatInfo.nChannelID == nChannel && 
                    pPlayer.tStatInfo.nRoomID == -1)
                    CServer.SendMessage(pPlayer, packet);
            }


            CServerLog.GetLogger().info($"[T_HOST_START_QUEUE] HOST STARTED!!! / Host = {pRoomInfo.m_pHost.tStatInfo.lUSN}");

            var LastResult = 0;
            
            if (result != 0)
            {
                CServerLog.GetLogger().info($"MGMT_STARTING_GAME_RESULT Error / Host = {pRoomInfo.m_pHost.tStatInfo.lUSN}");
                LastResult = -1;
            }

            if (LastResult != 0)
            {
                CServerLog.GetLogger().info($"[T_HOST_START_QUEUE] HOST START FAILED!!!" +
                                            $" / Result {LastResult}," +
                                            $" Host = {pRoomInfo.m_pHost.tStatInfo.lUSN}");
                CServerLog.GetLogger().warn($"[T_HOST_START_QUEUE] HOST START FAILED!!!" +
                                            $" / Result {LastResult}," +
                                            $" Host = {pRoomInfo.m_pHost.tStatInfo.lUSN}");
            }

            if (AppIP_Section1 == 127 && AppIP_Section2 == 0 && AppIP_Section3 == 0 && AppIP_Section4 == 1)
            {
                SendHostStartInfoToPlayer(AppPort, 
                    GMSIP_Section1, GMSIP_Section2, GMSIP_Section3,
                    GMSIP_Section4, pRoomInfo);
                return;
            }
            
            SendHostStartInfoToPlayer(AppPort, AppIP_Section1, AppIP_Section2, AppIP_Section3, AppIP_Section4, pRoomInfo);
        }
        
        #endregion

        #region Send Result

        private void SendHostStartInfoToPlayer(uint AppPort,
            byte AppIP_Section1, byte AppIP_Section2, byte AppIP_Section3, byte AppIP_Section4, CRoom pRoomInfo)
        {
            try
            {
                //pRoomInfo.m_nAppPort = AppPort;
                //pRoomInfo.m_gAppIPs[0] = AppIP_Section1;
                //pRoomInfo.m_gAppIPs[1] = AppIP_Section2;
                //pRoomInfo.m_gAppIPs[2] = AppIP_Section3;
                //pRoomInfo.m_gAppIPs[3] = AppIP_Section4;
                
                // PROTO_GAMESERVER_INFO
                var HostInfoPacket = new CPacket(0x01, 0x44, 0x00);
                
                HostInfoPacket.WriteByte(1);
                
                HostInfoPacket.WriteUInt(AppPort);
                
                HostInfoPacket.WriteByte(AppIP_Section1);
                HostInfoPacket.WriteByte(AppIP_Section2);
                HostInfoPacket.WriteByte(AppIP_Section3);
                HostInfoPacket.WriteByte(AppIP_Section4);

                HostInfoPacket.WriteShort(pRoomInfo.m_nMapIndex);
                HostInfoPacket.WriteInt(0);  // sHostTeam & sHostIndex, or -1
                
                HostInfoPacket.WriteInt(0); 
                // if roundtype = 2, && >= 5 then will fail, rankmatch reconnect current match status? // nGhostPlayCnt...
                
                HostInfoPacket.WriteByte(0); // RankMatchMode
                
                HostInfoPacket.WriteBytes(0, 96);
                
                HostInfoPacket.WriteString("1000000000000", 16); // GameLogSerial

                // PROTO_ROOM_BOSSCHANGE
                var packet3 = new CPacket(0x01, 0x4f, 0x00);
                packet3.WriteByte(pRoomInfo.m_pHost.tStatInfo.nTeamIndex); // iTeamIndex
                packet3.WriteInt(pRoomInfo.m_pHost.tStatInfo.nSlotIndex); // iBossIndex

                lock (pRoomInfo.m_gStartPendingPlayers) lock (pRoomInfo.m_gPlayers)
                {
                    foreach (var pToken in pRoomInfo.m_gPlayers) // confirmed
                    {
                        if (pToken == null) continue;

                        if (pToken.tStatInfo.lUSN != -1)
                        {
                            CServer.SendMessage(pToken, packet3);
                        }
                    }
                    
                    foreach (var pPreparedConn in pRoomInfo.m_gStartPendingPlayers)
                    {
                        if (pPreparedConn.cContext == null) continue;

                        if (pPreparedConn.cContext.tStatInfo.lUSN != -1)
                        {
                            CServer.SendMessage(pPreparedConn.cContext, HostInfoPacket);
                        }
                        
                        CBuddyUtil.SendUserLocationChangedInternalPacket(pPreparedConn.cContext);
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