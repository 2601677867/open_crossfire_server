using System;
using System.Diagnostics;
using cf_gamesrv.Log;
using cf_gamesrv.MgmtNetworkHandler;
using cf_gamesrv.NetworkHandler;
using Network.Client;
using Network.Packet;
using Network.ProtocolStruct.Host;

using static Network.Protocol.P_SZ;
using static Network.Protocol.GMS_PK;

namespace cf_gamesrv.Util
{
    public class CGMSConnHandler
    {
        private readonly CGameServerClient m_client;
        private readonly byte m_byIndex;
        private PROTO_FINISHED_GAME m_tFinishedGameBuffer;
        
        public int m_iHeartbeatCount;
        public int m_iLastTicks;

        public CGMSConnHandler(byte byIndex, string szAddress, ushort usPort)
        {
            m_byIndex = byIndex;
            m_client = new CGameServerClient(szAddress, usPort);
            m_client.ConnectedEvent += OnConnected;
            m_client.ConnectionBrokenEvent += OnDisconnected;
            m_client.ReceiveClientDataEvent += NetworkMsg;
            
            m_iHeartbeatCount = 0;
            m_iLastTicks = 0;
            m_tFinishedGameBuffer = new PROTO_FINISHED_GAME();
            m_tFinishedGameBuffer.aUserStat = new PROTO_USER_STAT[SF_MAX_USER_IN_ROOM];
        }

        private void NetworkMsg(byte[] buff, double recv_time)
        {
            var cPacket = new CPacket(buff);

            if (cPacket.GetFirstClass() != PROTOCOL_MM)
            {
                CServerLog.GetLogger().info("[CGMSConnHandler::NetworkMsg][This is not GMS packet]");
                return;
            }

            if (cPacket.GetSecondClass() == PROTOCOL_GMGMT_HEARTBEAT)
            {
                m_iHeartbeatCount = 0;
                return;
            }
            
            cPacket.SetThirdClass(m_byIndex);

            try
            {
                var swProcessTime = new Stopwatch();

                swProcessTime.Reset();
                swProcessTime.Start();
                var szProtoName = CGameMgmtNetworkHandler.OnReceive(cPacket);
                swProcessTime.Stop();

                if (szProtoName != null)
                {
                    CServerLog.GetLogger().packet_info(
                        szProtoName, 
                        m_client.GetAddress(),
                        m_client.GetPort(), 
                        (int) m_client.GetHandle(),
                        recv_time, 
                        swProcessTime.Elapsed.TotalSeconds,
                        cPacket.GetFirstClass(), 
                        cPacket.GetSecondClass());
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        private void OnDisconnected()
        {
            CServerLog.GetLogger().info("GMS{0} disconnected", m_byIndex);
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM);
            cPacket.SetSecondClass(PROTOCOL_MM_SECOND_255);
            CGameMgmtNetworkHandler.OnReceive(cPacket); // -> async...
        }
        
        private void OnConnected()
        {
            CServerLog.GetLogger().info("GMS{0} Connected", m_byIndex);
            
            var tNotify = new PROTO_GMGMT_NOTIFY_IAMMMSERVER();
            tNotify.m_nServerNumber = CMainServer.GetServerNumber();
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM);
            cPacket.SetSecondClass(PROTOCOL_GMGMT_NOTIFY_IAMMMSERVER);
            cPacket.CopyToUserDataArea(tNotify);
            Send(cPacket);
            
            m_iLastTicks = 0;
            m_iHeartbeatCount = 0;
        }

        public string GetAddress()
        {
            return m_client.GetAddress();
        }
        
        public int GetPort()
        {
            return m_client.GetPort();
        }

        public bool Connect()
        {
            return m_client.Connect();
        }

        public bool IsConnected()
        {
            return m_client.IsRunning();
        }
        
        public bool Send(CPacket cPacket)
        {
            return m_client.SendPacket(cPacket);
        }

        public void CloseSocket()
        { 
            m_client.Disconnect();
        }
        
        public bool IsFinishedGamePacketValid()
        {
            return m_tFinishedGameBuffer.tProtoFinishedGameHead.byCurrentUserCount == SF_MAX_USER_IN_ROOM;
        }
        
        public ref PROTO_FINISHED_GAME GetProtoFinishedGame()
        {
            return ref m_tFinishedGameBuffer;
        }
        
        private bool CopyProtoFinishedGameHead(CPacket cPacket)
        {
            return cPacket.CopyFromUserDataArea(
                ref m_tFinishedGameBuffer.tProtoFinishedGameHead,
                cPacket.GetReceivedSize());
        }
        
        private bool CopyProtoFinishedGameBody(CPacket cPacket)
        {
            var tFinishedGameUser = new PROTO_GMGMT_FINISHED_GAME_BODY();
            if (!cPacket.CopyFromUserDataArea(ref tFinishedGameUser, cPacket.GetReceivedSize())) return false;

            if (m_tFinishedGameBuffer.tProtoFinishedGameHead.nChannelNumber != tFinishedGameUser.nChannelNumber
                || m_tFinishedGameBuffer.tProtoFinishedGameHead.nRoomNumber != tFinishedGameUser.nRoomNumber)
            {
                CServerLog.GetLogger().error(
                    "Different Room Info ({0},{1}, {2}, {3})",
                    m_tFinishedGameBuffer.tProtoFinishedGameHead.nChannelNumber,
                    tFinishedGameUser.nChannelNumber,
                    m_tFinishedGameBuffer.tProtoFinishedGameHead.nRoomNumber,
                    tFinishedGameUser.nRoomNumber);
                return false;
            }

            if (tFinishedGameUser.byUserCount + m_tFinishedGameBuffer.tProtoFinishedGameHead.byCurrentUserCount > 
                SF_MAX_USER_IN_ROOM)
            {
                CServerLog.GetLogger().error(
                    "User Count OverFlow ({0},{1})", 
                    m_tFinishedGameBuffer.tProtoFinishedGameHead.byCurrentUserCount, 
                    tFinishedGameUser.byUserCount);
                return false;
            }

            m_tFinishedGameBuffer.aUserStat[m_tFinishedGameBuffer.tProtoFinishedGameHead.byCurrentUserCount] 
                = tFinishedGameUser.tUserStat;

            m_tFinishedGameBuffer.tProtoFinishedGameHead.byCurrentUserCount += tFinishedGameUser.byUserCount;
            
            return true;
        }
        
        public bool CopyProtoFinishedGame(CPacket cPacket)
        {
            if (cPacket.GetSecondClass() == PROTOCOL_GMGMT_GAMEFINISHED_HEAD)
                return CopyProtoFinishedGameHead(cPacket);
            if (cPacket.GetSecondClass() == PROTOCOL_GMGMT_GAMEFINISHED_BODY)
                return CopyProtoFinishedGameBody(cPacket);

            CServerLog.GetLogger().error("GMGMT_GAMEFINISHED Not Define Third Code({0})", cPacket.GetThirdClass());
            return true;
        }

        public void ProcessGameFinished(ref PROTO_FINISHED_GAME tFinishedGame)
        {
            if (tFinishedGame.tProtoFinishedGameHead.nChannelNumber >= 0 &&
                tFinishedGame.tProtoFinishedGameHead.nChannelNumber < MM_CHANNEL_MAX_COUNT &&
                tFinishedGame.tProtoFinishedGameHead.nRoomNumber >= 0 &&
                tFinishedGame.tProtoFinishedGameHead.nRoomNumber < MM_CHANNEL_MAX_ROOM)
            {
                CBaseGameNetworkHandler.ProcessGameEnded(
                    tFinishedGame.tProtoFinishedGameHead.nChannelNumber,
                    tFinishedGame.tProtoFinishedGameHead.nRoomNumber,
                    ref tFinishedGame.tProtoFinishedGameHead,
                    ref tFinishedGame.aUserStat,
                    -1);
            }
            else
            {
                CServerLog.GetLogger().error(
                    "[GMGMT_GAMEFINISHED]Invalid Channel/Room : {0} {1}",
                    tFinishedGame.tProtoFinishedGameHead.nChannelNumber,
                    tFinishedGame.tProtoFinishedGameHead.nRoomNumber);
            }
        }
    }
}