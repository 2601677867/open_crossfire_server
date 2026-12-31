using System;
using cf_hostsrv.Config;
using cf_hostsrv.Log;
using cf_hostsrv.Net.Udp;

namespace cf_hostsrv.Net
{
    /// <summary>
    ///     One game port (GameServerPortBase + i). In the 1.0 GameServerManager/ServerApp each game port is a
    ///     CUDPDriver UDP session endpoint (default port 0x6CF0 = 27888, server.dll CUDPDriver::Host 0x10051a0e).
    ///     This listener is the pure C# replacement of that UDP stack: no ServerApp.exe is involved.
    /// </summary>
    internal sealed class CHostListener
    {
        private readonly int m_nPort;
        private readonly int m_nSlot;
        private readonly string m_szBindIP;
        private CUdpHost m_pHost;

        public CHostListener(int nSlot, int nPort, string szBindIP = "0.0.0.0")
        {
            m_nSlot = nSlot;
            m_nPort = nPort;
            m_szBindIP = szBindIP;
        }

        public int Port => m_nPort;
        public int Slot => m_nSlot;

        public bool Start()
        {
            try
            {
                var pKey = CServerConfig.GetUdpSessionKey();
                m_pHost = new CUdpHost(m_nPort, m_szBindIP, pKey);
                m_pHost.Query = CServerConfig.GetUdpQuery();
                m_pHost.AcceptAnyKey = pKey == null;
                m_pHost.OnMessage += OnUdpMessage;
            }
            catch (Exception e)
            {
                CServerLog.Error("[Host {0}] init game port {1} failed: {2}", m_nSlot, m_nPort, e.Message);
                return false;
            }

            if (!m_pHost.Start())
            {
                CServerLog.Error("[Host {0}] UDP game port {1} could not be bound, slot disabled", m_nSlot, m_nPort);
                return false;
            }

            CServerLog.Info("[Host {0}] UDP game port {1} listening (CUDPDriver clone)", m_nSlot, m_nPort);
            return true;
        }

        public void Stop()
        {
            var pHost = m_pHost;
            m_pHost = null;
            if (pHost != null)
            {
                try { pHost.Stop(); } catch { }
            }
        }

        private void OnUdpMessage(CUdpPeer pPeer, byte[] pMessage)
        {
            // CNetMgr packet layer dispatch hooks in here. Packet id = first 8 bits, body follows.
            // The CNetMgr handler table (0x100dd080) ids 5..11 and the default handler (0x1001207d) are
            // ported next; for now packets are logged by the driver.
            if (pMessage == null || pMessage.Length == 0) return;
        }
    }
}
