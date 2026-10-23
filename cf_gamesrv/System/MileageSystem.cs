using System;
using System.Collections.Generic;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.System
{
    public class CMileageSystem : CSingleton<CMileageSystem>
    {
        public struct MILEAGE_ITEM
        {
            public byte tSeasonNum;
            public string szItemID;
            public int iCoolTimeType;
            public int iCoolTimeMin;
        }

        public struct MILEAGE_ITEM_COOLTIME
        {
            public string szItemCode;
            public DateTime dtCoolTime;
            public bool bLimitItem;
        }
        
        public class CMileageCoolTimeInfo
        {
            public List<MILEAGE_ITEM_COOLTIME> aItems = new List<MILEAGE_ITEM_COOLTIME>();
        }

        private const int MAX_MP_KEEP_COUNT = 12000;
        
        private byte m_tSeasonNum;
        private List<MILEAGE_ITEM> m_lstMileageItems = new List<MILEAGE_ITEM>();
        private Dictionary<long, CMileageCoolTimeInfo> m_dicUserCoolTimeInfos =
            new Dictionary<long, CMileageCoolTimeInfo>();
        private DateTime dtNextMonth;
        private CPacket m_cCalendarPacket;

        public int GetNextResetTime()
        {
            return (int) (dtNextMonth - DateTime.Now).TotalSeconds;
        }

        public bool AddMileagePoint(CMMUserContext cContext, int iAddMileagePoint)
        {
            cContext.tStatInfo.nMileagePoint += iAddMileagePoint;
            cContext.tStatInfo.nTodayMP += iAddMileagePoint;
            
            var bSuccess = CServerDataManager.AExecuteGameQuery(QUERY_UPDATE_USER_MP, null, null,
                cContext.tStatInfo.nMileagePoint, cContext.tStatInfo.nUserID);
            
            if (!bSuccess) CServerLog.GetLogger().info("CMileageSystem::AddMileagePoint ExecuteQuery Failed");
            return bSuccess;
        }

        public BUYITEM CheckBuy(long lUSN, string szItemCode, string szItemId)
        {
            var info = GetUserCoolTimeInfo(lUSN);
            if (info == null)
            {
                CServerLog.PrintMileageSystemLog("CheckBuy - usercooltimeinfo is NULL! usn {0}", lUSN);
                return BUYITEM.BUYITEM_MPOINT_INCORRECT_INFO;
            }
            
            var iItemIndex = m_lstMileageItems.FindIndex(x => x.szItemID == szItemId 
                                                              && (x.tSeasonNum == 0 ||
                                                                  x.tSeasonNum == m_tSeasonNum));
            if (iItemIndex == -1)
            {
                CServerLog.PrintMileageSystemLog("not found item! usn {0}, szItemId {1}", lUSN, szItemId);
                return BUYITEM.BUYITEM_MPOINT_INCORRECT_INFO;
            }
            
            /*if (m_lstMileageItems[iItemIndex].tSeasonNum != m_tSeasonNum)
            {
                CServerLog.PrintMileageSystemLog(
                    "CheckBuy - incorrect season info! usn {0} (cur {1}, item {2})", 
                    lUSN, m_tSeasonNum, m_lstMileageItems[iItemIndex].tSeasonNum);
                return BUYITEM.BUYITEM_MPOINT_INCORRECT_INFO;
            }*/

            var iIndex = info.aItems.FindIndex(x => x.szItemCode == szItemCode);
            if (iIndex != -1 && info.aItems[iIndex].dtCoolTime > DateTime.Now)
                if (info.aItems[iIndex].bLimitItem)
                    return BUYITEM.BUYITEM_MPOINT_LIMIT_ITEM;
                else
                    return BUYITEM.BUYITEM_MPOINT_COOLDOWN;

            return BUYITEM.BUYITEM_SUCCESS;
        }
        
        public void OnBuyItem(long lUSN, string szItemId, string szItemCode)
        {
            var iIndex = m_lstMileageItems.FindIndex(x => x.szItemID == szItemId 
                                                          && (x.tSeasonNum == 0 ||
                                                              x.tSeasonNum == m_tSeasonNum));
            if (iIndex == -1) return;

            DateTime dtCoolTime;
            if (m_lstMileageItems[iIndex].iCoolTimeType == 0)
            {
                if (m_lstMileageItems[iIndex].iCoolTimeMin == 0) return;
                
                dtCoolTime = DateTime.Now.AddMinutes(m_lstMileageItems[iIndex].iCoolTimeMin);
                
                AddUserCoolTimeItem(lUSN, szItemCode, dtCoolTime);
            }
            else if (m_lstMileageItems[iIndex].iCoolTimeType == 1) // daily limit
            {
                dtCoolTime = new DateTime(
                    DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day,
                    6, 0, 0);
                dtCoolTime = dtCoolTime.AddDays(1);
                
                AddUserCoolTimeItem(lUSN, szItemCode, dtCoolTime, true);
            } else if (m_lstMileageItems[iIndex].iCoolTimeType == 2) // weekly limit
            {
                dtCoolTime = new DateTime(
                    DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day,
                    6, 0, 0);

                do
                    dtCoolTime = dtCoolTime.AddDays(1);
                while (dtCoolTime.DayOfWeek != DayOfWeek.Monday);
                
                AddUserCoolTimeItem(lUSN, szItemCode, dtCoolTime, true);
            }
            else
            {
                CServerLog.PrintMileageSystemLog(
                    "unknown cooltimetype {0} szItemId {1}",
                    m_lstMileageItems[iIndex].iCoolTimeType,
                    szItemId);
                return;
            }

            CServerLog.PrintMileageSystemLog(
                "OnBuyItem usn {0} szItemId {1} szItemCode {2} cooltimetype {3} cooltimemin {4}", 
                lUSN, szItemId, szItemCode,
                m_lstMileageItems[iIndex].iCoolTimeType,
                m_lstMileageItems[iIndex].iCoolTimeMin);
        }

        public void AddUserCoolTimeItem(long lUSN, string szItemCode, DateTime dtCoolTime, bool bLimitItem = false)
        {
            var info = GetUserCoolTimeInfo(lUSN);
            if (info == null)
            {
                CServerLog.PrintMileageSystemLog("AddUserCoolTimeItem - usercooltimeinfo is NULL! usn {0}", lUSN);
                return;
            }
            
            info.aItems.Add(new MILEAGE_ITEM_COOLTIME()
            {
                szItemCode = szItemCode,
                dtCoolTime = dtCoolTime,
                bLimitItem = bLimitItem
            });

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_INSERT_USER_MILEAGE_COOLTIME, out _,
                lUSN,
                szItemCode,
                dtCoolTime.ToString("yyyyMMddHHmmss"),
                bLimitItem ? "Y" : "N");

            if (!bSuccess)
            {
                CServerLog.PrintMileageSystemLog("AddUserCoolTimeItem - ExecuteQuery Failed! usn {0}", lUSN);
                return;
            }
        }

        private CMileageCoolTimeInfo GetUserCoolTimeInfo(long lUSN)
        {
            return !m_dicUserCoolTimeInfos.ContainsKey(lUSN) ? null : m_dicUserCoolTimeInfos[lUSN];
        }
        
        private void AddUserCoolTimeInfo(long lUSN, CMileageCoolTimeInfo cMileageCoolTimeInfo)
        {
            if (m_dicUserCoolTimeInfos.ContainsKey(lUSN))
            {
                CServerLog.PrintMileageSystemLog("AddUserCoolTimeInfo - already exists usn {0}!", lUSN);
                return;
            }
            
            m_dicUserCoolTimeInfos.Add(lUSN, cMileageCoolTimeInfo);
        }
        
        public void RemoveUserCoolTimeInfo(long lUSN)
        {
            if (!m_dicUserCoolTimeInfos.ContainsKey(lUSN))
            {
                //CServerLog.PrintMileageSystemLog("RemoveUserCoolTimeInfo - not exists usn {0}!", lUSN);
                return;
            }
            
            m_dicUserCoolTimeInfos.Remove(lUSN);
        }

        public void ResetUserMileagePointAndCoolTime(CMMUserContext cContext, bool bFirst = false)
        {
            cContext.tStatInfo.nMileagePoint = 
                cContext.tStatInfo.nMileagePoint > MAX_MP_KEEP_COUNT ? MAX_MP_KEEP_COUNT : cContext.tStatInfo.nMileagePoint;

            CServerDataManager.ExecuteGameQuery(
                QUERY_RESET_USER_MILEAGE_POINT, out _,
                cContext.tStatInfo.nMileagePoint,
                DateTime.Now.ToString("yyyyMMdd"),
                cContext.tStatInfo.nUserID);

            if (!bFirst)
            {
                CServerDataManager.ExecuteGameQuery(
                    QUERY_DELETE_USER_MILEAGE_COOLTIME_INFO, out _,
                    cContext.tStatInfo.nUserID);
            }
        }
        
        public void OnNewDayStarts()
        {
            if (DateTime.Now.Day == 1)
            {
                InitCalendarPacket();
                
                var dtNow = DateTime.Now;
                dtNextMonth = new DateTime(dtNow.Year, dtNow.Month, 1).AddMonths(1);

                CServerLog.PrintMileageSystemLog("new month start, reset all cooltime and mileage point");
                CServerLog.PrintMileageSystemLog("time until next reset: {0}", GetNextResetTime());
                
                // set to new season
                m_tSeasonNum = (byte) DateTime.Now.Month;
                
                foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                {
                    var cContext = (CMMUserContext) userTokenBase;
                    if (cContext.tStatInfo.nUserID != -1)
                    {
                        ResetUserMileagePointAndCoolTime(cContext);

                        m_dicUserCoolTimeInfos[cContext.tStatInfo.nUserID].aItems.Clear();
                    }
                }

            }
        }

        public byte GetSeasonNum()
        {
            return m_tSeasonNum;
        }

        public bool Init()
        {
            if (CServerConfig.GetMileageSeasonNum() >= 1 && CServerConfig.GetMileageSeasonNum() <= 12)
                m_tSeasonNum = CServerConfig.GetMileageSeasonNum();
            else
                m_tSeasonNum = (byte) DateTime.Now.Month;
            CServerLog.PrintMileageSystemLog("mileage season num: {0}", m_tSeasonNum);
            if (!LoadMileageCoolTimeInfo()) return false;
            
            var dtNow = DateTime.Now;
            dtNextMonth = new DateTime(dtNow.Year, dtNow.Month, 1).AddMonths(1);
            CServerLog.PrintMileageSystemLog("time until next reset: {0}", GetNextResetTime());
            
            return true;
        }
        
        public bool LoadMileageCoolTimeInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_SELECT_MILEAGE_ITEM_INFO, out var cParser);

            if (!bSuccess) return false;

            if (cParser.RowCount != 0)
            {
                while (cParser.Peek())
                {
                    m_lstMileageItems.Add(new MILEAGE_ITEM
                    {
                        tSeasonNum = cParser.GetByte(1),
                        szItemID = cParser.GetString(2),
                        iCoolTimeType = cParser.GetInt(3),
                        iCoolTimeMin = cParser.GetInt(4)
                    });
                }
            }
            
            InitCalendarPacket();
            
            CServerLog.PrintMileageSystemLog("loaded a total of {0} mileage items", m_lstMileageItems.Count);

            return true;
        }
        
        public void SendCoolTimeInfo(CMMUserContext cContext)
        {
            var stDateNow = DateTime.Now.ToString("yyyyMMddHHmmss");

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_USER_MILEAGE_COOLTIME, out var cParser,
                cContext.tStatInfo.nUserID, stDateNow);

            var tCoolTimeInfo = new MM_PK.PROTO_MILEAGE_USER_ITEM_COOLTIME();
            tCoolTimeInfo.sItemCount = 0;
            tCoolTimeInfo.aItemCodes = new MM_PK.ITEMCODE[P_SZ.MAX_MILEAGE_COOLTIME_ITEM_COUNT];
            tCoolTimeInfo.aCoolTimes = new ITEM_TIME[P_SZ.MAX_MILEAGE_COOLTIME_ITEM_COUNT];
            
            var cMileageCoolTimeInfo = new CMileageCoolTimeInfo();

            if (bSuccess && cParser.RowCount != 0)
            {
                for (var i = 0; i < P_SZ.MAX_MILEAGE_COOLTIME_ITEM_COUNT; i ++)
                {
                    tCoolTimeInfo.aCoolTimes[i].wYear = 3000;
                    tCoolTimeInfo.aCoolTimes[i].wMonth = 12;
                    tCoolTimeInfo.aCoolTimes[i].wDay = 31;
                    tCoolTimeInfo.aCoolTimes[i].wHour = 23;
                    tCoolTimeInfo.aCoolTimes[i].wMinute = 59;
                }

                var iCurrent = 0;
                while (cParser.Peek())
                {
                    var szItemCode = cParser.GetString(1);
                    DateTime.TryParse(cParser.GetString(2), out var dtCoolTime);
                    var bLimitItem = cParser.GetString(3) == "Y";

                    tCoolTimeInfo.aItemCodes[iCurrent].szItemCode = szItemCode;
                    CSharedMethod.CopyToItemTime(dtCoolTime, ref tCoolTimeInfo.aCoolTimes[iCurrent]);
                    iCurrent++;

                    cMileageCoolTimeInfo.aItems.Add(new MILEAGE_ITEM_COOLTIME
                    {
                        szItemCode = szItemCode,
                        dtCoolTime = dtCoolTime,
                        bLimitItem = bLimitItem
                    });
                }
                
                tCoolTimeInfo.sItemCount = (short) iCurrent;
            }

            AddUserCoolTimeInfo(cContext.tStatInfo.nUserID, cMileageCoolTimeInfo);

            var cPacket = new CPacket();
            cPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_MILEAGE_SYSTEM);
            cPacket.SetThirdClass(MM_PK.PROTOCOL_MILEAGE_USER_ITEM_COOLTIME);
            cPacket.CopyToUserDataArea(tCoolTimeInfo);

            CServer.SendMessage(cContext, cPacket);
        }

        private void InitCalendarPacket()
        {
            var tCalendar = new MM_PK.PROTO_MILEAGE_SEASON_DAYS_INFO();
            
            tCalendar.aMonths = new int[12];
            tCalendar.aDays = new int[12];
            for (var i = 0; i < 12; i++)
            {
                tCalendar.aMonths[i] = i + 1;
                tCalendar.aDays[i] = DateTime.DaysInMonth(DateTime.Now.Month, i + 1);
            }

            m_cCalendarPacket = new CPacket();
            m_cCalendarPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            m_cCalendarPacket.SetSecondClass(MM_PK.PROTOCOL_MILEAGE_SYSTEM);
            m_cCalendarPacket.SetThirdClass(MM_PK.PROTOCOL_MILEAGE_SEASON_DAYS_INFO);
            m_cCalendarPacket.CopyToUserDataArea(tCalendar);
        }

        public void SendCalendar(CMMUserContext cContext)
        {
            CServer.SendMessage(cContext, m_cCalendarPacket);
        }

        public string OnPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case MM_PK.PROTOCOL_MILEAGE_ENTER_REQ:
                    CGameNetworkHandler.OnRequestMileageEnter(cContext, cPacket);
                    return "MILEAGE_ENTER_REQ";
                default:
                    CServerLog.PrintMileageSystemLog(
                        "[CMileageSystem::OnPacket] invalid client packet, third class = {0}",
                        cPacket.GetThirdClass());
                    return "";
            }
        }
    }
}