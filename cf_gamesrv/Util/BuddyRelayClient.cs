using System;
using System.Reflection;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.NetworkHandler.Buddy;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Commons;
using Network.Client;
using Network.Packet;
using static Network.Protocol.BUDDY_PK;

namespace cf_gamesrv.Util
{
    public class CBuddyRelayClient : CSingleton<CBuddyRelayClient>
    {
        private CGameServerClient m_pClient;
        private int m_iSkipPacketCount;
        private int m_iConnectFailCount;
        private bool m_bReady;
        
        public int m_iLastSendHBTime;
        public int m_iLastRecvHBTime;
        public int m_iLastDumpTime;

        public CBuddyRelayClient()
        {
            m_pClient = null;
            m_iSkipPacketCount = 0;
            m_iConnectFailCount = 0;
            m_iLastSendHBTime = 0;
            m_iLastRecvHBTime = 0;
            m_bReady = false;
        }

        public bool IsReady()
        {
            return m_bReady;
        }
        
        public void SetReady()
        {
            m_bReady = true;
        }
        
        public void SetUnready()
        {
            m_bReady = false;
        }
        
        public void Init(string szAddr, ushort usPort, CGameServerClient.OnReceiveData eventRecv)
        {
            m_pClient = new CGameServerClient(szAddr, usPort);

            m_pClient.ReceiveClientDataEvent += eventRecv;
            m_pClient.ConnectionBrokenEvent += OnDisconnected;
        }

        public void IncreaseSkipPacketCount()
        {
            m_iSkipPacketCount++;
        }
        
        private void OnDisconnected()
        {
            CServerLog.GetLogger().info("disconnected from relay({0}:{1})", m_pClient.GetAddress(), m_pClient.GetPort());
            m_bReady = false;

            var tRelayReady = new PROTO_NEW_BUDDY_RELAY_READY()
            {
                eState = BUDDY_RELAY_READY_STATE.NOT_READY
            };
            
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var cContext = (CMMUserContext) userTokenBase;

                if (cContext.tStatInfo.nUserID == -1) continue;

                CBuddyUtil.SendMTCPacketToLocalClient(
                    cContext, PROTOCOL_NEW_BUDDY_RELAY_STARTED, tRelayReady);
            }
        }
        
        public IntPtr GetHandle()
        {
            return m_pClient.GetHandle();
        }

        public bool IsConnected()
        {
            return m_pClient.IsRunning();
        }

        private int SendPacketToRelay(CPacket cPacket)
        {
            if (cPacket.GetFirstClass() != PROTOCOL_NEW_BUDDY_MTR &&
                cPacket.GetFirstClass() != PROTOCOL_NEW_BUDDY_MTC &&
                cPacket.GetFirstClass() != PROTOCOL_NEW_BUDDY_BCAST)
            {
                CServerLog.GetLogger().info("SendPacketToRelay - first class not set to MTR or MTC!");
                return 0;
            }
            
            var bRet = m_pClient.SendPacket(cPacket);
            if (!bRet)
            {
                CServerLog.GetLogger().info("send packet to relay failed! {0}", 0);
                return 0;
            }
            
            return 1;
        }
        
        public void InternalPushPacket<TObject>(byte bySecondClass, TObject tObject)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_INTERNAL);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.CopyToUserDataArea(tObject);
            
            CInternalBuddyHandler.OnInternalPacket(cPacket);
        }
        
        public void InternalPushPacket(byte bySecondClass)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_INTERNAL);
            cPacket.SetSecondClass(bySecondClass);
            
            CInternalBuddyHandler.OnInternalPacket(cPacket);
        }

        public void SendBuddyStateToLocalClient(int iClientKey)
        {
            if (m_bReady)
            {
                CServerLog.GetLogger().info("mm buddy ready! cannot send state to local client");
                return;
            }

            var tReadyState = new PROTO_NEW_BUDDY_RELAY_READY
            {
                eState = BUDDY_RELAY_READY_STATE.NOT_READY
            };

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTC);
            cPacket.SetSecondClass(PROTOCOL_NEW_BUDDY_RELAY_STARTED);
            cPacket.CopyToUserDataArea(tReadyState);
            
            var iRet = CBuddyUtil.SendPacketToLocalClient(iClientKey, cPacket);
            CServerLog.GetLogger().info("mm buddy is not ready yet! send to local client: {0}", iRet);
        }

        public void Pulse()
        {
            InternalPushPacket(PROTOCOL_NEW_BUDDY_INTERNAL_PULSE);
        }
        
        public void HeartBeat()
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTR);
            cPacket.SetSecondClass(PROTOCOL_NEW_BUDDY_INTERNAL_PULSE);
            cPacket.CopyToUserDataArea(null);

            var bRet = SendPacketToRelay(cPacket);
#if USE_BUDDY_PROFILER
            CServerLog.GetLogger().info("heart beat to buddy relay: {0}", bRet);
#endif
        }

        private void LogSendConnectPacketResult(string szResult)
        {
            CServerLog.GetLogger().info("send connect packet to relay : {0}", szResult);
        }

        public int SendOrRoutePacket<TObject>(long lTargetUSN, short wSecondClass, TObject tObject, int iSize = -1)
        {
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(lTargetUSN);
            if (ci == null || ci.tLocation.tNewLocation.byServerNo == -1)
            {
                var cPacket = new CSirPacket();
                cPacket.MakeRoutingPacket(PROTOCOL_NEW_BUDDY_MTC, wSecondClass, tObject, iSize, lTargetUSN);
                return SendPacketToRelay(cPacket);
            }

            return CBuddyUtil.SendMTCPacketToLocalClient(ci.iClientKey, wSecondClass, tObject, iSize);
        }

        public int SendMTRPacket<TObject>(short wSecondClass, TObject tObject, int iSize = -1)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTR);
            cPacket.SetSecondClass(wSecondClass);
            
            if (iSize == -1)
                cPacket.CopyToUserDataArea(tObject);
            else
                cPacket.CopyToUserDataArea(tObject, (ushort) iSize);

            return SendPacketToRelay(cPacket);
        }
        
        public int SendMTRPacket(short wSecondClass)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTR);
            cPacket.SetSecondClass(wSecondClass);
            cPacket.CopyToUserDataArea(null);

            return SendPacketToRelay(cPacket);
        }

        private bool SendConnectPacketToRelay()
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            var tConnect = new PROTO_NEW_BUDDY_MM_CONNECT();
            tConnect.iAddrInet = CServerConfig.GetServerRemoteAddrInet();
            tConnect.iPort = CServerConfig.GetServerRemotePort();
            tConnect.iServerKey = CMainServer.GetServerNumber();
            var bRet = SendMTRPacket(PROTOCOL_NEW_BUDDY_MM_CONNECT_REQUEST, tConnect);
            
            CServerLog.GetLogger().info("send mm connect packet to relay - addr: {0}, port: {1}, key: {2}, ret: {3}",
                tConnect.iAddrInet, tConnect.iPort, tConnect.iServerKey, bRet);
           
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
            
            return bRet == 1;
        }
        
        public bool Connect()
        {
            if (!m_pClient.Connect())
            {
                m_iConnectFailCount++;
                CServerLog.GetLogger().info("can't connect to relay({0}:{1}) SkipPacketCNT({2}) ConnectFailCNT({3})",
                    m_pClient.GetAddress(), m_pClient.GetPort(), m_iSkipPacketCount, m_iConnectFailCount);
                return false;
            }

            if (SendConnectPacketToRelay())
                LogSendConnectPacketResult("success");
            else 
                LogSendConnectPacketResult("failure");
            CServerLog.GetLogger().info("connected to relay({0}:{1}) SkipPacketCNT({2}) ConnectFailCNT({3})",
                m_pClient.GetAddress(), m_pClient.GetPort(), m_iSkipPacketCount, m_iConnectFailCount);
            m_iSkipPacketCount = 0;
            m_iConnectFailCount = 0;
            
            return true;
        }

        public void Disconnect()
        {
            m_pClient.Disconnect();
        }
    }
}