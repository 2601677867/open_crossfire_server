using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Timers;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.MgmtNetworkHandler;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.NetworkHandler.Buddy;
using cf_gamesrv.Packet;
using cf_gamesrv.ServerStruct;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using Commons.Version;
using DBGWMGR;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Timer = System.Timers.Timer;

using static Network.Protocol.P_SZ;
using static DBGWMGR.E_GDBGW_DEFS;

using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv
{
    public static class CMainServer
    {
        private static readonly string BUILD_TIME =
            CBuildTimeConverter.Convert(Assembly.GetExecutingAssembly().GetName().Version);
        private static Timer aTimer;
        private static CNetworkMgr m_cNetworkMgr;
        private static CServerInfoReporter m_pLoginMgmtClient;
        private static int m_dwTimerCount;
        private static int m_dwTimerDelayCount;
        private static short m_sServerNumber = -1;
        private static DateTime pSavedDateTime;
        private static bool bRequireNewDayResetTodayInfo;
        private static int m_nLastCheckHostKickUserTime;

        public static int[] m_aLevelLimits = new int[MAX_LEVEL];
        private static List<string> m_lstAbuseNames = new List<string>();
        private static List<string> m_lstUCCAbuseWords = new List<string>();
        public static int m_nShopListCount;
        public static SHOP_LIST[] m_aShopList = new SHOP_LIST[MAX_SHOP_LIST];
        public static SHOP_LIST[] m_aBefShopList = new SHOP_LIST[MAX_SHOP_LIST];
        public static SET_EFFECT_INFO[] m_aSetEffectList = new SET_EFFECT_INFO[MAX_SET_EFFECT_LIST];

        public static int LoadSetEffectInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_LOAD_SET_EFFECT_TABLE, out var cParser);
            if (!bSuccess) return -1;

            var nSetItemCount = 0;
            while (cParser.Peek())
            {
                if (nSetItemCount > MAX_SET_EFFECT_LIST)
                {
                    CServerLog.GetLogger().error(
                        "[LoadSetEffectInfo] Error, nSetItemCount exceed Max!!- bound nSetItemCount({0}>=MAX_SET_EFFECT_LIST)",
                        nSetItemCount);
                    return -1;
                }

                var nGroupID = cParser.GetInt(1);
                var nCount = cParser.GetInt(2);
                var nType = cParser.GetInt(3);
                var nValue = cParser.GetShort(4);
                
                if (nGroupID > MAX_SET_EFFECT_GROUP_ID)
                {
                    CServerLog.GetLogger().error(
                        "[LoadSetEffectInfo] Error, nGroupID exceed Max!!- bound nSetItemCount({0}>=MAX_SET_EFFECT_GROUP_ID)",
                        nGroupID);
                    break;
                }
                
                if (nCount > MAX_SET_EFFECT_GROUP_COUNT)
                {
                    CServerLog.GetLogger().error(
                        "[LoadSetEffectInfo] Error, nCount exceed Max!!- bound nSetItemCount({0}>=MAX_SET_EFFECT_GROUP_COUNT)",
                        nCount);
                    break;
                }
                
                if (nType > MAX_SET_EFFECT_GROUP_TYPE)
                {
                    CServerLog.GetLogger().error(
                        "[LoadSetEffectInfo] Error, nType exceed Max!!- bound nSetItemCount({0}>=MAX_SET_EFFECT_GROUP_TYPE)",
                        nType);
                    break;
                }

                m_aSetEffectList[nSetItemCount].nSetDressID = (byte) nGroupID;
                m_aSetEffectList[nSetItemCount].nEffCount = (byte) nCount;
                m_aSetEffectList[nSetItemCount].nEffType = (byte) nType;
                m_aSetEffectList[nSetItemCount].nEffValue = nValue;
                nSetItemCount++;
            }
            
            CServerLog.GetLogger().info("[LoadSetEffectInfo] nItemTabListCount({0})", nSetItemCount);

            return 0;
        }

        public static int LoadItemTabInfo()
        {
            return 0;
        }

        public static int LoadShopInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_SELECT_HOT_NEW_ITEMS, out var cParser);

            if (!bSuccess) return -1;
            
            m_nShopListCount = 0;
            while (cParser.Peek())
            {
                // ITEM_INDEX, SALE_STATUS, ITEM_INFO, ITEM_RANK
                var nItemIndex = cParser.GetInt(1);

                if (m_nShopListCount >= MAX_SHOP_LIST)
                {
                    CServerLog.GetLogger().error(
                        "[LoadAllShopInfo] Error, nShopListCount exceed Max!!- bound item_index({0}>=MAX_SHOP_LIST)",
                        m_nShopListCount);
                    break;
                }

                var bExists = false;
                for (var i = 0; i < MAX_SHOP_LIST; i++)
                {
                    if (nItemIndex == m_aShopList[i].nItemIndex)
                    {
                        bExists = true;
                        break;
                    }
                }

                if (bExists) continue;

                m_aShopList[m_nShopListCount].nItemIndex = (ushort) nItemIndex;

                var szSaleStatus = cParser.GetString(2);
                var bDiscardItemResale = false;
                if (szSaleStatus == "D")
                {
                    m_aShopList[m_nShopListCount].cItemInfo = 'D';
                    m_aShopList[m_nShopListCount].nItemRank = -1;
                    bDiscardItemResale = true;
                }

                var szItemInfo = cParser.GetString(3);
                if (!bDiscardItemResale)
                {
                    if (szItemInfo == "N") m_aShopList[m_nShopListCount].cItemInfo = 'N';
                    else if (szItemInfo == "H") m_aShopList[m_nShopListCount].cItemInfo = 'H';
                    else if (szItemInfo == "D") m_aShopList[m_nShopListCount].cItemInfo = 'D';
                    else if (szItemInfo == "S") m_aShopList[m_nShopListCount].cItemInfo = 'S';
                    else if (szItemInfo == "E") m_aShopList[m_nShopListCount].cItemInfo = 'E';
                    else if (szItemInfo == "1") m_aShopList[m_nShopListCount].cItemInfo = '1';
                    else if (szItemInfo == "2") m_aShopList[m_nShopListCount].cItemInfo = '2';
                    else if (szItemInfo == "3") m_aShopList[m_nShopListCount].cItemInfo = '3';
                    else if (szItemInfo == "4") m_aShopList[m_nShopListCount].cItemInfo = '4';
                    else if (szItemInfo == "0") m_aShopList[m_nShopListCount].cItemInfo = '0';
                }


                var nItemRank = cParser.GetInt(4);
                if (!bDiscardItemResale)
                {
                    if (nItemRank != 0)
                        m_aShopList[m_nShopListCount].nItemRank = (short) nItemRank;
                    else
                        m_aShopList[m_nShopListCount].nItemRank = 200;
                }

                CServerLog.GetLogger().debug("[=========] Input!!({0})", nItemIndex);
                
                CServerLog.GetLogger().debug(
                    "[LoadAllShopInfo] loading .. {0}, {1}", 
                    m_aShopList[m_nShopListCount].nItemIndex,
                    m_aShopList[m_nShopListCount].cItemInfo);

                m_nShopListCount++;
            }
            
            CServerLog.GetLogger().debug("[CMainServer::LoadAllShopInfo] nShopListCount({0})", m_nShopListCount);

            return 0;
        }

        public static void SetServerNumber(short sServerNumber)
        {
            m_sServerNumber = sServerNumber;
        }
        
        public static short GetServerNumber()
        {
            return m_sServerNumber;
        }

        public static CServerInfoReporter GetLoginMgmtClient()
        {
            return m_pLoginMgmtClient;
        }

        public static void PrintStartServerLog()
        {
            CServerLog.GetLogger().info("STARTING MM SERVER, BUILD DATE: {0}", BUILD_TIME);
            CServerLog.GetLogger().etcinfo("STARTING MM SERVER, BUILD DATE: {0}", BUILD_TIME);
            
            CServerLog.GetLogger().info("[WinMain] SERVER PORT : {0}", CServerConfig.GetServerRemotePort());
            
            CServerLog.GetLogger().info("Windows Directory : {0}",
                NativeUtil.IsUnix() ? "/"
                    : Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.System)));
            CServerLog.GetLogger().info("Current Directory : {0}", AppDomain.CurrentDomain.BaseDirectory);
        }

        internal static void UpdateServerDBInfo(int iConnectCount, int iLimitCount)
        {
            if (!CServerDataManager.Inited()) return;
            
            if (!CServerDataManager.AExecuteGameQuery(QUERY_MM_UPDATE_MIN_CU,
                null, null,
                iConnectCount, iLimitCount,
                CServerConfig.GetServerRemoteAddr(),
                CServerConfig.GetServerRemoteAddr(),
                CServerConfig.GetServerRemotePort()))
            {
                CServerLog.GetLogger().error("UpdateServerDBInfo ExecuteQuery Failed");
            }
        }

        public static int LoadDefaultCharacterData()
        {
            if (CServerDataManager.GetDatabaseManager() == null) return 1;
            
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_SELECT_ABUSENAME, out var cAbuseNameParser);
            CServerLog.GetLogger().info(
                "[ExecuteQuery:QUERY_SELECT_ABUSENAME][{0}]",
                CServerDataManager.GetQueryString(QUERY_SELECT_ABUSENAME));
            
            if (!bSuccess) return -3;

            while (cAbuseNameParser.Peek())
            {
                var szAbuseName = CBase64.Decode(cAbuseNameParser.GetString(1));
                m_lstAbuseNames.Add(szAbuseName);
            }
            
            bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_SELECT_UCC_ABUSESTRING, out var cUCCAbuseParser);
            CServerLog.GetLogger().info(
                "[ExecuteQuery:QUERY_SELECT_UCC_ABUSESTRING][{0}]",
                CServerDataManager.GetQueryString(QUERY_SELECT_UCC_ABUSESTRING));
            if (!bSuccess) return -10;

            if (cUCCAbuseParser.RowCount == 0)
            {
                CServerLog.GetLogger().info(
                    "[Nodata][{0}]",
                    CServerDataManager.GetQueryString(QUERY_SELECT_UCC_ABUSESTRING));
                return -12;
            }

            while (cUCCAbuseParser.Peek())
            {
                var szUCCAbuseWord = CBase64.Decode(cUCCAbuseParser.GetString(1));
                m_lstUCCAbuseWords.Add(szUCCAbuseWord);
                
                CServerLog.GetLogger().debug("UCC Abuse Word [{0}]", szUCCAbuseWord);
            }
            
            bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_SELECT_LEVELEPS, out var cLevelParser);
            CServerLog.GetLogger().info(
                "[ExecuteQuery:QUERY_SELECT_LEVELEPS][{0}]",
                CServerDataManager.GetQueryString(QUERY_SELECT_LEVELEPS));
           
            if (!bSuccess) return -20;

            var nMaxLevel = 0;
            var nMaxLevelExp = 0;
            for (var i = 0; i < MAX_LEVEL; i++)
            {
                if (!cLevelParser.Peek()) return -22;
                
                // SUB_CODE, LIMIT_VALUE
                var nLevel = cLevelParser.GetInt(1);
                var nLevelExp = cLevelParser.GetInt(2);

                m_aLevelLimits[i] = nLevelExp;
                //CLogger.GetLogger().info($"nLevel {nLevel} Exp {nLevelExp}");
                if (nLevelExp > nMaxLevelExp)
                {
                    nMaxLevel = nLevel;
                    nMaxLevelExp = nLevelExp;
                }
            }

            m_aLevelLimits[MAX_LEVEL - 1] = 199999999;
            
            FameSystem.GetInstance().SetMaxLevel(nMaxLevel);

            return 1;
        }
        
         public static int GetNumPercentageNextLevelEPs(CMMUserContext cContext, out int nSteppedLevel)
        {
            short nNewLevel = 0;
            int i;
            
            if (cContext.tStatInfo.nLevel == MAX_LEVEL - 1)
            {
                nSteppedLevel = 0;
                return 100;
            }

            if (cContext.tStatInfo.nExp > 0)
            {
                for (i = 0; i < MAX_LEVEL - 1; i++)
                {
                    if (cContext.tStatInfo.nExp > m_aLevelLimits[i])
                        nNewLevel = (short) (i + 1);
                    else
                        break;
                }

                if (nNewLevel < cContext.tStatInfo.nLevel) nNewLevel = cContext.tStatInfo.nLevel;

                if (nNewLevel == MAX_LEVEL - 1)
                {
                    nSteppedLevel = MAX_LEVEL - 1 - cContext.tStatInfo.nLevel;
                    if (nSteppedLevel > 0)
                    {
                        var szClanID = cContext.tStatInfo.szClanID;
                        if (string.IsNullOrEmpty(szClanID)) szClanID = "0";
                        CServerDataManager.AExecuteGameQuery(QUERY_INSERT_CF_LEVELUP_LOG, null, null,
                            cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, cContext.tStatInfo.nExp,
                            0, 0, 0, szClanID);
                        // nPlayCnt, nRoundCnt, nMissionSuccessCnt
                    }

                    if (nNewLevel != cContext.tStatInfo.nLevel) cContext.tStatInfo.nLevel = nNewLevel;
                    return 100;
                }
                else
                {
                    var nLimitValue = m_aLevelLimits[i];
                    int nNumPercentage;
                    if (i <= 0)
                    {
                        nNumPercentage = (int) (100 * cContext.tStatInfo.nExp / nLimitValue);
                    }
                    else
                    {
                        var nPrevLimitValue = m_aLevelLimits[i - 1];
                        nNumPercentage = (int) (100 * (cContext.tStatInfo.nExp - nPrevLimitValue) / (nLimitValue - nPrevLimitValue));
                    }
                    
                    nSteppedLevel = nNewLevel - cContext.tStatInfo.nLevel;
                    if (nSteppedLevel > 0)
                    {
                        var szClanID = cContext.tStatInfo.szClanID;
                        if (string.IsNullOrEmpty(szClanID)) szClanID = "0";
                        CServerDataManager.AExecuteGameQuery(QUERY_INSERT_CF_LEVELUP_LOG, null, null,
                            cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, cContext.tStatInfo.nExp,
                            0, 0, 0, szClanID);
                    }

                    if (nNewLevel != cContext.tStatInfo.nLevel) cContext.tStatInfo.nLevel = nNewLevel;
                    return nNumPercentage;
                }
            }

            nSteppedLevel = 0;
            return 0;
        }

        public static void LoadHostKickCountPolicy()
        {
            
        }

        public static void CheckHostKickUserCount()
        {
            var dwDayTime = (DateTime.Now.Year % 100) * 10000 + DateTime.Now.Month * 100 + DateTime.Now.Day;
            if (m_nLastCheckHostKickUserTime >= dwDayTime) return;
            m_nLastCheckHostKickUserTime = dwDayTime;
            
            var dwConnectedUser = 0;
            for (var i = 0; i < CServerConfig.GetServerMaxUser(); i++)
            {
                var cContext = GetNetworkManager()?.GetSocketContext(i);
                if (cContext == null || cContext.nClientKey == -1 || cContext.tStatInfo.nUserID == -1) continue;
                
                if (cContext.tStatInfo.nUserID == 0) continue;
                // reset...
                dwConnectedUser++;
            }
            
            CServerLog.GetLogger().info(
                "[CMainServer::CheckHostKickUserCount] new day starts ({0}), and reset all connected users ({1}).",
                dwDayTime, dwConnectedUser);
        }

        private static void CheckNewDay()
        {
            if (pSavedDateTime.Day != DateTime.Now.Day)
            {
                pSavedDateTime = DateTime.Now;

                CFeverSystem.GetInstance().OnNewDayStarts();
                CAttendanceSystem.GetInstance().OnNewDayStarts();
                CMileageSystem.GetInstance().OnNewDayStarts();
                CWeeklyWeapon.GetInstance().OnNewDayStarts();

                bRequireNewDayResetTodayInfo = true;
            }
            
            if (bRequireNewDayResetTodayInfo)
            {
                var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_RESET_PLAYER_TODAY_PLAY_INFOS, out _);
                // reset all player today kills etc
                if (bSuccess)
                {
                    bRequireNewDayResetTodayInfo = false;
                }
                else
                {
                    CServerLog.GetLogger().error("[CMainServer::CheckNewDay()] data->Success == FALSE!!!");
                }
            }
        }

        private static void InitMgmts()
        {
            m_pLoginMgmtClient = new CServerInfoReporter(
                CServerConfig.GetLoginMgmtIP(), CServerConfig.GetLoginMgmtPort(),
                CLoginMgmtNetworkHandler.OnNetworkMsg, true);
            
            CGlobalJoinServerManager.GetInstance().Init(
                CServerConfig.GetGlobalJoinIP(), CServerConfig.GetGlobalJoinPort());

            CBuddyRelayClient.GetInstance().Init(
                CServerConfig.GetBuddyRelayIP(), CServerConfig.GetBuddyRelayPort(),
                CRTMBuddyHandler.OnRelayNetworkMsg);

            var aszChannelName = CServerConfig.GetChannelName();
            var aszChannelShortName = CServerConfig.GetChannelShortName();
            for (short i = 0; i < MM_CHANNEL_MAX_COUNT; i++)
            {
                g_pChannelMgmt.InitChannelInfo(i, aszChannelName[i], aszChannelShortName[i],
                    CServerConfig.GetChannelRestrictOption(i),
                    CServerConfig.GetChannelRestrictMinLevel(i), CServerConfig.GetChannelRestrictMaxLevel(i),
                    CServerConfig.GetChannelRestrictMinKD(i), CServerConfig.GetChannelRestrictMaxKD(i));
            }
        }

        private static void CheckLoginMgmtConnection()
        {
            if (m_pLoginMgmtClient.IsConnected())
            {
                UpdateServerDBInfo(GetNetworkManager().GetSocket().GetClientCount(),
                    CServerConfig.GetServerMaxUser());
            }
            else
            {
                CServerLog.GetLogger().info("LoginMgmt Connect ATTEMPT");
                if (m_pLoginMgmtClient.Connect2Mgmt())
                {
                    CServerLog.GetLogger().info("Connected to LoginMgmt");
                    
                    UpdateServerDBInfo(GetNetworkManager().GetSocket().GetClientCount(),
                        CServerConfig.GetServerMaxUser());
                }
                else
                {
                    CServerLog.GetLogger().warn("FAILED to Connect LoginMgmt");
                }
            }
        }

        private static void CheckBuddyRelayConnection()
        {
            if (GetServerNumber() == -1) return;
            
            if (!CBuddyRelayClient.GetInstance().IsConnected())
            {
                CBuddyRelayClient.GetInstance().Connect();
            }
        }

        private static void InitTimerVariables()
        {
            bRequireNewDayResetTodayInfo = false;
            pSavedDateTime = DateTime.Now;

            m_dwTimerCount = 0;
            m_dwTimerDelayCount = 0;
        }

        private static void InitTimers()
        {
            InitTimerVariables();

            aTimer = new Timer {Interval = 1000};
            aTimer.Elapsed += TimerProc;
        }

        private static void StartTimers()
        {
            aTimer.Enabled = true;
            
            // Check First Time
            if (CServerConfig.GetUseLoginMgmt()) CheckLoginMgmtConnection();
            CheckBuddyRelayConnection();
        }

        private static bool CheckDiskSpace(string szLogDrive, int nHDDCheckValueGB)
        {
            return true;
        }

        private static void ReloadLoginMgmt()
        {
            if (!CServerConfig.GetUseLoginMgmt()) return;
            if (!m_pLoginMgmtClient.IsConnected()) return;

            var szLoginMgmtIP = CServerConfig.GetLoginMgmtIP();
            var usLoginMgmtPort = CServerConfig.GetLoginMgmtPort();

            if (CServerConfig.GetInstance().ReloadLoginMgmtSetting())
            {
                CServerLog.GetLogger().SettingCheck(
                    "================================================================================================");
                CServerLog.GetLogger().SettingCheck(
                    "[CHANGE_SETTING] LoginMgmt IP[{0}],Port[{1}] -> IP[{2}],Port[{3}]",
                    szLoginMgmtIP, usLoginMgmtPort,
                    CServerConfig.GetLoginMgmtIP(), CServerConfig.GetLoginMgmtPort());
                CServerLog.GetLogger().SettingCheck(
                    "================================================================================================");
                CServerLog.GetLogger().SettingCheck("\n\n\n");
            }
        }
        
        private static void TimerProc(object source, ElapsedEventArgs e)
        {
            var iInitialTickCount = Environment.TickCount;

            var dwTimerCount = Interlocked.Increment(ref m_dwTimerCount);
            
            if (dwTimerCount % 3 == 0)
            {
                CGlobalJoinServerManager.GetInstance().SendRoomInfo();
            }
            
            GetNetworkManager().InternalPushRecvBuffer(
                SV_PK.PROTOCOL_GAME_SERVER_PUSH_PACKET,
                SV_PK.PROTOCOL_ROOM_USER_CHECK);

            if (dwTimerCount % 7 == 0)
            {
                // AutoLeague connect
            }
            
            if (dwTimerCount % 13 == 0)
            {
                GetNetworkManager().InternalPushRecvBuffer(
                    SV_PK.PROTOCOL_GAME_SERVER_PUSH_PACKET,
                    SV_PK.PROTOCOL_ALIVE_CHECK_IN_ROOM);

                CMegaphone.GetInstance().Broadcast();
            }

            if (dwTimerCount % 17 == 0)
            {
                CGlobalJoinServerManager.GetInstance().ConnectToGlobalJoinServer();
                // ClanServer conenct
                if (CServerConfig.GetReloadLoginMgmtMode()) ReloadLoginMgmt();
                if (CServerConfig.GetUseLoginMgmt()) CheckLoginMgmtConnection();
                CheckBuddyRelayConnection();
                // AAServer Connect
            }
            
            // Kicktable

            if (dwTimerCount % 59 == 0)
            {
                GetNetworkManager().AliveCheck();
            }

            if (dwTimerCount % 10 == 0)
            {
                CBuddyRelayClient.GetInstance().Pulse();
                
                GetNetworkManager().InternalPushRecvBuffer(
                    SV_PK.PROTOCOL_GAME_SERVER_PUSH_PACKET,
                    SV_PK.PROTOCOL_ANTI_ADD_INFO);
            }

            CheckNewDay();
            CWeeklyWeapon.GetInstance().CheckNewBoxArrival();
            
            if (dwTimerCount % 600 == 0)
            {
                // CodeHunter Session
            }
            
            if (dwTimerCount % 600 == 0)
            {
                LoadHostKickCountPolicy();
            }

            if (dwTimerCount % 60 == 0)
            {
                CheckHostKickUserCount();
            }
            
            if (DateTime.Now.Minute == 0 && DateTime.Now.Second == 0)
            {
                GetNetworkManager().InternalPushRecvBuffer(
                    SV_PK.PROTOCOL_GAME_SERVER_GAME_MANAGER,
                    SV_PK.PROTOCOL_GAME_SERVER_GAME_LOG);
            }
            
            if (dwTimerCount % 60 == 0)
            {
                // Mission
                // Achieve
                // Badge
                FameSystem.GetInstance().Reload();
            }

            if (CServerConfig.GetUseLoginMgmt())
            {
                m_pLoginMgmtClient.CheckHeartbeat();
            }
            
            if (GetServerNumber() != -1)
            {
                CGMSConnHandlerList.GetInstance().UpdateConnection();
            }

            // Check HDD
            if (!CheckDiskSpace("C", CServerConfig.GetHDDCheckValueGB())) // && UsePMS
            {
                var szMsg = string.Format(
                    "IP : {0}, INDEX : {1} Server has Low space, Please Check HDD, HDD Space Less than {2}GB",
                    CServerConfig.GetServerRemoteAddr(), GetServerNumber(), CServerConfig.GetHDDCheckValueGB());

                CServerLog.GetLogger().info("notify to pms : {0}, ret: {1}", szMsg, 0);
            }

            m_dwTimerDelayCount++;
            if (Environment.TickCount - iInitialTickCount > 20000)
            {
                CServerLog.GetLogger().info("Thread Check [TimerProc()] : 20Sec, Count : {0}", m_dwTimerDelayCount);
                m_dwTimerDelayCount = 0;
            }
        }

        public static void CleanUp()
        {
            if (g_pNetworkMgr != null)
            {
                for (var i = 0; i < CServerConfig.GetServerMaxUser(); i++)
                {
                    var cContext = g_pNetworkMgr.GetSocketContext(i);
                    if (cContext != null && cContext.tStatInfo.nUserID != -1)
                        g_pNetworkHandler.ProcessFinishedClient(cContext);
                }
            }

            aTimer?.Stop();
        }

        public static CNetworkMgr GetNetworkManager()
        {
            return m_cNetworkMgr;
        }

        public static bool RunNetworkManager()
        {
            g_pNetworkHandler = new CGameNetworkHandler();
            g_pChannelMgmt = new CChannelMgmt();
            m_cNetworkMgr = new CNetworkMgr(CServerConfig.GetServerMaxUser(), CServerConfig.GetBufferSize(),
                CServerConfig.GetServerRemoteAddr(), CServerConfig.GetServerRemotePort());

            if (!m_cNetworkMgr.Listen()) return false;
            m_cNetworkMgr.GetSocket().AcceptEvent += g_pNetworkHandler.OnAccept;
            m_cNetworkMgr.GetSocket().ReceiveEvent += CProcessClientData.OnReceiveData;
            m_cNetworkMgr.GetSocket().ProcessCloseEvent += CProcessCloseClient.OnCloseSocket;
            g_pNetworkMgr = m_cNetworkMgr;
            
            InitMgmts();
            InitTimers();
            StartTimers();
            CServerLog.GetLogger().info("[CMainServer::RunNetworkManager] RunNetworkManager OK");
                
            return true;

        }
    }
}