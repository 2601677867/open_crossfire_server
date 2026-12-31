using System;
using System.Diagnostics;
using System.Reflection;
using System.ServiceProcess;
using cf_gms.Config;
using cf_gms.Log;
using cf_gms.Util;
using Commons.Log;
using Commons.Version;
using Security.SafeCall;

namespace cf_gms
{
    /// <summary>
    ///     C# rewrite of GameMgmtServer.exe (cf_gms). Original: CWinService derived service in
    ///     cf_gamesrv-style tree; startup sequence follows cf_loginsrv/cf_gamesrv exactly so the
    ///     console log and config behaviour stay uniform across the three servers.
    /// </summary>
    public class GameMgmtServer : ServiceBase
    {
        private readonly string BUILD_TIME =
            CBuildTimeConverter.Convert(Assembly.GetExecutingAssembly().GetName().Version);

        private CSafeCall m_cSafeCall;

        private static Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs args)
        {
            var assemblyName = new AssemblyName(args.Name);
            var ass = assemblyName.ToString().Substring(0, assemblyName.ToString().IndexOf(','));
            var dir = Environment.GetEnvironmentVariable("IPGRA_LIB_DIR");
            if (string.IsNullOrEmpty(dir)) return null;
            return Assembly.LoadFrom(dir + "\\" + ass + ".dll");
        }

        private bool Initial()
        {
            // 1. ServerInfo.ini from the exe output directory (never C:\).
            if (!CServerConfig.GetInstance().InitConfig()) return false;

            // 2. Console-only logger (same CBaseLogHelper as cf_loginsrv / cf_gamesrv).
            CServerLog.Init("cf_gms", "crossfire/cf_gms",
                CServerConfig.GetBaseLogPath(), CServerConfig.GetLogLevel());
            CPublicLogger.SetLogger(CServerLog.GetLogger());

            Console.WriteLine("============================================================================");

            CServerConfig.GetInstance().FinishInit();
            CServerConfig.GetInstance().CheckSetting();

            CServerLog.GetLogger().etcinfo("STARTING GAME MGMT SERVER, BUILD DATE: {0}", BUILD_TIME);
            CServerLog.GetLogger().info("STARTING GAME MGMT SERVER, BUILD DATE: {0}", BUILD_TIME);

            CServerLog.GetLogger().info(
                "GAME MGMT SERVER PORT : {0} (bind {1}), MAX USER : {2}",
                CServerConfig.GetServerRemotePort(), CServerConfig.GetServerRemoteAddr(),
                CServerConfig.GetServerMaxUser());

            // 3. 0-class block cipher self test against the x86 emulator vectors (0x420800).
            if (CGmsBlockCipher.SelfTest(out var szCipherDetail))
                CServerLog.GetLogger().info("[BlockCipher] SelfTest OK -{0}", szCipherDetail);
            else
                CServerLog.GetLogger().error("[BlockCipher] SelfTest FAILED -{0}", szCipherDetail);

            // 4. Network + slot tables + timers.
            if (!CMainServer.RunNetworkManager())
            {
                CServerLog.GetLogger().fatal("Failed to starting-up server");
                return false;
            }

            CServerLog.GetLogger().info("Succeed to starting-up server");
            CServerLog.GetLogger().info("GameMgmtServer started [{0}:{1}]",
                CServerConfig.GetServerRemoteAddr(), CServerConfig.GetServerRemotePort());

            CServerLog.GetLogger().service("Service started");
            CServerLog.GetLogger().PrintToConsole("Program started");

            return true;
        }

        protected override void OnStart(string[] args)
        {
            m_cSafeCall = new CSafeCall(true);
            if (!m_cSafeCall.TryCall(Initial)) Terminate();
        }

        private void CleanUp()
        {
            CMainServer.CleanUp();
            CServerLog.GetLogger()?.TryTerminate();
        }

        private void Terminate()
        {
            Console.WriteLine();
            Console.WriteLine("!!! cf_gms Initial() FAILED - the server cannot start. !!!");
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
            CServerLog.PrintPrimaryError("SERVICE STOP GAME MGMT SERVER");
            CleanUp();
        }

        public void Start(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += CSafeCall.UnhandledException;
            AppDomain.CurrentDomain.AssemblyResolve += CurrentDomain_AssemblyResolve;

            OnStart(args);
        }
    }
}
