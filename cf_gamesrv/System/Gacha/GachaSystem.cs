using System;
using System.Collections.Generic;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Gacha;
using Network.Server;

using static Network.Protocol.P_SZ;
using static DBGWMGR.E_GDBGW_DEFS;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.System.Gacha
{
    public class CGachaSystem : CSingleton<CGachaSystem>
    {
        private readonly CGachaCoupon m_pcGachaCoupon;
        private readonly List<CGachaMachine>[] m_aGachaMachines;
        private readonly List<GACHA_ITEM> m_aGachaExtraRewards;
        private MM_PK.PROTO_GACHA_WINNERLIST_RES m_tWinnerList;
        private CPacket m_cGachaSystemInfoPacket;
        
        public ST_AI_GACHA_GROUP_LIST m_stAIGachaGroupRateList;
        
        // System info
        private int m_iMaxLucky;
        private int m_iMaxCouponCount;
        private int m_iCouponExtendPrice;
        private int m_iCouponExtendCount;
        private int m_iDiscountPercent;
        private int m_iFreeBuyCooldownDays;
        private int m_iDiscountCooldownDays;
        private int m_iDefaultUserCouponCount;

        public CGachaSystem()
        {
            m_aGachaMachines = new List<CGachaMachine>[MAX_GACHA_TYPE_NUM];

            for (var i = 0; i < MAX_GACHA_TYPE_NUM; i++)
            {
                m_aGachaMachines[i] = new List<CGachaMachine>();
            }

            m_pcGachaCoupon = new CGachaCoupon();
            m_aGachaExtraRewards = new List<GACHA_ITEM>();
            
            //m_tWinnerList = new MM_PK.PROTO_GACHA_WINNERLIST_RES();
            m_tWinnerList.stWinnerInfo = new MM_PK.ST_WINNER_INFO[MAX_GACHA_WINNER_LIST];

            //m_tAIGachaGroupList = new ST_AI_GACHA_GROUP_LIST();
            m_stAIGachaGroupRateList.m_stAIGachaRate = new ST_AI_GACHA_GROUP[MAX_AI_GACHA_LIST_NUM];
            for (var i = 0; i < MAX_AI_GACHA_LIST_NUM; i++)
            {
                m_stAIGachaGroupRateList.m_stAIGachaRate[i].m_nGroupRate = new double[MAX_AIGACHA_ITEM_DROP_NUM];
            }
        }

        public int GetFreeBuyCooldownDays()
        {
            return m_iFreeBuyCooldownDays;
        }
        
        public int GetFreeBuyCooldownDaysTS()
        {
            return m_iFreeBuyCooldownDays * 60 * 60 * 24;
        }

        public int GetDiscountCooldownDays()
        {
            return m_iDiscountCooldownDays;
        }
        
        public int GetDiscountCooldownDaysTS()
        {
            return m_iDiscountCooldownDays * 60 * 60 * 24;
        }

        public void GetDiscountPrice(ref int nPrice)
        {
            nPrice = (int)((double) nPrice * m_iDiscountPercent / 100);
        }
        
        public void AddRarePrizeWinner(string szItemId, string szNickname, int iLevel, bool bInit)
        {
            if (bInit)
            {
                if (m_tWinnerList.nCount < MAX_GACHA_WINNER_LIST)
                {
                    m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].szRareItemID = szItemId;
                    NativeUtil.strncpy(
                        ref m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].szWinnerNickname,
                        szNickname, SF_MAX_CHARACTER_NAME_LENGTH);
                    //m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].szWinnerNickname = szNickname;
                    m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].iLevel = iLevel;
                    m_tWinnerList.nCount++;
                }
            }
            else
            {
                // Move all winners back first
                var nCount = m_tWinnerList.nCount < MAX_GACHA_WINNER_LIST 
                    ? m_tWinnerList.nCount
                    : MAX_GACHA_WINNER_LIST - 1;
                
                for (var i = 0; i < nCount; i++)
                {
                    m_tWinnerList.stWinnerInfo[i + 1] = m_tWinnerList.stWinnerInfo[i];
                }

                m_tWinnerList.stWinnerInfo[0].szRareItemID = szItemId;
                NativeUtil.strncpy(
                    ref m_tWinnerList.stWinnerInfo[0].szWinnerNickname,
                    szNickname, SF_MAX_CHARACTER_NAME_LENGTH);
                //m_tWinnerList.stWinnerInfo[0].szWinnerNickname = szNickname;
                m_tWinnerList.stWinnerInfo[0].iLevel = iLevel;
                
                if (m_tWinnerList.nCount < MAX_GACHA_WINNER_LIST)
                    m_tWinnerList.nCount++;
            }
        }

        public static eGACHA_WINTYPE GetGachaWinType(CItemInfo cItemInfo)
        {
            if (cItemInfo == null) return eGACHA_WINTYPE.GACHA_WIN_BLANK;

            switch (cItemInfo.eType)
            {
                case ITEM_TYPE.IT_CHAR:
                    return eGACHA_WINTYPE.GACHA_WIN_CHARACTER;
                case ITEM_TYPE.IT_FUNC:
                    if (cItemInfo.GetPropertyVal() == IP_GACHA_COUPON)
                        return eGACHA_WINTYPE.GACHA_WIN_COUPON;
                    if (cItemInfo.GetPropertyVal() == IP_WEAPON_PARTS)
                        return eGACHA_WINTYPE.GACHA_WIN_PART;
                    return eGACHA_WINTYPE.GACHA_WIN_ITEM;
                case ITEM_TYPE.IT_SACK:
                    return eGACHA_WINTYPE.GACHA_WIN_SACK;
                default:
                    return eGACHA_WINTYPE.GACHA_WIN_ITEM;
            }
        }

        public MM_PK.PROTO_GACHA_COUPON_EXTEND_RESULT.RESULT ExtendCouponCount(CMMUserContext cContext)
        {
            if (cContext.tStatInfo.nMileagePoint < m_iCouponExtendPrice)
            {
                return MM_PK.PROTO_GACHA_COUPON_EXTEND_RESULT.RESULT.MP_NOT_ENOUGH;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_EXTEND_USER_COUPON_COUNT, out var cParser,
                cContext.tStatInfo.nUserID,
                m_iCouponExtendCount,
                m_iCouponExtendPrice);

            if (!bSuccess || cParser.IsResultError())
            {
                return MM_PK.PROTO_GACHA_COUPON_EXTEND_RESULT.RESULT.DB_FAIL;
            }

            cContext.tStatInfo.iGachaMaxCouponCnt += (short) m_iCouponExtendCount;
            cContext.tStatInfo.nMileagePoint -= m_iCouponExtendPrice;
            
            return MM_PK.PROTO_GACHA_COUPON_EXTEND_RESULT.RESULT.SUCCESS;
        }
        
        public void AddExtraReward(int nWinRate, string szItemId)
        {
            var nLastProb = 1;
            if (m_aGachaExtraRewards.Count > 0)
            {
                nLastProb = m_aGachaExtraRewards[m_aGachaExtraRewards.Count - 1].nTotalProb;
                nWinRate += m_aGachaExtraRewards[m_aGachaExtraRewards.Count - 1].nTotalProb;
            }
            
            m_aGachaExtraRewards.Add(new GACHA_ITEM
            {
                nPrevProb = nLastProb,
                nTotalProb = nWinRate,
                nProb = nWinRate - nLastProb,
                nCount = 1,
                szItemId = szItemId
            });
        }

        public void GetExtraReward(ref string szItemId)
        {
            var randomValue = CRandomUtil.GetRandomNumber() % 10001 + 1;
            if (randomValue >= 10000) randomValue = 10000;
            if (randomValue < 1) randomValue = 1;
            
            for (var i = 0; i < m_aGachaExtraRewards.Count; i++)
            {
                var nMin = m_aGachaExtraRewards[i].nPrevProb;
                var nMax = m_aGachaExtraRewards[i].nTotalProb;

                if (randomValue >= nMin && randomValue <= nMax)
                {
                    szItemId = m_aGachaExtraRewards[i].szItemId;
                    return;
                }
            }
            
            CServerLog.PrintGachaLog("CGachaSystem::GetExtraReward {0}", randomValue);
        }
        
        public ref MM_PK.PROTO_GACHA_WINNERLIST_RES GetWinnerList()
        {
            return ref m_tWinnerList;
        }
        
        public List<CGachaMachine> GetGachaMachines(int nGachaType)
        {
            return m_aGachaMachines[nGachaType];
        }

        public int GetGachaMachineCount()
        {
            var nTotal = 0;
            for (var i = 0; i < MAX_GACHA_TYPE_NUM; i++)
            {
                nTotal += m_aGachaMachines[i].Count;
            }

            return nTotal;
        }
        
        public CGachaCoupon GetDisplayCouponList()
        {
            return m_pcGachaCoupon;
        }

        private bool LoadCouponListSetting()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_LOAD_COUPON_ITEM_LIST, out var cParser);
            if (!bSuccess) return false;

            var nIndex = 1;
            while (cParser.Peek())
            {
                if (nIndex < 0 || nIndex > MAX_COUPON_LIST_NUM)
                {
                    CServerLog.GetLogger().error("[Error : LoadCouponListSetting()][nIndex : {0}]", nIndex);
                    return false;
                }

                var iCount = cParser.GetInt(1);
                var szItemID = cParser.GetString(2);
                var iGachaItemIndex = cParser.GetInt(3);
                
                m_pcGachaCoupon.AddGachaCoupon(nIndex, iCount, szItemID, iGachaItemIndex);

                nIndex++;
            }
            
            return true;
        }

        public void AddGachaMachine(int nGachaType, int nGachaIndex)
        {
            if (nGachaType < 0 || nGachaType >= MAX_GACHA_TYPE_NUM) return;
            if (nGachaIndex < 0 || nGachaIndex >= MAX_GACHA_INDEX_NUM) return;

            if (m_aGachaMachines[nGachaType].FindIndex(x => x.GetGachaIndex() == nGachaIndex) == -1)
            {
                m_aGachaMachines[nGachaType].Add(new CGachaMachine(nGachaIndex));
            }
        }

        public CGachaMachine GetGachaMachine(int nGachaType, int nGachaIndex)
        {
            if (nGachaType < 0 || nGachaType >= MAX_GACHA_TYPE_NUM) return null;
            if (nGachaIndex < 0 || nGachaIndex >= MAX_GACHA_INDEX_NUM) return null;
            
            return m_aGachaMachines[nGachaType].Find(x => x.GetGachaIndex() == nGachaIndex);
        }

        private bool LoadGachaGroupSetting()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_LOAD_GACHA_GROUP, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var nGachaType = cParser.GetInt(1);
                var nGachaIndex = cParser.GetInt(2);
                var nGroupIndex = cParser.GetInt(3);
                
                if (nGachaType < 0 || nGachaType >= MAX_GACHA_TYPE_NUM)
                {
                    CServerLog.GetLogger().error("[Error : LoadGachaGroupSetting()][nGachaType : {0}]", nGachaType);
                    return false;
                }
                
                if (nGachaIndex < 0 || nGachaIndex >= MAX_GACHA_INDEX_NUM)
                {
                    CServerLog.GetLogger().error("[Error : LoadGachaGroupSetting()][nGachaIndex : {0}]", nGachaIndex);
                    return false;
                }

                if (nGroupIndex < 0 || nGroupIndex >= MAX_GACHA_GROUP_NUM)
                {
                    CServerLog.GetLogger().error("[Error : LoadGachaGroupSetting()][nGroupIndex : {0}]", nGroupIndex);
                    return false;
                }

                var iWinRate = (int) (cParser.GetDouble(4) * 100);
                AddGachaMachine(nGachaType, nGachaIndex);
                var pcGachaMachine = GetGachaMachine(nGachaType, nGachaIndex);

                CGachaGroup pcGachaGroup = null;
                if (pcGachaMachine != null)
                    pcGachaGroup = pcGachaMachine.GetGachaGroup(nGroupIndex);
                if (pcGachaGroup != null)
                    pcGachaGroup.SetGroupInfo(nGroupIndex, iWinRate);

                if (pcGachaMachine == null || pcGachaGroup == null)
                {
                    CServerLog.GetLogger().error(
                        "[Error : LoadGachaGroupSetting()] if ( pcGachaMachine({0},{1})==NULL || pcGachaGroup({2})== NULL)",
                        nGachaType, nGachaIndex, nGroupIndex);
                    return false;
                }

                var dWinRate = cParser.GetDouble(4);
                if (nGachaType == (int)GACHA.AI_GACHA_ITEM) // AI?
                {
                    pcGachaGroup.SetGroupInfo(nGroupIndex, 10000);
                    AddAIGachaGroup(nGachaIndex, nGroupIndex, dWinRate, MAX_AIGACHA_ITEM_DROP_NUM);
                }

            }

            return true;
        }

        private void AddAIGachaGroup(int nGachaID, int nGroupID, double dWinRate, int nMaxDropItemCount)
        {
            var bExists = false;
            for (var i = 0; i < m_stAIGachaGroupRateList.m_dwCount; i++)
            {
                if (m_stAIGachaGroupRateList.m_stAIGachaRate[i].m_nGachaID == nGachaID)
                {
                    m_stAIGachaGroupRateList.m_stAIGachaRate[i].SetData(nGachaID, nGroupID, dWinRate, nMaxDropItemCount);
                    bExists = true;
                    break;
                }
            }

            if (!bExists)
            {
                m_stAIGachaGroupRateList.m_dwCount++;
                m_stAIGachaGroupRateList.m_stAIGachaRate[m_stAIGachaGroupRateList.m_dwCount].SetData(nGachaID, nGroupID, dWinRate, nMaxDropItemCount);
            }
        }
        
        private bool LoadGachaItemList()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_LOAD_GACHA_ITEM_LIST, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var nGachaType = cParser.GetInt(1);
                var nGachaIndex = cParser.GetInt(2);
                var nGroupIndex = cParser.GetInt(3);
                
                if (nGachaType < 0 || nGachaType >= MAX_GACHA_TYPE_NUM)
                {
                    CServerLog.GetLogger().error("[Error : LoadGachaItemList()][nGachaType : {0}]", nGachaType);
                    return false;
                }
                
                if (nGachaIndex < 0 || nGachaIndex >= MAX_GACHA_INDEX_NUM)
                {
                    CServerLog.GetLogger().error("[Error : LoadGachaItemList()][nGachaIndex : {0}]", nGachaIndex);
                    return false;
                }

                if (nGroupIndex < 0 || nGroupIndex >= MAX_GACHA_GROUP_NUM)
                {
                    CServerLog.GetLogger().error("[Error : LoadGachaItemList()][nGroupIndex : {0}]", nGroupIndex);
                    return false;
                }

                var szItemId = cParser.GetString(4);
                var iWinRate = (int) (cParser.GetDouble(5) * 100);
                var iCount = cParser.GetInt(6);
                var szDisplay = cParser.GetString(7);
                var iRareType = cParser.GetInt(8);

                var lItemId = Convert.ToInt64(szItemId);

                if (iRareType > 0 && (lItemId == -1 || lItemId == -2))
                {
                    CServerLog.GetLogger().error(
                        "[Error : LoadGachaItemList()] Reset raretype {0},{1},{2}",
                        nGachaType, nGachaIndex, lItemId);
                    iRareType = 0;
                }
                
                var pcGachaMachine = GetGachaMachine(nGachaType, nGachaIndex);
                if (pcGachaMachine == null)
                {
                    CServerLog.GetLogger().error(
                        "[Error : LoadGachaItemList()] if ( pcGachaMachine({0},{1})==NULL",
                        nGachaType, nGachaIndex);
                    return false;
                }

                pcGachaMachine.AddRare(nGachaIndex, nGachaType, nGroupIndex, szDisplay, iCount,
                    iWinRate, szItemId, iRareType);

            }

            return true;
        }

        private bool LoadGachaRarePrizeWinnerList()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_LOAD_GACHA_RARE_USER, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var nGachaType = cParser.GetInt(1);
                var nGachaIndex = cParser.GetInt(2);
                var szItemId = cParser.GetString(3);
                var szNick = CBase64.Decode(cParser.GetString(4));
                var iLevel = cParser.GetInt(5);

                var lItemId = Convert.ToInt64(szItemId);
                if (lItemId != -1 && lItemId != -2)
                {
                    var pcGachaMachine = GetGachaMachine(nGachaType, nGachaIndex);
                    if (pcGachaMachine == null)
                    {
                        CServerLog.GetLogger().error(
                            "[Error : LoadGachaRarePrizeWinnerList()] if ( pcGachaMachine({0},{1})==NULL",
                            nGachaType, nGachaIndex);
                        return false;
                    }
                    
                    pcGachaMachine.AddRarePrizeWinner(szItemId, szNick, iLevel, true);
                    AddRarePrizeWinner(szItemId, szNick, iLevel, true);
                }
                else
                {
                    CServerLog.GetLogger().error(
                        "[Error : LoadGachaRarePrizeWinnerList()] Skip Data {0},{1},{2}",
                        nGachaType, nGachaIndex, lItemId);
                }
            }
            
            return true;
        }

        private bool LoadGachaSystemInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_LOAD_GACHA_SYSTEM_INFO, out var cParser);
            if (!bSuccess) return false;

            m_iMaxLucky = cParser.GetInt(1);
            m_iMaxCouponCount = cParser.GetInt(2);
            m_iCouponExtendPrice = cParser.GetInt(3);
            m_iCouponExtendCount = cParser.GetInt(4);
            m_iDiscountPercent = cParser.GetInt(5);
            m_iFreeBuyCooldownDays = cParser.GetInt(6);
            m_iDiscountCooldownDays = cParser.GetInt(7);
            m_iDefaultUserCouponCount = cParser.GetInt(8);
            
            var tGachaSystemInfo = new MM_PK.PROTO_GACHA_SYSTEM_INFO();
            tGachaSystemInfo.nMaxLuckyGuage = m_iMaxLucky;
            tGachaSystemInfo.nMaxCouponCount = m_iMaxCouponCount;
            tGachaSystemInfo.nCouponExtendPrice = m_iCouponExtendPrice;
            tGachaSystemInfo.nCouponExtendCount = m_iCouponExtendCount;
            tGachaSystemInfo.nDiscountPercent = m_iDiscountPercent;
            tGachaSystemInfo.nFreeBuyCooldownDays = m_iFreeBuyCooldownDays;
            tGachaSystemInfo.nDiscountCooldownDays = m_iDiscountCooldownDays;
            
            m_cGachaSystemInfoPacket = new CPacket();
            m_cGachaSystemInfoPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            m_cGachaSystemInfoPacket.SetSecondClass(MM_PK.PROTOCOL_GACHA_SECOND);
            m_cGachaSystemInfoPacket.SetThirdClass(MM_PK.PROTOCOL_GACHA_SYSTEM_INFO);
            m_cGachaSystemInfoPacket.CopyToUserDataArea(tGachaSystemInfo);

            return true;
        }

        private bool LoadGachaExtraReward()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_LOAD_GACHA_EXTRA_REWARD, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var szItemId = cParser.GetString(1);
                var iWinRate = (int) (cParser.GetDouble(2) * 100);
                AddExtraReward(iWinRate, szItemId);
            }
            
            return true;
        }

        public bool Init()
        {
            if (!LoadCouponListSetting()) return false;
            if (!LoadGachaGroupSetting()) return false;
            if (!LoadGachaItemList()) return false;
            if (!LoadGachaRarePrizeWinnerList()) return false;
            if (!LoadGachaSystemInfo()) return false;
            if (!LoadGachaExtraReward()) return false;
            
            return true;
        }

        public bool Reload()
        {
            m_pcGachaCoupon.Clear();
            for (var i = 0; i < MAX_GACHA_TYPE_NUM; i++)
            {
                m_aGachaMachines[i].Clear();
            }
            m_aGachaExtraRewards.Clear();

            if (!LoadCouponListSetting()) return false;
            if (!LoadGachaGroupSetting()) return false;
            if (!LoadGachaItemList()) return false;
            if (!LoadGachaRarePrizeWinnerList()) return false;
            if (!LoadGachaSystemInfo()) return false;
            if (!LoadGachaExtraReward()) return false;
            
            return true;
        }
        
        public void SendGachaSystemInfo(CMMUserContext cContext)
        {
            CServer.SendMessage(cContext, m_cGachaSystemInfoPacket);
        }

        public int GetMaxLuckyGauge()
        {
            return m_iMaxLucky;
        }

        public bool LoadUserGachaInfo(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_GACHA_USER_LUCKY, out var cParser,
                cContext.tStatInfo.nUserID);
            if (!bSuccess) return false;
            if (cParser.RowCount == 0)
            {
                bSuccess = CServerDataManager.ExecuteGameSP(
                    STORE_CREATE_USER_GACHA_INFO, out cParser,
                    cContext.tStatInfo.nUserID,
                    m_iDefaultUserCouponCount);

                if (!bSuccess) return false;
                if (cParser.IsResultError()) return false;

                cContext.tStatInfo.iGachaMaxCouponCnt = (short) cParser.Result;
            }
            else
            {
                cContext.tStatInfo.iGachaLucky = cParser.GetInt(1);
                cContext.tStatInfo.iGachaMaxCouponCnt = cParser.GetShort(2);
                cContext.tStatInfo.iFreeBuyCooldown = cParser.GetInt(3);
                cContext.tStatInfo.iDiscountCooldown = cParser.GetInt(4);
            }

            return true;
        }
    }
}