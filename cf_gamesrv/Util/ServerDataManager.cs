using System;
using System.Collections.Generic;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Commons.Native;
using DBGWMGR;
using Network.Protocol;
using Network.Server;
using Network.SharedFolder;

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.Util
{
    public class CServerDataManager
    {
        private static CDBGWManager m_databaseMgr;
        private static bool m_bInited;

        public static bool AdminIPCheck_ExecuteQuery(CMMUserContext cContext)
        {
            return true;
        }

        public static bool SelectWaveUserInfo_ExecuteQuery(CMMUserContext cContext)
        {
            return true;
        }
        
        public static bool LoadWaveUserInfo(CMMUserContext cContext)
        {
            return SelectWaveUserInfo_ExecuteQuery(cContext);
        }

        public static void UpdateUserGPAndLevel_ExecuteQuery(long lUSN, int nLevel, int nGamePoint)
        {
            var bSuccess = AExecuteGameQuery(QUERY_UPDATE_USER_GP_AND_LEVEL, null, null, nGamePoint, nLevel, lUSN);
            
            if (!bSuccess)
            {
                CServerLog.LogStorage("UpdateUserGPAndLevel_ExecuteQuery failed");
            }
        }

        public static bool SetItemStorageMovement(CMMUserContext cContext, string szItemId, string szFromItemCode,
            uint dwStorageType, out long n64StorageSRL)
        {
            n64StorageSRL = 0;

            var bSuccess = ExecuteGameSP(
                STORE_USER_STORAGE_INSERT, out var cParser,
                cContext.tStatInfo.nUserID, szItemId, 
                CServerConfig.USE_STORAGE_CONTINUE ? 1 : 0, 
                szFromItemCode, dwStorageType.ToString("00"));

            if (!bSuccess)
            {
                CServerLog.LogStorage("SetItemStorageMovement execute query failed");
                return false;
            }

            if (cParser.Result < 0)
            {
                CServerLog.LogStorage(
                    "SetItemStorageMovement g_cGDBGWParser.dbgetlonglong( 0), USN : {0}, ItemID : {1}, " +
                    "dwStorageType : {2}, n64StorageSRL : {3};",
                    cContext.tStatInfo.nUserID, szItemId,
                    dwStorageType, n64StorageSRL);
                return false;
            }

            cContext.tStatInfo.nStorageItemCount++;
            return true;
        }

        public static void UseItem_ExecuteQuery(long lUSN, long[] aInvenSrl, int[] nUseCount, int nItemCount)
        {
            if (nItemCount <= 0) return;

            for (var i = 0; i < nItemCount; i++)
            {
                if (nUseCount[i] == 0) continue;
                
                var bSuccess = ExecuteGameSP(
                    STORE_USE_ITEM, out var cParser,
                    lUSN, 93, aInvenSrl[i], "DUMMY", -nUseCount[i]);
                if (!bSuccess || cParser == null)
                    CServerLog.GetLogger().error("failed execute query - store use item");
            }
        }
        
        public static bool UpdateMedal(CMMUserContext cContext, int iMedalKind, int iMedalLev)
        {
            var bSuccess = ExecuteGameSP(
                STORE_UPDATE_USER_MEDAL, out var cParser,
                cContext.tStatInfo.nUserID, iMedalKind, iMedalLev);

            if (!bSuccess)
            {
                return false;
            }

            if (cParser.Result != 1)
            {
                CServerLog.GetLogger().info(
                    "CServerDataManager::UpdateMedal [ExecuteQuery Failed][nSPErr: {0}]", 
                    cParser.Result);
                return false;
            }

            return true;
        }

        public static bool CheckUserConnectLevelLimit(long lUSN, int nLevel)
        {
            if (CServerConfig.GetServerLowProperty() == SERVERLOWPROPERTY.LEVEL_LIMIT &&
                (nLevel < CServerConfig.GetServerLowLimit() || nLevel > CServerConfig.GetServerHighLimit()))
            {
                CServerLog.GetLogger().warn($"{lUSN}는 해당되지 않는 레벨의 유저입니다.");
                CServerLog.GetLogger().etcinfo($"[CloseClient()Ex]usn({lUSN}), GetServerLowProperty() == LEVEL_LIMIT");
                return false;
            }
            
            return true;
        }

        public static void UpdateDBFeverSystemInfo(CMMUserContext cContext, bool bStepped)
        {
            if (cContext.tStatInfo.nUserID == -1)
            {
                CServerLog.PrintFeverSystemLog("[UpdateDBFeverSystemInfo fail] usn | {0}", cContext.tStatInfo.nUserID);
                return;
            }
            
            var iEndFeverTime = 0;
            if (bStepped)
            {
                iEndFeverTime = cContext.tStatInfo.iEndFeverTime;
                if (cContext.tStatInfo.byFeverLevel == 5) iEndFeverTime = -1;
            }

            var bSuccess = AExecuteGameSP(STORE_SET_USER_FEVER_INFO, null, null,
                cContext.tStatInfo.nUserID, cContext.tStatInfo.byFeverLevel, cContext.tStatInfo.iFeverTime,
                iEndFeverTime, cContext.tStatInfo.byFeverStep,
                DateTime.Today.AddDays(1).ToString("yyyyMMddHHmm"));
            
            if (!bSuccess) CServerLog.GetLogger().info("CServerDataManager::UpdateDBFeverSystemInfo ExecuteQuery Failed");
        }
        
        public static void UpdateUserAttendanceInfo(CMMUserContext cContext)
        {
            var bSuccess = AExecuteGameSP(STORE_SET_USER_ATTENDANCE_INFO, null, null,
                cContext.tStatInfo.nUserID, cContext.tStatInfo.iAttendanceDay,
                cContext.tStatInfo.bAttendanceRewarded ? 1 : 0,
                cContext.tStatInfo.bAttendanceWeekendRewarded ? 1 : 0,
                DateTime.Today.ToString("yyyyMMdd"));
            
            if (!bSuccess) CServerLog.GetLogger().info("CServerDataManager::UpdateUserAttendanceInfo ExecuteQuery Failed");
        }
        
        public static void AddUserGamePoint(CMMUserContext cContext, int nAdd)
        {
            cContext.tStatInfo.nGamePoint += nAdd;
            var bSuccess = AExecuteGameQuery(QUERY_ADD_USER_GP, null, null, 
                nAdd, cContext.tStatInfo.nUserID);
            
            if (!bSuccess) CServerLog.PrintPrimaryError(
                "CServerDataManager::AddUserGamePoint ExecuteQuery Failed | usn {0}, add {1}",
                cContext.tStatInfo.nUserID, nAdd);
        }
        
        public static void InsertFeverGaugeLog(long lUSN, int iFeverLevel, int iFeverGauge)
        {
            var now = DateTime.Now;
            var bSuccess = AExecuteGameQuery(QUERY_INSERT_FEVER_GAUGE_LOG, null, null,
                now.ToString("dd"), now.ToString("yyyyMMddHHmmss"), 61, lUSN, iFeverLevel, iFeverGauge);

            if (!bSuccess) CServerLog.GetLogger().info("CServerDataManager::InsertFeverGaugeLog ExecuteQuery Failed");
        }
        
        public static void InsertFeverRewardLog(long lUSN, int iRewardStep, int iRewardType, long lRewardValue)
        {
            var now = DateTime.Now;
            var bSuccess = AExecuteGameQuery(QUERY_INSERT_FEVER_REWARD_LOG, null, null,
                now.ToString("dd"), now.ToString("yyyyMMddHHmmss"), lUSN, iRewardStep, iRewardType, lRewardValue);

            if (!bSuccess) CServerLog.GetLogger().info("CServerDataManager::InsertFeverRewardLog ExecuteQuery Failed");
        }
        
        public static bool LoadBuddyBlockList(CMMUserContext cContext)
        {
            var bSuccess = ExecuteGameQuery(
                QUERY_SELECT_USER_BLOCK_LIST, out var cParser,
                cContext.tStatInfo.nUserID);
            if (!bSuccess)
            {
                cContext.tStatInfo.bBlockListCached = false;
                CServerLog.GetLogger().error("cannot load block list on USN: {0}", cContext.tStatInfo.nUserID);
                return false;
            }
            
            cContext.tStatInfo.dBlockList ??= new Dictionary<long, string>();
            cContext.tStatInfo.dBlockList.Clear();

            var nCount = 0;

            while (cParser.Peek())
            {
                if (nCount >= 100) break;

                var lUSN = cParser.GetLong(1);
                var szNick = CBase64.Decode(cParser.GetString(2));
                cContext.tStatInfo.dBlockList[lUSN] = szNick;

                nCount++;
            }

            cContext.tStatInfo.bBlockListCached = true;
            
            return true;
        }

        public static bool SetAchieveNotify(long lUSN, int nMainIndex)
        {
            var bSuccess = ExecuteGameQuery(
                QUERY_SET_USER_ACHIEVEMENT_NOTIFY, out var cParser,
                lUSN, nMainIndex);

            return bSuccess && cParser != null;
        }
        
        #region Base Methods
        
        // Queries ...
        
        public static bool ExecuteGameQuery(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteQuery(
                eQuery,
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetGameDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool ExecuteGuildQuery(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteQuery(
                eQuery,
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetGuildDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool ExecuteEventQuery(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteQuery(
                eQuery,
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetEventDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool ExecuteLogQuery(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteQuery(
                eQuery,
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetLogDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool AExecuteGameQuery(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteQuery(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetGameDBAlias(),
                pCallback, 
                objPassThruParam, 
                aParams);
        }
        
        public static bool AExecuteGuildQuery(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteQuery(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetGuildDBAlias(),
                pCallback, 
                objPassThruParam, 
                aParams);
        }
        
        public static bool AExecuteEventQuery(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteQuery(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal,
                CServerConfig.GetEventDBAlias(),
                pCallback, 
                objPassThruParam, 
                aParams);
        }
        
        public static bool AExecuteLogQuery(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteQuery(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetLogDBAlias(),
                pCallback, 
                objPassThruParam, 
                aParams);
        }
        
        // Stored Procedure ...
        
        public static bool ExecuteGameSP(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteSP(
                eQuery, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetGameDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool ExecuteGuildSP(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteSP(
                eQuery,
                GDBGW_PK.PRIORITY.Normal,
                CServerConfig.GetGuildDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool ExecuteEventSP(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteSP(
                eQuery,
                GDBGW_PK.PRIORITY.Normal,
                CServerConfig.GetEventDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool ExecuteLogSP(E_GDBGW_DEFS eQuery, out CGDBGWParser cParser, params object[] aParams)
        {
            return m_databaseMgr.ExecuteSP(
                eQuery,
                GDBGW_PK.PRIORITY.Normal,
                CServerConfig.GetLogDBAlias(),
                out cParser,
                aParams);
        }
        
        public static bool AExecuteGameSP(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteSP(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetGameDBAlias(), 
                pCallback,
                objPassThruParam, 
                aParams);
        }
        
        public static bool AExecuteGuildSP(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteSP(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetGuildDBAlias(), 
                pCallback,
                objPassThruParam, 
                aParams);
        }
        
        public static bool AExecuteEventSP(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteSP(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetEventDBAlias(), 
                pCallback,
                objPassThruParam, 
                aParams);
        }
        
        public static bool AExecuteLogSP(
            E_GDBGW_DEFS eQueryId,
            CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam,
            params object[] aParams)
        {
            return m_databaseMgr.AExecuteSP(
                eQueryId, 
                GDBGW_PK.PRIORITY.Normal, 
                CServerConfig.GetLogDBAlias(), 
                pCallback,
                objPassThruParam, 
                aParams);
        }
        
        // End
        
        public static bool InitDatabaseManager(string szServerName, string szRemoteIP)
        {
            if (m_databaseMgr != null)
            {
                CServerLog.GetLogger().error("InitDatabaseManager() - m_databaseMgr already!!!");
                return false;
            }
            
            m_databaseMgr = CServerConfig.GetMockDatabase()
                ? new CDBGWManager(CreateMock())
                : new CDBGWManager(szServerName, szRemoteIP);
            m_bInited = m_databaseMgr.Init();
            return m_bInited;
        }

        private static CGDBGWMock CreateMock()
        {
            var cMock = new CGDBGWMock();
            cMock.LoadFixtureDirectory(CServerConfig.GetMockDataPath());
            return cMock;
        }
        
        public static string GetQueryString(E_GDBGW_DEFS eQuery)
        {
            return m_databaseMgr.GetReqStr(eQuery);
        }

        public static CDBGWManager GetDatabaseManager()
        {
            return m_databaseMgr;
        }

        public static bool Inited()
        {
            return m_bInited;
        }
        
        #endregion
    }
}