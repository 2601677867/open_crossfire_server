using System;
using System.Collections.Generic;
using System.IO;
using cf_hostsrv.Config;
using cf_hostsrv.Log;
using cf_hostsrv.Manager;
using cf_hostsrv.Net;

namespace cf_hostsrv
{
    /// <summary>
    ///     Process-wide network state of cf_hostsrv: the game port listeners (GameServerPortBase + i,
    ///     i in [0, GameServerNum)) and the control link to the GameMgmtServer (cf_gms).
    /// </summary>
    internal static class CMainServer
    {
        private static readonly List<CHostListener> sm_gListeners = new List<CHostListener>();
        private static CRoomTable sm_pRoomTable;
        private static CGmsLink sm_pGmsLink;
        private static CServerAppHostBridge sm_pHostBridge;

        public static CRoomTable GetRoomTable()
        {
            return sm_pRoomTable;
        }

        public static CGmsLink GetGmsLink()
        {
            return sm_pGmsLink;
        }

        public static CServerAppHostBridge GetHostBridge()
        {
            return sm_pHostBridge;
        }

        public static bool Run()
        {
            sm_pRoomTable = new CRoomTable();
            sm_gListeners.Clear();

            var nBasePort = CServerConfig.GetGameServerPortBase();
            var nNum = CServerConfig.GetGameServerNum();
            var szBindIP = CServerConfig.GetBindIP();
            var nStarted = 0;

            if (CServerConfig.GetUseNativeServerAppHost())
            {
                // Plan A: game UDP ports are owned by ServerAppHost.exe (original server.dll /
                // Object.dll); cf_hostsrv only manages processes and forwards WM_COPYDATA.
                var szWorkDir = AppDomain.CurrentDomain.BaseDirectory;
                var szExe = CServerConfig.GetServerAppHostExe();
                if (!Path.IsPathRooted(szExe)) szExe = Path.Combine(szWorkDir, szExe);
                sm_pHostBridge = new CServerAppHostBridge(szExe, szWorkDir);
                if (!sm_pHostBridge.Start())
                {
                    CServerLog.Error("[INIT] native ServerAppHost bridge failed to start");
                    return false;
                }
            }
            else
            {
                for (var i = 0; i < nNum; i++)
                {
                    var pListener = new CHostListener(i, nBasePort + i, szBindIP);
                    if (pListener.Start())
                    {
                        sm_gListeners.Add(pListener);
                        nStarted++;
                    }
                    else
                    {
                        CServerLog.Warn("[INIT] game port {0} (slot {1}) could not be bound, slot disabled",
                            nBasePort + i, i);
                    }
                }

                if (nStarted == 0)
                {
                    CServerLog.Error("[INIT] no game port could be bound in range {0}..{1}", nBasePort,
                        nBasePort + nNum - 1);
                    return false;
                }
            }

            sm_pGmsLink = new CGmsLink(sm_pRoomTable, sm_pHostBridge);
            sm_pGmsLink.Start();

            CServerLog.Info("[INIT] CMainServer running: mode={0}, ports {1}..{2}, GMS link {3}:{4}",
                CServerConfig.GetUseNativeServerAppHost() ? "native ServerAppHost" : "C# UDP clone",
                nBasePort, nBasePort + nNum - 1,
                CServerConfig.GetMatchMakingServerAddr(), CServerConfig.GetMatchMakingServerPort());
            return true;
        }

        public static void CleanUp()
        {
            var pLink = sm_pGmsLink;
            sm_pGmsLink = null;
            if (pLink != null)
            {
                try
                {
                    pLink.Stop();
                }
                catch (Exception e)
                {
                    CServerLog.Warn("[SHUTDOWN] GMS link stop: {0}", e.Message);
                }
            }

            var pBridge = sm_pHostBridge;
            sm_pHostBridge = null;
            if (pBridge != null)
            {
                try
                {
                    pBridge.Stop();
                }
                catch (Exception e)
                {
                    CServerLog.Warn("[SHUTDOWN] host bridge stop: {0}", e.Message);
                }
            }

            foreach (var pListener in sm_gListeners)
            {
                try
                {
                    pListener.Stop();
                }
                catch (Exception e)
                {
                    CServerLog.Warn("[SHUTDOWN] listener stop: {0}", e.Message);
                }
            }

            sm_gListeners.Clear();
        }
    }
}
