using System;
using System.Collections.Generic;
using cf_gamesrv.Log;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Gacha;

namespace cf_gamesrv.System.Gacha
{
   public class CGachaMachine
    {
        private int m_nGachaIndex;
        private readonly CGachaGroup[] m_aGachaGroups;
        private readonly List<string> m_lstRareItems;
        private MM_PK.PROTO_GACHA_DISPLAY_LIST_RESULT m_tDisplayList;
        private MM_PK.PROTO_GACHA_WINNERLIST_RES m_tWinnerList;

        public CGachaMachine(int nGachaIndex)
        {
            m_aGachaGroups = new CGachaGroup[P_SZ.MAX_GACHA_GROUP_NUM];
            m_lstRareItems = new List<string>();
            
            m_tDisplayList = new MM_PK.PROTO_GACHA_DISPLAY_LIST_RESULT();
            m_tDisplayList.stDisplayData = new ST_DISPLAY_DATA[P_SZ.MAX_GACHA_ITEMLIST_NUM * P_SZ.MAX_GACHA_GROUP_NUM];
            
            m_tWinnerList = new MM_PK.PROTO_GACHA_WINNERLIST_RES();
            m_tWinnerList.stWinnerInfo = new MM_PK.ST_WINNER_INFO[P_SZ.MAX_GACHA_WINNER_LIST];
            
            m_nGachaIndex = nGachaIndex;

            for (var i = 0; i < P_SZ.MAX_GACHA_GROUP_NUM; i++)
            {
                m_aGachaGroups[i] = new CGachaGroup();
            }
        }

        public void GetPrizeItem(ref int[] aCounts, ref PROTO_ITEM_ID_DATA[] aItemIds, 
            ref int[] aProbs, double dLucky)
        {
            for (var i = 0; i < P_SZ.MAX_GACHA_GROUP_NUM; i ++)
            {
                var pcGachaGroup = GetGachaGroup(i);
                if (pcGachaGroup == null) continue;
                
                if (pcGachaGroup.IsRare())
                {
                    pcGachaGroup.GetPrizeItem(ref aCounts[i], ref aProbs[i], ref aItemIds[i].szItemID, dLucky);
                }
                else
                {
                    pcGachaGroup.GetPrizeItem(ref aCounts[i], ref aProbs[i], ref aItemIds[i].szItemID, 0);
                }
            }
        }

        public ref MM_PK.PROTO_GACHA_WINNERLIST_RES GetWinnerList()
        {
            return ref m_tWinnerList;
        }

        public int GetGachaIndex()
        {
            return m_nGachaIndex;
        }

        public CGachaGroup GetGachaGroup(int nGroupIndex)
        {
            if (nGroupIndex < 0 || nGroupIndex >= P_SZ.MAX_GACHA_GROUP_NUM) return null;
            
            return m_aGachaGroups[nGroupIndex];
        }

        public MM_PK.PROTO_GACHA_DISPLAY_LIST_RESULT GetDisplayList()
        {
            return m_tDisplayList;
        }

        private void AddToDisplay(int nGroupIndex, string szItemId, int nRareType)
        {
            m_tDisplayList.stDisplayData[m_tDisplayList.nCount].nGachaGroup = nGroupIndex;
            m_tDisplayList.stDisplayData[m_tDisplayList.nCount].szItemID = szItemId;
            m_tDisplayList.stDisplayData[m_tDisplayList.nCount].nRareType = nRareType;
            m_tDisplayList.nCount++;
        }

        public void AddRare(int nGachaIndex, int nGachaType, int nGroupIndex, string szDisplay,
            int nCount, int nWinRate, string szItemId, int nRareType)
        {
            var pcGachaGroup = GetGachaGroup(nGroupIndex);
            pcGachaGroup.SetItemData(nCount, nWinRate, szItemId);
            var lItemId = Convert.ToInt64(szItemId);
            
            if (szDisplay == "Y")
            {
                m_tDisplayList.nGachaID = nGachaIndex;
                m_tDisplayList.nGachaType = nGachaType;
                AddToDisplay(nGroupIndex, szItemId, nRareType);
            }
            
            if (nRareType == 1)
            {
                pcGachaGroup.SetGroupRare(true);
                m_lstRareItems.Add(szItemId);
            }
            
            CServerLog.PrintContentsLog(
                "GACHA RARE : gachaType={0}, gachaId={1}, groupId={2}, itemId={3}, Prob={4}, Rare={5}",
                nGachaType, nGachaIndex, nGroupIndex, szItemId, nWinRate, nRareType);
        }

        public bool IsRareItem(string szItemId)
        {
            return m_lstRareItems.Contains(szItemId);
        }

        public void AddRarePrizeWinner(string szItemId, string szNickname, int iLevel, bool bInit)
        {
            if (bInit)
            {
                if (m_tWinnerList.nCount < P_SZ.MAX_GACHA_WINNER_LIST)
                {
                    m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].szRareItemID = szItemId;
                    NativeUtil.strncpy(
                        ref m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].szWinnerNickname,
                        szNickname, P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
                    //m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].szWinnerNickname = szNickname;
                    m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].iLevel = iLevel;
                    m_tWinnerList.nCount++;
                }
            }
            else
            {
                // Move all winners back first
                var nCount = m_tWinnerList.nCount < P_SZ.MAX_GACHA_WINNER_LIST 
                    ? m_tWinnerList.nCount
                    : P_SZ.MAX_GACHA_WINNER_LIST - 1;
                
                for (var i = 0; i < m_tWinnerList.nCount; i++)
                {
                    m_tWinnerList.stWinnerInfo[i + 1] = m_tWinnerList.stWinnerInfo[i];
                }

                m_tWinnerList.stWinnerInfo[0].szRareItemID = szItemId;
                NativeUtil.strncpy(
                    ref m_tWinnerList.stWinnerInfo[m_tWinnerList.nCount].szWinnerNickname,
                    szNickname, P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
                //m_tWinnerList.stWinnerInfo[0].szWinnerNickname = szNickname;
                m_tWinnerList.stWinnerInfo[0].iLevel = iLevel;
                m_tWinnerList.nCount++;
            }
        }
    }
}