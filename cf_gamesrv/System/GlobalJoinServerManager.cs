using System.Diagnostics;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using Network.Packet;
using Network.Protocol;
using Network.SharedFolder;

namespace cf_gamesrv.System
{
    public class CGlobalJoinServerManager : CSingleton<CGlobalJoinServerManager>
    {
        private bool m_bUseGlobalJoin;
        private static CServerInfoReporter m_cClient;

        public void Init(string szAddr, ushort usPort)
        {
            m_cClient = new CServerInfoReporter(szAddr, usPort, OnNetworkMsg);
        }

        private string OnPacket(CPacket cPacket)
        {
            switch (cPacket.GetSecondClass())
            {
                case MS_PK.PROTOCOL_MM_ROOM_SERVER_KEY_REQ:
                    SendGlobalJoinConnect();
                    return "MM_ROOM_SERVER_KEY_REQ";
                case MS_PK.PROTOCOL_LOCAL_ENTER_ROOM_KEY_CMD:
                    return "MM_ROOM_ENTER_ROOM_KEY_CMD";
                case MS_PK.PROTOCOL_MM_ROOM_SEARCH_RESULT:
                    return "MM_ROOM_SEARCH_RESULT";
                default:
                    CServerLog.GetLogger().error("Not Find SecondClass: {0}", cPacket.GetSecondClass());
                    break;
            }

            return null;
        }

        private void OnNetworkMsg(byte[] buff, double recv_time)
        {
            var cPacket = new CPacket(buff);

            if (cPacket.GetFirstClass() != MS_PK.PROTOCOL_MM_ROOM)
            {
                CServerLog.GetLogger().info(
                    "[GlobalJoinServerManager::OnNetworkMsg] Invalid First Class {0}",
                    cPacket.GetFirstClass());
                return;
            }
            
            if (cPacket.GetSecondClass() != MS_PK.PROTOCOL_MM_ROOM_SECOND)
            {
                CServerLog.GetLogger().info(
                    "Not Find SecondClass: {0} ({1})",
                    "GlobalJoinServerManager::OnPacket",
                    cPacket.GetSecondClass());
                return;
            }
            
            var swProcessTime = new Stopwatch();

            swProcessTime.Reset();
            swProcessTime.Start();
            var szProtoName = OnPacket(cPacket);
            swProcessTime.Stop();

            if (szProtoName != null)
            {
                CServerLog.GetLogger().packet_info(
                    szProtoName, 
                    CServerConfig.GetLoginMgmtIP(),
                    CServerConfig.GetLoginMgmtPort(), 
                    (int) m_cClient.GetHandle(),
                    recv_time, 
                    swProcessTime.Elapsed.TotalSeconds,
                    cPacket.GetFirstClass(), 
                    cPacket.GetSecondClass());
            }
        }

        public void SetUseGlobalJoin(bool bUseGlobalJoin)
        {
            if (CServerConfig.GetServerHighProperty() != SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                m_bUseGlobalJoin = bUseGlobalJoin;
            }
        }

        private bool SendPacket<TObject>(CClanServerPacket cPacket, TObject obj)
        {
            cPacket.SetFirstClass(MS_PK.PROTOCOL_MM_ROOM);
            cPacket.CopyToUserDataArea(obj);
            return m_cClient.SendToMgmt(cPacket);
        }
        
        public void SendRoomInfo()
        {
            
        }

        private bool SendGlobalJoinConnect()
        {
            if (!m_cClient.IsConnected()) return false;

            var tConnect = new MS_PK.PROTO_MM_ROOM_SERVER_KEY_CMD();
            tConnect.sServerKey = CMainServer.GetServerNumber();
            tConnect.eServerLowProperty = CServerConfig.GetServerLowProperty();
            tConnect.nServerHighLimit = CServerConfig.GetServerHighLimit();
            tConnect.nServerLowLimit = CServerConfig.GetServerLowLimit();
            tConnect.nServerLowLimit = CServerConfig.GetServerLowLimit();
            tConnect.bKillDeathLimit = CServerConfig.GetServerLowKD() > 0 && CServerConfig.GetServerHighKD() > 0;
            tConnect.fHighKillDeathLimit = (float)CServerConfig.GetServerHighKD();
            tConnect.fLowKillDeathLimit = (float)CServerConfig.GetServerLowKD();
            tConnect.sServerUserCount = (short)CMainServer.GetNetworkManager().GetSocket().GetClientCount();
            tConnect.sServerMaxRoomCount = P_SZ.MM_ROOM_LIST;
            
            var cPacket = new CClanServerPacket(MS_PK.PROTOCOL_MM_ROOM_SECOND, MS_PK.PROTOCOL_MM_ROOM_SERVER_KEY_CMD);

            SendPacket(cPacket, tConnect);
            SendRoomInfo();
            
            return true;
        }

        public void ConnectToGlobalJoinServer()
        {
            if (!m_bUseGlobalJoin) return;

            if (!m_cClient.IsConnected())
            {
                if (m_cClient.Connect2Mgmt())
                {
                    SendGlobalJoinConnect();
                    CServerLog.GetLogger().info("Succeed in Connecting GlobalJoinServer");
                }
                else
                {
                    CServerLog.GetLogger().warn("Failed to Connect GlobalJoinServer");
                }
            }
        }
    }
}