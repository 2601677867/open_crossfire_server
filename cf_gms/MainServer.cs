using System;
using System.Threading;
using cf_gms.Config;
using cf_gms.Log;
using cf_gms.Manager;
using cf_gms.NetworkHandler;
using cf_gms.Packet;
using cf_gms.Socket;
using Timer = System.Timers.Timer;

namespace cf_gms
{
    /// <summary>
    ///     Process-wide singletons of GameMgmtServer.exe: the listening socket manager
    ///     (mgr at 0x454124 owns the listen context), the GSM/MM slot manager (CGameMgr) and the
    ///     six periodic timers (0x41E450, 0x41E6C0, 0x41E7F0, 0x41A450, 0x41D5F5, 0x41D6A0).
    /// </summary>
    public static class CMainServer
    {
        private static CNetworkMgr m_cNetworkMgr;
        private static CGameNetworkHandler g_pNetworkHandler;
        private static CGameMgr s_pGameMgr;
        private static Timer m_aTimer;
        private static int m_dwTimerCount;

        public static CNetworkMgr GetNetworkManager()
        {
            return m_cNetworkMgr;
        }

        public static CGameNetworkHandler GetGameNetworkHandler()
        {
            return g_pNetworkHandler;
        }

        public static CGameMgr GetGameMgr()
        {
            return s_pGameMgr;
        }

        private static void InitTimers()
        {
            m_aTimer = new Timer {Interval = 1000};
            m_aTimer.AutoReset = true;
            m_aTimer.Elapsed += OnTimer;
        }

        private static void StartTimers()
        {
            m_dwTimerCount = 0;
            m_aTimer.Enabled = true;
        }

        public static void CleanUp()
        {
            try
            {
                m_aTimer?.Stop();
                m_aTimer?.Dispose();
                m_aTimer = null;
            }
            catch (Exception e)
            {
                CServerLog.GetLogger()?.error("CMainServer::CleanUp - {0}", e.Message);
            }
        }

        /// <summary>
        ///     1 Hz tick. Each branch reproduces one SetTimer() of the original init routine:
        ///       600 s  timer 0 -> 0x41E450 per-GSM state dump (AIDebugLogFlag gated)
        ///        30 s  timer 4 -> 0x41E6C0 room-ratio summary
        ///        60 s  timer 1 -> 0x41E7F0 heartbeat sweep
        ///        60 s  timer 3 -> 0x41A450 reload AIInfo keys
        ///        30 s  timer 0x1E -> 0x41D5F5 status report
        ///      3600 s  timer 0x28 -> 0x41D6A0 HDD space check
        ///     The original timers start together at server start, so counting ticks from 1 is
        ///     equivalent (first fire at N seconds for period N).
        /// </summary>
        private static void OnTimer(object source, System.Timers.ElapsedEventArgs e)
        {
            var nCount = Interlocked.Increment(ref m_dwTimerCount);

            try
            {
                if (nCount % 30 == 0)
                {
                    s_pGameMgr?.PrintRoomRatioSummary();
                    s_pGameMgr?.ReportState();
                }

                if (nCount % 60 == 0)
                {
                    s_pGameMgr?.CheckHeartbeat();
                    CServerConfig.GetInstance().ReloadAIInfo();
                }

                if (nCount % 600 == 0)
                {
                    s_pGameMgr?.PrintAllGsmState();
                }

                if (nCount % 3600 == 0)
                {
                    s_pGameMgr?.CheckDiskSpace();
                }
            }
            catch (Exception ex)
            {
                CServerLog.GetLogger()?.error("[CMainServer::OnTimer] {0}", ex.Message);
            }
        }

        public static bool RunNetworkManager()
        {
            g_pNetworkHandler = new CGameNetworkHandler();
            s_pGameMgr = new CGameMgr();
            m_cNetworkMgr = new CNetworkMgr(CServerConfig.GetServerMaxUser(),
                CServerConfig.GetBufferSize(), CServerConfig.GetServerRemoteAddr(),
                CServerConfig.GetServerRemotePort());

            if (!m_cNetworkMgr.Listen()) return false;

            m_cNetworkMgr.GetSocket().AcceptEvent += g_pNetworkHandler.OnAccept;
            m_cNetworkMgr.GetSocket().ReceiveEvent += CProcessClientData.OnReceiveData;
            m_cNetworkMgr.GetSocket().ProcessCloseEvent += CProcessCloseClient.OnCloseSocket;

            InitTimers();
            StartTimers();
            CServerLog.GetLogger().info("[CMainServer::RunNetworkManager] RunNetworkManager OK");

            return true;
        }
    }
}
