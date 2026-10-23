using System;
using System.Collections.Generic;
using System.Threading;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Log;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using DBGWMGR;

namespace cf_gamesrv.System
{
    public class CUserFame
    {
        public long m_lUSN;
        public short m_wFameGrade;
        public int m_iFamePoint;

        public CUserFame(long lUSN, short wFameGrade, int iFamePoint)
        {
            m_lUSN = lUSN;
            m_wFameGrade = wFameGrade;
            m_iFamePoint = iFamePoint;
        }
    }
    
    public class FameSystem : CSingleton<FameSystem>
    {
        private const int MAX_USER_FAME_GRADE_COUNT_PER_QUERY = 800;
        private const int MAX_FAME_GRADE = 4;

        private int m_nNextResetTime;
        private long m_lLastUSN;
        private int m_nMaxLevel;
        private List<CUserFame> m_lstUserFameList;
        private int[] m_aFameMinPoint;
        private List<CUserFame> m_lstLoadUserFameList;
        private int[] m_aLoadFameMinPoint;
        
        private object m_CS;

        public FameSystem()
        {
            m_lstUserFameList = new List<CUserFame>();
            m_lstLoadUserFameList = new List<CUserFame>();
            m_aFameMinPoint = new int[MAX_FAME_GRADE];
            m_aLoadFameMinPoint = new int[MAX_FAME_GRADE];
            m_lLastUSN = 0;
            m_nMaxLevel = 0;
            m_nNextResetTime = 0;
            m_CS = new object();
        }
        
        public void SetMaxLevel(int nMaxLevel)
        {
            CServerLog.PrintContentsLog("FameSystem::SetMaxLevel Lev {0}", nMaxLevel);
            
            m_nMaxLevel = nMaxLevel;
        }

        public bool CanDressOn(CCharItem cCharItem, CDressItem cDressItem)
        {
            if (cCharItem == null) return false;
            if (cDressItem == null) return true;

            // Arch, grand-arch can only dress up their special items
            if (cCharItem.GetFuncVal() == 1)
                return cDressItem.GetFuncVal() == 1;
            if (cCharItem.GetFuncVal() == 2)
                return cDressItem.GetFuncVal() == 2;

            return true;
        }

        private void AddUserFameList(long lUSN, short wFameGrade, int iFamePoint)
        {
            var iIndex = m_lstLoadUserFameList.FindIndex(x => x.m_lUSN == lUSN);

            if (iIndex == -1)
            {
                var cUserFame = new CUserFame(lUSN, wFameGrade, iFamePoint);
                m_lstLoadUserFameList.Add(cUserFame);
                
            }
            else
            {
                CServerLog.LogFameSystem(
                    "[{0}]: err duplicate usn... DB Fame Grade list usn[{1}], wFameGrade:[{2}], iFamePoint:[{3}]",
                    "FameSystem::AddUserFameList",
                    lUSN, wFameGrade, iFamePoint);
                m_lstLoadUserFameList[iIndex].m_wFameGrade = wFameGrade;
                m_lstLoadUserFameList[iIndex].m_iFamePoint = iFamePoint;
            }
        }
        
        private void MakeMinPointPerFameGrade(short wFameGrade, int iFamePoint)
        {
            if (wFameGrade < 0)
            {
                CServerLog.LogFameSystem(
                    "[{0}]: err invalid FameGrade:[{1}] 1",
                    "FameSystem::MakeMinPointPerFameGrade",
                    wFameGrade);
                return;
            }
            
            if (wFameGrade > MAX_FAME_GRADE - 1)
            {
                CServerLog.LogFameSystem(
                    "[{0}]: err invalid FameGrade:[{1}] 2",
                    "FameSystem::MakeMinPointPerFameGrade",
                    wFameGrade);
                return;
            }

            if (m_aLoadFameMinPoint[wFameGrade] != 0)
            {
                m_aLoadFameMinPoint[wFameGrade] = Math.Min(m_aLoadFameMinPoint[wFameGrade], iFamePoint);
            }
            else
            {
                m_aLoadFameMinPoint[wFameGrade] = iFamePoint;
            }
        }

        public int GetNextFameGradePoint(short wFameGrade)
        {
            if (wFameGrade < 0)
            {
                CServerLog.LogFameSystem(
                    "[{0}]: err invalid FameGrade:[{1}] 1",
                    "FameSystem::GetNextFameGradePoint",
                    wFameGrade);
                return 0;
            }
            
            if (wFameGrade > MAX_FAME_GRADE - 1)
            {
                CServerLog.LogFameSystem(
                    "[{0}]: err invalid FameGrade:[{1}] 2",
                    "FameSystem::GetNextFameGradePoint",
                    wFameGrade);
                return 0;
            }

            if (wFameGrade == MAX_FAME_GRADE - 1) return 0;

            return m_aFameMinPoint[wFameGrade];
        }
        
        public int GetPercentageNextFameGrade(short wFameGrade)
        {
            if (wFameGrade < 0)
            {
                CServerLog.LogFameSystem(
                    "[{0}]: err invalid FameGrade:[{1}] 1",
                    "FameSystem::GetPercentageNextFameGrade",
                    wFameGrade);
                return 0;
            }
            
            if (wFameGrade > MAX_FAME_GRADE - 1)
            {
                CServerLog.LogFameSystem(
                    "[{0}]: err invalid FameGrade:[{1}] 2",
                    "FameSystem::GetPercentageNextFameGrade",
                    wFameGrade);
                return 0;
            }

            if (wFameGrade == MAX_FAME_GRADE - 1) return 0;

            // TODO
            return -1;
        }

        public short GetFameGrade(long lUSN, int nRankingLev)
        {
            if (nRankingLev != m_nMaxLevel) return 0;
            
            Monitor.Enter(m_CS);

            short wFameGrade = 0;
            var cUserFame = m_lstUserFameList.Find(x => x.m_lUSN == lUSN);
            if (cUserFame != null)
                wFameGrade = cUserFame.m_wFameGrade;
            
            Monitor.Exit(m_CS);

            return wFameGrade;
        }
        
        public int GetFamePoint(long lUSN, int nRankingLev)
        {
            if (nRankingLev != m_nMaxLevel) return 0;
            
            Monitor.Enter(m_CS);

            var iFamePoint = 0;
            var cUserFame = m_lstUserFameList.Find(x => x.m_lUSN == lUSN);
            if (cUserFame != null)
                iFamePoint = cUserFame.m_iFamePoint;
            
            Monitor.Exit(m_CS);

            return iFamePoint;
        }

        private void ResetFameGradeList()
        {
            // Copy all temp loaded data to list
            Monitor.Enter(m_CS);

            m_lstUserFameList.Clear();
            for (var i = 0; i < m_lstLoadUserFameList.Count; i++)
            {
                m_lstUserFameList.Add(m_lstLoadUserFameList[i]);
            }
            m_lstLoadUserFameList.Clear();

            for (var i = 0; i < MAX_FAME_GRADE; i++)
            {
                m_aFameMinPoint[i] = m_aLoadFameMinPoint[i];
                m_aLoadFameMinPoint[i] = 0;
            }
            
            Monitor.Exit(m_CS);
        }

        private int GetFameListCount()
        {
            Monitor.Enter(m_CS);

            var nCount = m_lstUserFameList.Count;

            Monitor.Exit(m_CS);
            return nCount;
        }

        public void SetNextResetTime(int nNextResetTime)
        {
            m_nNextResetTime = nNextResetTime;
        }

        private bool LoadUserFameGradeList()
        {
            var bSuccess = CServerDataManager.AExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_LOAD_USER_FAME_GRADE, 
                LoadUserFameGradeListCallback, E_GDBGW_DEFS.QUERY_LOAD_USER_FAME_GRADE,
                MAX_USER_FAME_GRADE_COUNT_PER_QUERY, m_lLastUSN);

            if (!bSuccess)
            {
                CServerLog.LogFameSystem("ExecuteQuery fail in FameSystem::LoadUserFameGradeList()");
                return false;
            }

            CServerLog.LogFameSystem("[FameSystem::LoadUserFameGradeList] Load Query LastUSN ({0})", 0);
            return true;
        }

        private void LoadUserFameGradeListCallback(object objPassThruParam, CGDBGWParser cParser, int nErrCode)
        {
            if (cParser == null) return;
            var eQueryId = (E_GDBGW_DEFS) objPassThruParam;
            if (eQueryId != E_GDBGW_DEFS.QUERY_LOAD_USER_FAME_GRADE) return;

            if (nErrCode != 0)
            {
                CServerLog.LogFameSystem("[ExecuteQuery Failed]1 [{0]]", nErrCode);
                return;
            }

            if (cParser.IsResultError())
            {
                CServerLog.LogFameSystem("[ExecuteQuery Failed]2 [{0]]", cParser.Result);
                return;
            }

            long lUSN = 0;
            var nCount = 0;
            while (cParser.Peek())
            {
                nCount++;
                lUSN = cParser.GetLong(1);
                var wFameGrade = cParser.GetShort(2);
                var nFamePoint = cParser.GetInt(3);

                AddUserFameList(lUSN, wFameGrade, nFamePoint);
                MakeMinPointPerFameGrade(wFameGrade, nFamePoint);
            }

            if (nCount < MAX_USER_FAME_GRADE_COUNT_PER_QUERY)
            {
                ResetFameGradeList();
                m_lLastUSN = 0;
                
                CServerLog.LogFameSystem(
                    "[FameSystem::LoadUserFameGradeList] Load end LastUSN ({0})",
                    lUSN);
                CServerLog.LogFameSystem(
                    "[FameSystem::LoadUserFameGradeList] Load end FameListCount ({0})", 
                    GetFameListCount());
                return;
            }
            
            m_lLastUSN = lUSN;
            LoadUserFameGradeList();
        }

        public void Reload()
        {
            if (m_nNextResetTime != 0 && NativeUtil.GetTimestamp() >= m_nNextResetTime)
            {
                LoadUserFameGradeList();
            }
        }

        public bool Init()
        {
            return LoadUserFameGradeList();
        }
    }
}