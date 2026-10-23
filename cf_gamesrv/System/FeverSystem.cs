using System;
using System.Collections.Generic;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using DBGWMGR;
using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.System
{
    public enum FEVER_LEVEL
    {
        F1,
        F2,
        F3,
        F1_FEVER,
        F2_FEVER,
        F3_FEVER
    }
    
    public class CFeverSystem : CSingleton<CFeverSystem>
    {
        private const int MAX_DAY_OF_WEEK = 7;
        private const int MAX_FEVER_REWARD_STEP = 3;

        public struct FeverRewardInfo
        {
            public int iRewardPercent;
            public MM_PK.FEVERREWARDTYPE eRewardType;
            public string szRewardValue;
            public long lRewardValue;
        }

        public struct FeverInfo
        {
            public int iFeverLevel;
            public int iPointGauge;
            public int iPointNormal;
            public int iPointFever;
            public int iFeverMinute;
            public int iRewardGauge1;
            public int iRewardGauge2;
            public int iBonusGPPercent;
            public int iBonusEPPercent;
            public int iBonusAPPercent;
            public int iRewardMPCount;
        }

        private readonly List<FeverRewardInfo>[,] m_aFeverRewards;
        private readonly FeverInfo[,] m_aFeverInfo;
        private short m_wDayOfWeek;

        public CFeverSystem()
        {
            m_aFeverInfo = new FeverInfo[P_SZ.MAX_FEVER_LEVEL, MAX_DAY_OF_WEEK];
            m_aFeverRewards = new List<FeverRewardInfo>[P_SZ.MAX_FEVER_LEVEL, MAX_FEVER_REWARD_STEP];
        }

        public List<FeverRewardInfo> GetFeverRewardInfoList(int iFeverLevel, int iRewardStep)
        {
            return m_aFeverRewards[iFeverLevel, iRewardStep];
        }

        public FeverInfo GetFeverInfo(int iFeverLevel, short wDayOfWeek)
        {
            return m_aFeverInfo[iFeverLevel, wDayOfWeek];
        }
        
        public ref FeverInfo GetFeverInfo(int iFeverLevel)
        {
            return ref m_aFeverInfo[iFeverLevel, m_wDayOfWeek];
        }
        
        public FeverInfo? TryGetFeverInfo(int iFeverLevel)
        {
            if (iFeverLevel >= m_aFeverInfo.GetLength(0)) return null;
            if (m_wDayOfWeek >= m_aFeverInfo.GetLength(1)) return null;
            
            return m_aFeverInfo[iFeverLevel, m_wDayOfWeek];
        }

        public short GetDayOfWeek()
        {
            return m_wDayOfWeek;
        }
        
        public void SetDayOfWeek(short wDayOfWeek)
        {
            m_wDayOfWeek = wDayOfWeek;
            CServerLog.PrintFeverSystemLog("SetDayOfWeek() Changed DayOfWeek, m_nDayOfWeek => {0} ", wDayOfWeek);
        }

        public void Fever_Ping(CMMUserContext cContext, int iDifGauge)
        {
            var byFeverLevel = cContext.tStatInfo.byFeverLevel;
            if (byFeverLevel >= 3) byFeverLevel -= 3;

            var tFeverInfo = GetFeverInfo(byFeverLevel);

            var iNewGauge = 0;
            var bAddLuckyGauge = false;
            
            if (!cContext.tStatInfo.bJoined)
            {
                iNewGauge = tFeverInfo.iPointNormal * iDifGauge;
            }
            else
            {
                if (cContext.tStatInfo.byFeverLevel >= 3 && cContext.tStatInfo.byFeverLevel <= 5)
                {
                    cContext.tStatInfo.nFerverBonusEPPercent = tFeverInfo.iBonusEPPercent;
                    cContext.tStatInfo.nFerverBonusGPPercent = tFeverInfo.iBonusGPPercent;
                    cContext.tStatInfo.nFerverBonusAPPercent = tFeverInfo.iBonusAPPercent;
                }
                
                if (cContext.tStatInfo.byFeverLevel != 5)
                {
                    iNewGauge = tFeverInfo.iPointFever * iDifGauge;
                    bAddLuckyGauge = true;
                }
            }

            if (iNewGauge != 0)
            {
                var iFeverBoost = GetAddVVIPFeverBoostValue(cContext, iNewGauge);
                if (bAddLuckyGauge)
                {
                    cContext.tStatInfo.nFeverGameGauge += iFeverBoost;
                    cContext.tStatInfo.nFeverLuckyGauge += iFeverBoost;
                }
                AddFeverGauge(cContext, iFeverBoost);
            }
        }

        public void OnNewDayStarts()
        {
            CServerLog.PrintFeverSystemLog("Start InitFeverSystemAllUser()");
            InitFeverSystemAllUser();
            CServerLog.PrintFeverSystemLog("success to initialize Fever time");
            SetDayOfWeek(DateTime.Now.DayOfWeek.ToShort());
        }

        private void InitFeverSystemAllUser()
        {
            var iTimeStamp = NativeUtil.GetTimestamp();
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var cContext = (CMMUserContext) userTokenBase;
                if (cContext.tStatInfo.nUserID != -1)
                {
                    cContext.tStatInfo.iEndFeverTime = 0;
                    cContext.tStatInfo.iEndFeverTimestamp = 0;
                    cContext.tStatInfo.byFeverLevel = 0;
                    cContext.tStatInfo.byFeverStep = 0;
                    cContext.tStatInfo.iFeverTime = 0;
                    cContext.tStatInfo.nFerverBonusEPPercent = 0;
                    cContext.tStatInfo.nFerverBonusGPPercent = 0;
                    cContext.tStatInfo.nFerverBonusAPPercent = 0;
                    cContext.tStatInfo.nFeverGameGauge = 0;
                    cContext.tStatInfo.nFeverLuckyGauge = 0;
                    cContext.tStatInfo.iFeverMinute = iTimeStamp;
                    CGameNetworkHandler.SendFeverInfo(cContext);
                    CGameNetworkHandler.SendFeverTable(cContext);
                }
            }
        }

        public void AddFeverGauge(CMMUserContext cContext, int iNewGauge)
        {
            //CServerLog.GetLogger().info("NewAddedGauge {0}", iNewGauge);

            var bChanged = false;
            var bStepped = false;
            
            if (cContext.tStatInfo.byFeverLevel < 5)
            {
                cContext.tStatInfo.iFeverTime += iNewGauge;
                ProcessFeverTimestamp(cContext);
                var relativeLevel = cContext.tStatInfo.byFeverLevel < 3
                    ? cContext.tStatInfo.byFeverLevel
                    : (byte)(cContext.tStatInfo.byFeverLevel - 3);
                var tFeverInfo = GetFeverInfo(relativeLevel);
                if (cContext.tStatInfo.iFeverTime < tFeverInfo.iPointGauge)
                {
                    if (cContext.tStatInfo.byFeverLevel >= 3 && cContext.tStatInfo.iEndFeverTime <= 0)
                    { // super fever stage ended
                        cContext.tStatInfo.byFeverLevel -= 2;
                        bChanged = true;
                    }
                }
                else // stepped
                {
                    bChanged = true;
                    bStepped = true;
                    if (cContext.tStatInfo.byFeverLevel < 3)
                        cContext.tStatInfo.byFeverLevel += 3; // go to fever stage
                    else
                        cContext.tStatInfo.byFeverLevel ++;
                    cContext.tStatInfo.iEndFeverTime = tFeverInfo.iFeverMinute;
                    cContext.tStatInfo.iFeverTime -= tFeverInfo.iPointGauge;

                    if (cContext.tStatInfo.byFeverLevel == 5) cContext.tStatInfo.iEndFeverTime = 1440;
                    cContext.tStatInfo.iEndFeverTimestamp =
                        NativeUtil.GetTimestamp() + 60 * cContext.tStatInfo.iEndFeverTime;

                    int v72;
                    if (cContext.tStatInfo.iEndFeverTime % 60 >= 20)
                        v72 = 60 - cContext.tStatInfo.iEndFeverTime % 60;
                    else
                        v72 = -(cContext.tStatInfo.iEndFeverTime % 60);
                    cContext.tStatInfo.iEndFeverTimestamp += v72;

                    var byRelativeFeverLevel = cContext.tStatInfo.byFeverLevel;
                    if (byRelativeFeverLevel >= 3) byRelativeFeverLevel -= 3;
                    var iRewardMPCount = GetFeverInfo(byRelativeFeverLevel).iRewardMPCount;
                    CMileageSystem.GetInstance().AddMileagePoint(cContext, iRewardMPCount);
                        
                    CServerDataManager.InsertFeverRewardLog(cContext.tStatInfo.nUserID, 
                        -1, (int)E_REWARD_TYPE.E_REWARD_TYPE_MP, iRewardMPCount);
                    
                    if ( !CGameNetworkHandler.GiveFeverReward(cContext, relativeLevel, 3) )
                    {
                        CServerLog.PrintFeverSystemLog("ProcessFeverReward Fail usn : {0}, {1}", 
                            cContext.tStatInfo.nUserID, cContext.tStatInfo.byFeverLevel);
                    }
                }
            }

            if (bChanged)
            {
                CGameNetworkHandler.SendFeverInfo(cContext);
                CServerDataManager.UpdateDBFeverSystemInfo(cContext, bStepped);
                CServerDataManager.InsertFeverGaugeLog(cContext.tStatInfo.nUserID,
                    cContext.tStatInfo.byFeverLevel, cContext.tStatInfo.iFeverTime);
            }
        }

        public int CheckFeverTime(CMMUserContext cContext)
        {
            var iTimeStamp = NativeUtil.GetTimestamp();
            if (cContext.tStatInfo.iFeverMinute <= 0)
            {
                CServerLog.PrintFeverSystemLog(
                    " CheckFeverTime  invalid nFeverMinute -- usn : {0} , feverlevel: {1} fevertime: {2}  buftime : {3}  nFeverMinute : {4}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.byFeverLevel, cContext.tStatInfo.iFeverTime,
                    cContext.tStatInfo.iEndFeverTime, cContext.tStatInfo.iFeverMinute);
                cContext.tStatInfo.iFeverMinute = iTimeStamp;
            }

            var difTime = iTimeStamp - cContext.tStatInfo.iFeverMinute;
            if (difTime > 120 || difTime <= 0)
            {
                CServerLog.PrintFeverSystemLog(
                    " CheckFeverTime  invalid difTime -- usn : {0} , feverlevel: {1} fevertime: {2}  buftime : {3} difTime : {4}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.byFeverLevel, cContext.tStatInfo.iFeverTime,
                    cContext.tStatInfo.iEndFeverTime, difTime);
                difTime = difTime <= 120 ? 0 : 120;
            }
            cContext.tStatInfo.iFeverMinute = iTimeStamp;

            return difTime % 60 != 0 ? difTime / 60 + 1 : difTime / 60;
        }

        public void ProcessFeverTimestamp(CMMUserContext cContext)
        {
            var iTimeStamp = NativeUtil.GetTimestamp();
            if (cContext.tStatInfo.iEndFeverTimestamp <= iTimeStamp)
            {
                cContext.tStatInfo.iEndFeverTime = 0;
            }
            else
            {
                cContext.tStatInfo.iEndFeverTime = (cContext.tStatInfo.iEndFeverTimestamp - iTimeStamp) / 60;
                if ((cContext.tStatInfo.iEndFeverTimestamp - iTimeStamp) % 60 != 0) cContext.tStatInfo.iEndFeverTime ++;
            }
        }

        private int GetAddVVIPFeverBoostValue(CMMUserContext cContext, int iAddFever)
        {
            cContext.tStatInfo.iFeverBoostValue +=
                iAddFever * cContext.cInven.GetVVIPFunctionEffectValue(0, 10, true);;

            if (cContext.tStatInfo.iFeverBoostValue < 100)
            {
                return iAddFever;
            }
            else
            {
                var iResult = cContext.tStatInfo.iFeverBoostValue / 100;
                cContext.tStatInfo.iFeverBoostValue %= 100;
                return iAddFever + iResult;
            }
        }

        public bool LoadFeverRewardInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_SELECT_FEVER_REWARD_INFO, out var cParser);
            if (!bSuccess || cParser.RowCount <= 0) return false;

            while (cParser.Peek())
            {
                var iFeverLevel = cParser.GetInt(1);
                var iRewardStep = cParser.GetInt(2) - 1;
                var iRewardPercent = cParser.GetInt(3);
                var byRewardType = cParser.GetByte(4);
                var szRewardValue = cParser.GetString(5);

                m_aFeverRewards[iFeverLevel, iRewardStep] ??= new List<FeverRewardInfo>();
                
                m_aFeverRewards[iFeverLevel, iRewardStep].Add(new FeverRewardInfo()
                {
                    iRewardPercent = iRewardPercent,
                    eRewardType = (MM_PK.FEVERREWARDTYPE)byRewardType,
                    szRewardValue = szRewardValue,
                    lRewardValue = Convert.ToInt64(szRewardValue)
                });
                
            }
            
            return true;
        }
        
        public bool LoadFeverInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_SELECT_FEVER_INFO, out var cParser);
            if (!bSuccess || cParser.RowCount <= 0) return false;
            
            /*
              FEVER_LEVEL, POINT_GUAGE, POINT_NORMAL, 
              POINT_FEVER, FEVER_MINUTE, REWARD_GUAGE_1,
              REWARD_GUAGE_2, BONUS_GP_PERCENT, BONUS_EP_PERCENT , BONUS_AP_PERCENT, REWARD_MP_COUNT, DATE_PART
            */
            
            while (cParser.Peek())
            {
                var iFeverLevel = cParser.GetInt(1);
                var iDatePart = cParser.GetInt(12);

                if (iFeverLevel < 0 || iFeverLevel >= P_SZ.MAX_FEVER_LEVEL) return false;
                if (iDatePart < 0 || iDatePart >= MAX_DAY_OF_WEEK) return false;
                
                m_aFeverInfo[iFeverLevel, iDatePart].iFeverLevel = iFeverLevel;
                m_aFeverInfo[iFeverLevel, iDatePart].iPointGauge = cParser.GetInt(2);
                m_aFeverInfo[iFeverLevel, iDatePart].iPointNormal = cParser.GetInt(3);
                m_aFeverInfo[iFeverLevel, iDatePart].iPointFever = cParser.GetInt(4);
                m_aFeverInfo[iFeverLevel, iDatePart].iFeverMinute = cParser.GetInt(5);
                m_aFeverInfo[iFeverLevel, iDatePart].iRewardGauge1 = cParser.GetInt(6);
                m_aFeverInfo[iFeverLevel, iDatePart].iRewardGauge2 = cParser.GetInt(7);
                m_aFeverInfo[iFeverLevel, iDatePart].iBonusGPPercent = cParser.GetInt(8);
                m_aFeverInfo[iFeverLevel, iDatePart].iBonusEPPercent = cParser.GetInt(9);
                m_aFeverInfo[iFeverLevel, iDatePart].iBonusAPPercent = cParser.GetInt(10);
                m_aFeverInfo[iFeverLevel, iDatePart].iRewardMPCount = cParser.GetInt(11);
                
            }

            SetDayOfWeek(DateTime.Now.DayOfWeek.ToShort());

            return true;
        }
    }
}