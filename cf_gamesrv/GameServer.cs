using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory;
using cf_gamesrv.Inventory.Common;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.System.Gacha;
using cf_gamesrv.Tests;
using cf_gamesrv.Util;
using Commons.Log;
using DBGWMGR;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Host;
using PMSConn;
using Security.SafeCall;

namespace cf_gamesrv
{
    public class GameServer : ServiceBase
    {
        private string[] m_args;
        private CSafeCall m_cSafeCall;
        private CPMSConn m_cPmsConn;

        private static Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs args)
        {
            var assemblyName = new AssemblyName(args.Name);
            var ass = assemblyName.ToString().Substring(0, assemblyName.ToString().IndexOf(','));
            var dir = Environment.GetEnvironmentVariable("IPGRA_LIB_DIR");
            return Assembly.LoadFrom(dir + "\\" + ass + ".dll");
        }

        private bool Initial()
        {
            if (!CServerConfig.GetInstance().InitConfig(m_args.Length == 0 ? "" : m_args[0])) return false;
            
#if USE_CMM_BUILD
            CServerLog.Init("cf_cgamesrv", "crossfire/cf_cgamesrv", 
                CServerConfig.GetBaseLogPath(), CServerConfig.GetLogLevel());
#else
            CServerLog.Init("cf_gamesrv", "crossfire/cf_gamesrv", 
                CServerConfig.GetBaseLogPath(), CServerConfig.GetLogLevel());
#endif
            CPublicLogger.SetLogger(CServerLog.GetLogger());

            Console.WriteLine("============================================================================");

            CServerConfig.GetInstance().FinishInit();
            CServerConfig.GetInstance().CheckSetting();

            CMainServer.PrintStartServerLog();

            if (!CMapManager.Init())
            {
                CServerLog.GetLogger().fatal("CMapManager->Init() FAILURE");
                return false;
            }
            
            if (!CModeManager.Init())
            {
                CServerLog.GetLogger().fatal("CModeManager->Init() FAILURE");
                return false;
            }

            var nValidCheckResult = CServerConfig.GetMockDatabase() ? 0 : CDBGWManager.FileValidCheck();
            if (nValidCheckResult != 0)
            {
                CServerLog.GetLogger().error("CDBGWManager::FileValidCheck() Failed, Q{0}", nValidCheckResult);
                return false;
            }
            
            if (!CServerDataManager.InitDatabaseManager(CServerLog.LOG_SHORT_NAME, CServerConfig.GetServerRemoteAddr()))
                return false;
            
#if USE_CMM_BUILD
            m_cPmsConn = new CPMSConn("cf_cgamesrv", CServerConfig.GetBaseLogPath(), CServerConfig.GetLogLevel());
#else
            m_cPmsConn = new CPMSConn("cf_gamesrv", CServerConfig.GetBaseLogPath(), CServerConfig.GetLogLevel());
#endif
            if (!m_cPmsConn.Init())
                CServerLog.GetLogger().info("PMSConn - NO Connect Or NO Argument!!!");
            
            if (!CServerConfig.GetClientValidCheck())
            {
                CServerLog.GetLogger().info("NO Valid Check Client's Login Hashed Value!!!!");
            }

            if (!CServerConfig.GetServerValidCheck())
            {
                CServerLog.GetLogger().info("NO Valid Check Client's Server Hashed Value!!!!");
            }

            if (CInitializePacketInstances.Initial() != 0) return false;

            // Initial Server Default Data

            //var rc = CMainServer.LoadDefaultCharacterData();
            //if (rc < 0)
            //{
            //    CServerLog.GetLogger().info("Failed Load Default CharacterData(rc : {0})", rc);
            //    return false;
            //}
            
            if ( CMainServer.LoadShopInfo() < 0 )
            {
                CServerLog.GetLogger().info("Failed Load Shop Info");
                return false;
            }
            
            if ( CMainServer.LoadItemTabInfo() < 0 || CMainServer.LoadSetEffectInfo() < 0 )
            {
                CServerLog.GetLogger().info("Failed Load Item Tab Info");
                return false;
            }

            CMainServer.m_aBefShopList = (SHOP_LIST[]) CMainServer.m_aShopList.Clone();

            // WaveSystem
            if (!CItemSystem.GetInstance().LoadAllItemInfo(E_GDBGW_DEFS.QUERY_SELECT_ITEM_INFO)) return false;
            if (!CItemSystem.GetInstance().LoadSetPeriodCharInfo())
            {
                CServerLog.GetLogger().info("Failed to load SetPeriodCharInfo()");
                return false;
            }
            
            if (!CGachaSystem.GetInstance().Init()) return false;
            // MissionSystem Load
            if (!CBadgeSystem.GetInstance().Init()) return false;
            // AI System Load

            if (!CAchievementSystem.GetInstance().LoadAchieveList() ||
                !CAchievementSystem.GetInstance().LoadRewardList() ||
                !CAchievementSystem.GetInstance().LoadPassiveList() ||
                !CAchievementSystem.GetInstance().LoadLimitedList())
            {
                CServerLog.GetLogger().error("Failed to load AchievementSystem DB DATA");
                return false;
            }
            
            // CouponEvent
            if (!CFeverSystem.GetInstance().LoadFeverInfo()) return false;
            if (!CFeverSystem.GetInstance().LoadFeverRewardInfo()) return false;
            if (!CSuggestFriend.GetInstance().Init()) return false;
            if (!CVVIPSystem.GetInstance().LoadVVIPSystemInfo()) return false;
            // AutoLeague
            FameSystem.GetInstance().Init();
            CMainServer.LoadHostKickCountPolicy();
            CMainServer.CheckHostKickUserCount();

            if (!CMileageSystem.GetInstance().Init()) return false;
            if (!CAttendanceSystem.GetInstance().LoadAttendanceRewardInfo()) return false;
            if (!CWeeklyWeapon.GetInstance().Init()) return false;
            if (!CInstallmentSystem.GetInstance().Load()) return false;
            if (!CBeginnerGuide.GetInstance().LoadRewardInfo()) return false;
            if (!CGachaEvent.GetInstance().LoadEventItemInfo()) return false;

            CServerLog.GetLogger().info("Trying to start-up server...");
            
            if (!CMainServer.RunNetworkManager())
            {
                CServerLog.GetLogger().fatal("Failed to starting-up server");
                return false;
            }
            
            CServerLog.GetLogger().info("Succeeded in starting-up server");
            CServerLog.GetLogger().info($"MM Server started [{CServerConfig.GetServerRemoteAddr()}]");

            CPerformanceChecker.Init(CServerLog.LOG_SHORT_NAME);
            CPerformanceChecker.Start();
            
            CPayLetter.GetInstance().Start();

            CServerLog.GetLogger().service("Service started");
            CServerLog.GetLogger().PrintToConsole("Program started");
            
#if DEBUG
            //CAchievementSystem.GetInstance().Test_AchieveListPacket();
            //new CServerInvenTest().Perform();
            //new CUserInvenTest().Perform();
            //new CServerListParserTest().Perform();
            //new CEnterRoomResultParserTest().Perform();
            
            new CProtocolSizeTest().Perform();
#endif

            return true;
        }

        protected override void OnStart(string[] args)
        {
            m_args = args;

            m_cSafeCall = new CSafeCall(true);
            if (!m_cSafeCall.TryCall(Initial)) Terminate();
        }

        private void CleanUp()
        {
            CMainServer.UpdateServerDBInfo(-1, CServerConfig.GetServerMaxUser());
            
            m_cPmsConn?.Stop();
            CMainServer.CleanUp();
            CServerDataManager.GetDatabaseManager()?.Terminate();
            CPayLetter.GetInstance().Stop();
            CPerformanceChecker.Stop();
            CServerLog.GetLogger()?.TryTerminate();
        }

        private void Terminate()
        {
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
            CServerLog.GetLogger().info("SERVICE STOPPED");
            CServerLog.PrintPrimaryError("SERVICE STOP MM SERVER");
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