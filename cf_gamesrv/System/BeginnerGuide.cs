using System;
using System.Collections.Generic;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.System
{
    public class CBeginnerGuideRewardItem
    {
        public short wGuideType;
        public short wGuideLevel;
        public E_REWARD_TYPE eRewardType;
        public string szRewardItemId;
        public int nItemIndex;
        public int nRewardCount;
    }
    
    public class CBeginnerGuide : CSingleton<CBeginnerGuide>
    {
        private const int DEFAULT_USER_BEGINNER_GUIDE_TYPE = 1;
        private const int DEFAULT_USER_BEGINNER_GUIDE_LEVEL = 0;
        
        private const int MAX_USER_BEGINNER_GUIDE_TYPE = 3;
        private const int MAX_BEGINNER_GUIDE_TYPE = 6;
        
        private List<CBeginnerGuideRewardItem> m_lstRewardItems;
        private int[] m_aMaxGuideLevel;

        public CBeginnerGuide()
        {
            m_lstRewardItems = new List<CBeginnerGuideRewardItem>();
            m_aMaxGuideLevel = new int[MAX_BEGINNER_GUIDE_TYPE + 1];
        }

        public bool LoadUserBeginnerGuideInfo(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_SELECT_USER_BEGINNER_GUIDE_ACHIEVE, out var cParser,
                cContext.tStatInfo.nUserID);
            if (!bSuccess) return false;

            cContext.tStatInfo.bBeginnerGuideFinished = false;
            cContext.tStatInfo.wBeginnerGuideType = DEFAULT_USER_BEGINNER_GUIDE_TYPE;
            cContext.tStatInfo.wBeginnerGuideLevel = DEFAULT_USER_BEGINNER_GUIDE_LEVEL;

            while (cParser.Peek())
            {
                cContext.tStatInfo.wBeginnerGuideType = cParser.GetShort(1);
                cContext.tStatInfo.wBeginnerGuideLevel = cParser.GetShort(2);

                var szFinishTime = cParser.GetString(3);
                CSharedMethod.ConvertToDateTime(szFinishTime, out var dtFinish);
                
                // for type 2 beginner guide, player must do it the second day
                var dtNow = DateTime.Now;
                if (cContext.tStatInfo.wBeginnerGuideType == 2 && cContext.tStatInfo.wBeginnerGuideLevel == 1)
                {
                    if (dtFinish.Year == dtNow.Year && 
                        dtFinish.Month == dtNow.Month && 
                        dtFinish.Day == dtNow.Day)
                    {
                        cContext.tStatInfo.bBeginnerGuideFinished = true;
                    }
                }

                if (cContext.tStatInfo.wBeginnerGuideType == 0 ||
                    cContext.tStatInfo.wBeginnerGuideType == MAX_USER_BEGINNER_GUIDE_TYPE)
                    cContext.tStatInfo.bBeginnerGuideFinished = true;
            }
            
            return true;
        }

        private bool ProcessUserStepLevel(CMMUserContext cContext)
        {
            if (cContext.tStatInfo.wBeginnerGuideType <= 0 || 
                cContext.tStatInfo.wBeginnerGuideType > MAX_BEGINNER_GUIDE_TYPE)
            {
                CServerLog.GetLogger().error(
                    "CBeginnerGuide::ProcessUserStepLevel cContext.tStatInfo.wBeginnerGuideType excess limit {0}!!!",
                    MAX_BEGINNER_GUIDE_TYPE);
                return false;
            }

            if (cContext.tStatInfo.wBeginnerGuideType >= MAX_USER_BEGINNER_GUIDE_TYPE)
            {
                return false;
            }
            
            cContext.tStatInfo.wBeginnerGuideLevel++;

            if (cContext.tStatInfo.wBeginnerGuideLevel > m_aMaxGuideLevel[cContext.tStatInfo.wBeginnerGuideType])
            {
                cContext.tStatInfo.wBeginnerGuideType++;
                cContext.tStatInfo.wBeginnerGuideLevel = 1; // skip level 0 for type 2
                cContext.tStatInfo.bBeginnerGuideFinished = true;
            }
            
            if (cContext.tStatInfo.wBeginnerGuideType == MAX_USER_BEGINNER_GUIDE_TYPE)
            {
                cContext.tStatInfo.wBeginnerGuideType = 0;
                cContext.tStatInfo.wBeginnerGuideLevel = 0;
                cContext.tStatInfo.bBeginnerGuideFinished = true;
            }
            
            return true;
        }

        public bool ProcessUserReward(CMMUserContext cContext, ref MM_PK.PROTO_BEGINNER_GUIDE_REWARD_RES tResult)
        {
            if (cContext.tStatInfo.wBeginnerGuideType == MAX_USER_BEGINNER_GUIDE_TYPE)
            {
                return false;
            }

            tResult.nRewardCount = 0;
            foreach (var cRewardItem in m_lstRewardItems)
            {
                if (cRewardItem.wGuideType != cContext.tStatInfo.wBeginnerGuideType ||
                    cRewardItem.wGuideLevel != cContext.tStatInfo.wBeginnerGuideLevel) continue;

                if (cRewardItem.eRewardType == E_REWARD_TYPE.E_REWARD_TYPE_MP)
                {
                    tResult.aReward[tResult.nRewardCount].eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_MP;
                    tResult.aReward[tResult.nRewardCount].nItemCnt = cRewardItem.nRewardCount;
                    CMileageSystem.GetInstance().AddMileagePoint(cContext, cRewardItem.nRewardCount);
                }
                else if (cRewardItem.eRewardType == E_REWARD_TYPE.E_REWARD_TYPE_ITEM)
                {
                    var bSuccess = CServerDataManager.ExecuteGameSP(
                        E_GDBGW_DEFS.STORE_GIVE_BEGINNER_GUIDE_REWARD, out var cParser,
                        cContext.tStatInfo.nUserID,
                        cRewardItem.szRewardItemId);
                    if (!bSuccess) return false;
                    if (cParser.IsResultError()) return false;

                    var szItemList = cParser.GetString(1);
                    
                    if (string.IsNullOrEmpty(szItemList)) return false;

                    var aItemList = szItemList.Split('/');
                    long lItemInvenSrl = 0;
                    
                    // InvenSRL1/ItemID1/InvenSRL2/ItemID2...
                    
                    if (aItemList.Length % 2 != 0)
                        CServerLog.GetLogger().warn(
                            "CBeginnerGuide::ProcessUserReward item_index = {0}, item list is unpaired!!!");
                    
                    for (var i = 0; i < aItemList.Length; i++)
                    {
                        if (string.IsNullOrEmpty(aItemList[i]))
                            CServerLog.GetLogger().warn(
                                "CBeginnerGuide::ProcessUserReward item_index = {0}, item list [i={1}] is empty!!!",
                                cRewardItem.nItemIndex, i);

                        if (i % 2 != 0)
                        {
                            var cReformItemInfo = CItemSystem.GetInstance().GetInfoByID(aItemList[i]);
                            if (cReformItemInfo == null)
                            {
                                CServerLog.GetLogger().error(
                                    "CBeginnerGuide::ProcessUserReward : Not Find ItemID : {0}",
                                    aItemList[i]);
                                tResult.nRewardCount = 0;
                                break;
                            }

                            tResult.aReward[tResult.nRewardCount].eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_ITEM;
                            tResult.aReward[tResult.nRewardCount].nItemIndex = cReformItemInfo.nIndex;
                            tResult.aReward[tResult.nRewardCount].szItemID = aItemList[i];
                            
                            tResult.aReward[tResult.nRewardCount].nDefaultDressInvenSrl = new long[P_SZ.MAX_DRESS_PART];
                            tResult.aReward[tResult.nRewardCount].nDefaultFuncInvenSrl = new long[P_SZ.MAX_PERIOD_CHAR_FUNC];
                            
                            var lDefaultInvenSrl = CBaseGameNetworkHandler.GetDefaultDressInvenSrl(
                                cContext,
                                cReformItemInfo.nIndex,
                                aItemList[i],
                                ref tResult.aReward[tResult.nRewardCount].nDefaultDressInvenSrl,
                                ref tResult.aReward[tResult.nRewardCount].nDefaultFuncInvenSrl);
                            
                            if (lDefaultInvenSrl == -1)
                            {
                                tResult.aReward[tResult.nRewardCount].nInvenSrl = lItemInvenSrl;
                            }
                            else
                            {
                                tResult.aReward[tResult.nRewardCount].nInvenSrl = lDefaultInvenSrl;
                            }

                            tResult.nRewardCount++;
                            lItemInvenSrl = 0;
                        }
                        else
                        {
                            lItemInvenSrl = Convert.ToInt64(aItemList[i]);
                        }
                    }
                }

                break;
            }

            for (var i = 0; i < tResult.nRewardCount; i++)
            {
                cContext.cInven.BuyItem(
                    tResult.aReward[i].szItemID,
                    tResult.aReward[i].nInvenSrl,
                    tResult.aReward[i].nDefaultDressInvenSrl,
                    tResult.aReward[i].nDefaultFuncInvenSrl,
                    tResult.aReward[i].nItemIndex,
                    0,
                    false);
            }

            if (!ProcessUserStepLevel(cContext)) return false;

            return UpdateUserBeginnerGuideStat(cContext);
        }

        public bool UpdateUserBeginnerGuideStat(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_UPDATE_USER_BEGINNER_GUIDE_DATA, out var cParser,
                cContext.tStatInfo.nUserID,
                cContext.tStatInfo.wBeginnerGuideType,
                cContext.tStatInfo.wBeginnerGuideLevel);
            if (!bSuccess) return false;

            return !cParser.IsResultError();
        }
        
        private bool AddRewardItem(short wGuideType, short wGuideLevel, string szRewardItem)
        {
            if (string.IsNullOrEmpty(szRewardItem)) return true;
            
            var cRewardItem = new CBeginnerGuideRewardItem();
            cRewardItem.wGuideType = wGuideType;
            cRewardItem.wGuideLevel = wGuideLevel;

            if (szRewardItem.StartsWith("MP"))
            {
                szRewardItem = szRewardItem.Remove(0, 2);
                cRewardItem.eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_MP;
                cRewardItem.nRewardCount = int.Parse(szRewardItem);
            }
            else
            {
                cRewardItem.eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_ITEM;
                cRewardItem.szRewardItemId = szRewardItem;
                
                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szRewardItem);
                if (cItemInfo == null) return false;
                cRewardItem.nItemIndex = cItemInfo.nIndex;
            }
            
            m_lstRewardItems.Add(cRewardItem);

            return true;
        }
        
        public bool LoadRewardInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_BEGINNER_GUIDE_REWARD_INFO, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var wGuideType = cParser.GetShort(1);
                var wGuideLevel = cParser.GetShort(2);
                var szRewardItem = cParser.GetString(3);

                if (wGuideType <= 0 || wGuideType > MAX_BEGINNER_GUIDE_TYPE)
                {
                    CServerLog.GetLogger().error(
                        "CBeginnerGuide::LoadRewardInfo wGuideType excess limit {0}!!!",
                        MAX_BEGINNER_GUIDE_TYPE);
                    return false;
                }

                if (!AddRewardItem(wGuideType, wGuideLevel, szRewardItem))
                {
                    CServerLog.GetLogger().error("CBeginnerGuide::AddRewardItem failed!!! server will now exit!!!");
                    return false;
                }
                m_aMaxGuideLevel[wGuideType] = Math.Max(m_aMaxGuideLevel[wGuideType], wGuideLevel);
            }
            
            return true;
        }
    }
}