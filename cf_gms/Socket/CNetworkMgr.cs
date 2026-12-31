using System;
using System.Net;
using cf_gms.Config;
using cf_gms.Log;
using Network.Server;

namespace cf_gms.Socket
{
    public class CNetworkMgr : CBaseNetworkMgr
    {
        private readonly int m_nConnectionCount;
        private readonly int m_nBufferSize;
        private readonly string m_szAddress;
        private readonly int m_nPort;
        private CServer m_cSocket;

        public CNetworkMgr(int connections, int bufferSize, string ip, int port) : base(connections)
        {
            m_nConnectionCount = connections;
            m_nBufferSize = bufferSize;
            m_szAddress = ip;
            m_nPort = port;
        }

        public CServer GetSocket()
        {
            return m_cSocket;
        }

        public bool Listen()
        {
            try
            {
                m_cSocket = new CServer(new CGmsUserContext(), m_nConnectionCount, m_nBufferSize,
                    CServerLog.LOG_SHORT_NAME);
                CServerLog.GetLogger().info("Socket Initiation Success");
                m_cSocket.IOCPInit();
                CServerLog.GetLogger().info("IOCP Initiation Success");
                m_cSocket.InitBufferPool();
                CServerLog.GetLogger().info("Socket Context Pool Creation Success");
                if (!m_cSocket.Start(new IPEndPoint(IPAddress.Parse(m_szAddress), m_nPort))) return false;
                CServerLog.GetLogger().info("Success CNetworkMgr::Listen(), IP = {0}, Port = {1}", m_szAddress, m_nPort);
                return true;
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(
                    "Failed CNetworkMgr::Listen(), IP = {0}, Port = {1}, ErrCode = {2}",
                    m_szAddress, m_nPort, e.HResult);
                CServerLog.GetLogger().error(e);
                return false;
            }
        }
    }
}
