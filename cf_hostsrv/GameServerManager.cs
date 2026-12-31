using System;
using System.Diagnostics;
using System.Reflection;
using System.ServiceProcess;
using cf_hostsrv.Config;
using cf_hostsrv.Log;
using Commons.Log;
using Commons.Version;

namespace cf_hostsrv
{
    /// <summary>
    ///     Service host for cf_hostsrv (the 1.0 GameServerManager / GSM role).
    ///     Startup sequence follows cf_loginsrv / cf_gamesrv / cf_gms: config from the exe
    ///     directory, console-only logger, network link to the GameMgmt server (cf_gms).
    /// </summary>
    public class GameServerManager : ServiceBase
    {
        private readonly string BUILD_TIME =
            CBuildTimeConverter.Convert(Assembly.GetExecutingAssembly().GetName().Version);

        private bool Initial()
        {
            // 1. ServerInfo.ini from the exe output directory (never C:\).
            if (!CServerConfig.GetInstance().InitConfig()) return false;

            // 2. Console-only logger (same CBaseLogHelper as cf_loginsrv / cf_gamesrv / cf_gms).
            CServerLog.Init("cf_hostsrv", "crossfire/cf_hostsrv",
                CServerConfig.GetBaseLogPath(), CServerConfig.GetLogLevel());
            CPublicLogger.SetLogger(CServerLog.GetLogger());

            Console.WriteLine("============================================================================");

            CServerConfig.GetInstance().FinishInit();
            CServerConfig.GetInstance().CheckSetting();

            CServerLog.GetLogger().etcinfo("STARTING GAME SERVER MANAGER, BUILD DATE: {0}", BUILD_TIME);
            CServerLog.GetLogger().info("STARTING GAME SERVER MANAGER, BUILD DATE: {0}", BUILD_TIME);

            CServerLog.GetLogger().info(
                "GMS LINK : {0}:{1} (GSM server number {2}), GAME PORTS {3}+{4}, ANNOUNCED ADDR {5}, SETTING ROOMS {6}",
                CServerConfig.GetMatchMakingServerAddr(), CServerConfig.GetMatchMakingServerPort(),
                CServerConfig.GetGsmServerNumber(), CServerConfig.GetGameServerPortBase(),
                CServerConfig.GetGameServerNum(), CServerConfig.GetGameServerAddr(),
                CServerConfig.GetSettingRoomCount());

            if (!CMainServer.Run())
            {
                CServerLog.GetLogger().fatal("Failed to starting-up server");
                return false;
            }

            CServerLog.GetLogger().info("Succeed to starting-up server");
            CServerLog.GetLogger().info("GameServerManager started (binding {0})", CServerConfig.GetBindIP());
            CServerLog.GetLogger().service("Service started");
            CServerLog.GetLogger().PrintToConsole("Program started");
            return true;
        }

        protected override void OnStart(string[] args)
        {
            if (!Initial()) Terminate();
        }

        private void CleanUp()
        {
            CMainServer.CleanUp();
            CServerLog.GetLogger()?.TryTerminate();
        }

        private void Terminate()
        {
            Console.WriteLine();
            Console.WriteLine("!!! cf_hostsrv Initial() FAILED - the server cannot start. !!!");
            Console.WriteLine("!!! See the tagged console output above for the reason. !!!");
            Console.Write("Press Enter to exit...");
            try { Console.ReadLine(); } catch { }
            CleanUp();
            StopService();
            StopProgram();
        }

        [Conditional("DEBUG")]
        private static void StopProgram()
        {
            Environment.Exit(0);
        }

        [Conditional("RELEASE")]
        private void StopService()
        {
            Stop();
        }

        protected override void OnStop()
        {
            CServerLog.GetLogger()?.info("SERVICE STOPPED");
            CServerLog.PrintPrimaryError("SERVICE STOP GAME SERVER MANAGER");
            CleanUp();
        }

        public void Start(string[] args)
        {
            OnStart(args);
        }
    }
}
