using System;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Client;
using Network.Packet;
using Network.Protocol;
using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Util
{
    public class CServerInfoReporter
    {
        private CGameServerClient m_pClient;
        private readonly bool m_bIsLoginMgmt;
        private int m_dwSkippedHeartbeatCount;

        public CServerInfoReporter(string szAddr, ushort usPort,
            CGameServerClient.OnReceiveData eventRecv, bool bIsLoginMgmt = false)
        {
            m_pClient = new CGameServerClient(szAddr, usPort);
            m_bIsLoginMgmt = bIsLoginMgmt;

            m_pClient.ReceiveClientDataEvent += eventRecv;
        }

        public IntPtr GetHandle()
        {
            return m_pClient.GetHandle();
        }

        public bool IsConnected()
        {
            return m_pClient.IsRunning();
        }

        public bool SendToMgmt(CSirPacket cPacket)
        {
            return m_pClient.SendPacket(cPacket);
        }
        
        public bool Connect2Mgmt()
        {
            if (!m_pClient.Connect())
            {
                CServerLog.GetLogger().warn("[CServerInfoReporter::Connect2Mgmt][Connection Error]");
                return false;
            }

            if (m_bIsLoginMgmt)
            {
                var tProtoConnect = new LMS_PK.PROTO_MGMT_CONNECT();
                tProtoConnect.m_sServerHighProperty = (short) CServerConfig.GetServerHighProperty();
                tProtoConnect.m_sServerLowProperty = (short) CServerConfig.GetServerLowProperty();
                tProtoConnect.m_sServerHighLimit = CServerConfig.GetServerHighLimit();
                tProtoConnect.m_sServerLowLimit = CServerConfig.GetServerLowLimit();
                tProtoConnect.m_dLowLimitKillDeath = CServerConfig.GetServerLowKD();
                tProtoConnect.m_dHighLimitKillDeath = CServerConfig.GetServerHighKD();
                tProtoConnect.m_byPassword = CServerConfig.GetUseServerPassword() ? (byte)1 : (byte)0;
                tProtoConnect.m_sDummy = -1;
                tProtoConnect.m_iRemoteAddrInet = (int)CServerConfig.GetServerRemoteAddrInet();
                tProtoConnect.m_iRemotePort = CServerConfig.GetServerRemotePort();
                tProtoConnect.m_iServerMaxUser = CServerConfig.GetServerMaxUser();
                tProtoConnect.m_iServerCurrentUser = CMainServer.GetNetworkManager().GetSocket().GetClientCount();
                
                var cPacket = new CSirPacket();
                cPacket.SetFirstClass(LMS_PK.PROTOCOL_LOGIN_MGMT);
                cPacket.SetSecondClass(LMS_PK.PROTOCOL_MGMT_CONNECT);
                cPacket.CopyToUserDataArea(tProtoConnect);

                SendToMgmt(cPacket);
                SendMgmtExceptionData();
            }

            m_dwSkippedHeartbeatCount = 0;

            return true;
        }

        public void Disconnect()
        {
            m_pClient.Disconnect();
        }
        
        public void SetSkippedHeartbeatCount(int iCount)
        {
            m_dwSkippedHeartbeatCount = iCount;
        }
        
        public void CheckHeartbeat()
        {
            if (!IsConnected()) return;

            if (m_dwSkippedHeartbeatCount < 5)
            {
                var tHeartbeat = new LMS_PK.PROTO_HEARTBEAT();
                tHeartbeat.m_iRemoteAddrInet = CServerConfig.GetServerRemoteAddrInet();
                tHeartbeat.m_iRemotePort = CServerConfig.GetServerRemotePort();
                
                var cPacket = new CSirPacket();
                cPacket.SetFirstClass(LMS_PK.PROTOCOL_LOGIN_MGMT);
                cPacket.SetSecondClass(LMS_PK.PROTOCOL_MGMT_HEARTBEAT);
                cPacket.CopyToUserDataArea(tHeartbeat);

                SendToMgmt(cPacket);
                m_dwSkippedHeartbeatCount++;
            }
            else
            {
                Disconnect();
                CServerLog.GetLogger().warn("[CheckHeartbeat]LOGIN MGMT와 접속이 끊어졌습니다.");
            }
        }
        
        private bool SendMgmtExceptionData()
        {
            var aExceptionData = new LMS_PK.EXCEPTIONDATA[MAX_EXCEPTION_DATA];
            if (!CMainServer.GetNetworkManager().CopyExceptionData(ref aExceptionData)) return true;
            
            var tProtoData = new LMS_PK.PROTO_MGMT_EXCEPTION_DATA();
            tProtoData.aExceptionData = new LMS_PK.EXCEPTIONDATA[MAX_EXCEPTION_DATA_PER_PACKET];

            for (var i = 0; i < MAX_EXCEPTION_DATA / MAX_EXCEPTION_DATA_PER_PACKET; i++)
            {
                // Copy parts of the exception data to protocol data
                for (var j = 0; j < MAX_EXCEPTION_DATA_PER_PACKET; j++)
                {
                    tProtoData.aExceptionData[j] = aExceptionData[i * MAX_EXCEPTION_DATA_PER_PACKET + j];
                }
                
                var cPacket = new CSirPacket();
                cPacket.SetFirstClass(LMS_PK.PROTOCOL_LOGIN_MGMT);
                cPacket.SetSecondClass(LMS_PK.PROTOCOL_MGMT_EXCEPTION_DATA);
                cPacket.CopyToUserDataArea(tProtoData);

                if (!SendToMgmt(cPacket)) return false;
            }

            return true;
        }

        public bool SendUserInfoUpdateMsg(LMS_PK.PROTO_MGMT_USERINFO_UPDATE.ACTION eAction, long lUSN,
            int iLoginTime, double dConnectTime, int iClientKey, long lKey1, long lKey2, string szClientIP)
        {
            var tUserInfoUpdate = new LMS_PK.PROTO_MGMT_USERINFO_UPDATE();;
            tUserInfoUpdate.m_eAction = eAction;
            tUserInfoUpdate.m_lUSN = lUSN;
            tUserInfoUpdate.m_iLoginTime = iLoginTime;
            tUserInfoUpdate.m_iClientKey = iClientKey;
            tUserInfoUpdate.m_dConnectTime = dConnectTime;
            //if (aAuthKey != null) tUserInfoUpdate.m_aAuthKey = aAuthKey;
            tUserInfoUpdate.m_lKey1 = lKey1;
            tUserInfoUpdate.m_lKey2 = lKey2;
            if (szClientIP != null) tUserInfoUpdate.m_szClientIP = szClientIP;

            var cPacket = new CSirPacket();
            cPacket.SetFirstClass(LMS_PK.PROTOCOL_LOGIN_MGMT);
            cPacket.SetSecondClass(LMS_PK.PROTOCOL_MGMT_USERINFO_UPDATE);
            cPacket.CopyToUserDataArea(tUserInfoUpdate);

            return SendToMgmt(cPacket);
        }
    }
}