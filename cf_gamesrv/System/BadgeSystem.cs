using System;
using System.Collections.Generic;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.System
{
    public class CBadgeMission
    {
        private int m_nWeaponTypeCount;
        private int[] m_aWeaponType;
        private int m_nMissionType;
        private int m_nValue;

        public CBadgeMission()
        {
            m_aWeaponType = new int[P_SZ.MAX_BADGE_WEAPON_COUNT];
            m_nWeaponTypeCount = 0;
        }
        
        public bool AddBadgeDataMission(int iMissionType,
            int iWeaponType1, int iWeaponType2, int iWeaponType3, int iCnt)
        {
            m_nMissionType = iMissionType;
            m_nValue = iCnt;
            
            if (iWeaponType1 >= 0)
                m_aWeaponType[m_nWeaponTypeCount++] = iWeaponType1;
            if (iWeaponType2 >= 0)
                m_aWeaponType[m_nWeaponTypeCount++] = iWeaponType2;
            if (iWeaponType3 >= 0)
                m_aWeaponType[m_nWeaponTypeCount++] = iWeaponType3;
            
            return true;
        }
    }
    
    public class CBadgeInfo
    {
        private int m_nBadgeKind;
        private int m_nMissionCount;
        private CBadgeMission[] m_aMissions;
        private MM_PK.ST_BADGE_REWARD_RESULT m_tBadgeReward;

        public CBadgeInfo()
        {
            m_aMissions = new CBadgeMission[P_SZ.MAX_BADGE_CONDITION_COUNT];
            
            for (var i = 0; i < P_SZ.MAX_BADGE_CONDITION_COUNT; i ++)
                m_aMissions[i] = new CBadgeMission();
            
            m_tBadgeReward = new MM_PK.ST_BADGE_REWARD_RESULT();
            m_tBadgeReward.stRewardInfo = new MM_PK.ST_REWARD_ITEM_INFO[P_SZ.MAX_BADGE_REWARD_COUNT];
        }

        public bool AddBadgeDataMission(int nBadgeKind, int iMissionType,
            int iWeaponType1, int iWeaponType2, int iWeaponType3, int iCnt)
        {
            m_nBadgeKind = nBadgeKind;

            if (iMissionType >= 0 && iMissionType < P_SZ.MAX_BADGE_CONDITION_COUNT &&
                iWeaponType1 < P_SZ.MAX_WEAPON_CATEGORY2 &&
                iWeaponType2 < P_SZ.MAX_WEAPON_CATEGORY2 &&
                iWeaponType3 < P_SZ.MAX_WEAPON_CATEGORY2)
            {
                if (m_aMissions[iMissionType]
                    .AddBadgeDataMission(iMissionType, iWeaponType1, iWeaponType2, iWeaponType3, iCnt))
                {
                    m_nMissionCount++;
                    return true;
                }
            }

            CServerLog.GetLogger().error(
                "Error Badge Data Mission:{0}, WT1:{1}, WT2:{2}, W3:{3}, Value:{4}",
                iMissionType, iWeaponType1, iWeaponType2, iWeaponType3, iCnt);
            return false;
        }

        public bool AddBadgeDataReward(E_REWARD_TYPE eRewardType, long lRewardValue)
        {
            if (eRewardType == E_REWARD_TYPE.E_REWARD_TYPE_ITEM)
            {
                // temporarily disabled
                
                /*var profile = CStorageManager.GetCFItemProfileByShopID(lRewardValue.ToString());
                if (profile != null)
                {
                    m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].eRewardType = eRewardType;
                    m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].szItemID = profile.Value.ITEM_ID;
                    m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].nItemIndex = profile.Value.ITEM_INDEX;
                    
                    m_tBadgeReward.nRewardItemCount++;
                }
                else
                {
                    return false;
                }*/
                
                m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].eRewardType = eRewardType;
                m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].szItemID = lRewardValue.ToString();
                m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].nItemIndex = -1;
                    
                m_tBadgeReward.nRewardItemCount++;
            }
            else
            {
                m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].eRewardType = eRewardType;
                m_tBadgeReward.stRewardInfo[m_tBadgeReward.nRewardItemCount].nItemCnt = (int)lRewardValue;
                
                m_tBadgeReward.nRewardItemCount++;
            }

            return true;
        }
        
        public bool CheckBadgeLevelUp(CMMUserContext cContext)
        {
            return false;
        }

        public void ProcessBadgeLevelUp()
        {
            
        }
    }
    
    public class CBadgeSystem : CSingleton<CBadgeSystem>
    {
        private readonly CBadgeInfo[,] m_aBadgeInfo;

        public CBadgeSystem()
        {
            m_aBadgeInfo = new CBadgeInfo[P_SZ.BADGE_KIND_MAX, P_SZ.MAX_BADGE_LEVEL];
            
            for (var i = 0; i < P_SZ.BADGE_KIND_MAX; i ++)
                for (var j = 0; j < P_SZ.MAX_BADGE_LEVEL; j ++)
                    m_aBadgeInfo[i, j] = new CBadgeInfo();
        }

        private bool CheckAbusing()
        {
            return true;
        }

        private bool CheckEliteBadgeLevelUp(CMMUserContext cContext)
        {
            return cContext.tStatInfo.tBadgeInfo.nBadgeLevel[3] < cContext.tStatInfo.tBadgeInfo.nBadgeLevel[0] &&
                   cContext.tStatInfo.tBadgeInfo.nBadgeLevel[3] < cContext.tStatInfo.tBadgeInfo.nBadgeLevel[1] &&
                   cContext.tStatInfo.tBadgeInfo.nBadgeLevel[3] < cContext.tStatInfo.tBadgeInfo.nBadgeLevel[2];
        }

        public void ProcessBadgeResult(CMMUserContext cContext, out MM_PK.PROTO_USER_BADGE_RESULT ptUserBadgeResult)
        {
            ptUserBadgeResult = new MM_PK.PROTO_USER_BADGE_RESULT();
            ptUserBadgeResult.eAchieveResult = new E_MISSION_RESULT[P_SZ.BADGE_KIND_MAX];
            ptUserBadgeResult.stRewards = new MM_PK.ST_BADGE_REWARD_RESULT[P_SZ.BADGE_KIND_MAX];
            ptUserBadgeResult.stUserBadgeInfo.nBadgeLevel = new int[P_SZ.BADGE_KIND_MAX];
            ptUserBadgeResult.stUserBadgeInfo.nAchieveValue = new int[P_SZ.BADGE_KIND_MAX, P_SZ.MAX_BADGE_CONDITION_COUNT];
            
            if (!CheckAbusing()) return;

            // get functional item... todo

            for (var i = 0; i < P_SZ.BADGE_KIND_MAX; i++)
            {
                var cBadgeInfo = GetBadgeKind(i, cContext.tStatInfo.tBadgeInfo.nBadgeLevel[i]);
                if (cBadgeInfo == null) continue;

                var bLevelUp = false;
                if (i == 3)
                {
                    bLevelUp = CheckEliteBadgeLevelUp(cContext);
                }
                else
                {
                    bLevelUp = cBadgeInfo.CheckBadgeLevelUp(cContext);
                }

                if (bLevelUp)
                {
                    cBadgeInfo.ProcessBadgeLevelUp();
                    ptUserBadgeResult.eAchieveResult[i] = E_MISSION_RESULT.E_MISSION_RESULT_SUCCESS;
                    
                    CServerLog.PrintMissionLog(
                        "CBadgeSystem::ProcessBadgeResult() LevelUp usn:{0}, Kind:{1}, Level:{2}",
                        cContext.tStatInfo.nUserID,
                        i,
                        cContext.tStatInfo.tBadgeInfo.nBadgeLevel[i]);
                }
            }

            ptUserBadgeResult.stUserBadgeInfo = cContext.tStatInfo.tBadgeInfo;
        }
        
        private CBadgeInfo GetBadgeKind(int nBadgeKind, int nLevel)
        {
            if (nBadgeKind >= 0 && nBadgeKind < P_SZ.BADGE_KIND_MAX && nLevel >= 0 && nLevel < P_SZ.MAX_BADGE_LEVEL)
                return m_aBadgeInfo[nBadgeKind, nLevel];
            
            CServerLog.GetLogger().error(
                "CBadgeSystem::GetBadgeKind() CBadgeKind[{0}][{1}]==NULL",
                nBadgeKind, nLevel);
            return null;
        }

        private bool AddBadgeInfo(int nBadgeKind, int nLevel, int iMissionType,
            int iWeaponType1, int iWeaponType2, int iWeaponType3, int iCnt)
        {
            var cBadgeInfo = GetBadgeKind(nBadgeKind, nLevel);
            if (cBadgeInfo == null) return false;

            return cBadgeInfo.AddBadgeDataMission(nBadgeKind,
                iMissionType, iWeaponType1, iWeaponType2, iWeaponType3, iCnt);
        }

        private bool AddBadgeRewardInfo(int nBadgeKind, int nLevel, E_REWARD_TYPE eRewardType, long lRewardValue)
        {
            var cBadgeInfo = GetBadgeKind(nBadgeKind, nLevel);
            if (cBadgeInfo == null) return false;
            
            return cBadgeInfo.AddBadgeDataReward(eRewardType, lRewardValue);
        }
        
        public bool Init()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_MEDAL_INFO, out var cParser);
            if (!bSuccess) return false;
            while (cParser.Peek())
            {
                var iMedalKind = cParser.GetInt(1);
                var iLev = cParser.GetInt(2) - 1;
                var iMissionType = cParser.GetInt(3);
                var iWeaponType1 = cParser.GetInt(4);
                var iWeaponType2 = cParser.GetInt(5);
                var iWeaponType3 = cParser.GetInt(6);
                var iCnt = cParser.GetInt(7);

                if (!AddBadgeInfo(iMedalKind, iLev, iMissionType, iWeaponType1, iWeaponType2, iWeaponType3, iCnt))
                {
                    return false;
                }
                    
                CServerLog.PrintMissionLog(
                    "[Badge Info] {0}-{1}, Mission {2}, WT1 {3}, WT2 {4}, WT3 {5}, Value {6}",
                    iMedalKind, iLev, iMissionType, iWeaponType1, iWeaponType2, iWeaponType3, iCnt);
            }

            bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_MEDAL_COMPENSATION, out cParser);
            if (!bSuccess) return false;
            while (cParser.Peek())
            {
                var iMedalKind = cParser.GetInt(1);
                var iLev = cParser.GetInt(2) - 1;
                var szType = cParser.GetString(3);
                var szValue = cParser.GetString(4);

                if (!AddBadgeRewardInfo(iMedalKind, iLev, 
                    CSharedMethod.GetRewardTypeByString(szType),
                    Convert.ToInt64(szValue)))
                {
                    return false;
                }
                    
                CServerLog.PrintMissionLog(
                    "[Badge Reward Info] {0}-{1}, Reward:{2}, {3}",
                    iMedalKind, iLev, szType, szValue);
            }
            
            return true;
        }
    }
}