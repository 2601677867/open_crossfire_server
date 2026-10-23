using System.Collections.Generic;
using cf_gamesrv.Log;
using cf_gamesrv.Util;
using Network.Protocol;

namespace cf_gamesrv.System.Gacha
{
    public class CGachaGroup
    {
        private int m_nGroupIndex;
        private int m_iMinWinRate;
        private int m_iMaxWinRate;
        private bool m_bRare;
        private List<GACHA_ITEM> m_aGachaItems;

        public CGachaGroup()
        {
            m_aGachaItems = new List<GACHA_ITEM>();
            m_iMinWinRate = 1;
        }

        public int GetGroupIndex()
        {
            return m_nGroupIndex;
        }
        
        public void SetGroupInfo(int nGroupIndex, int iWinRate)
        {
            m_nGroupIndex = nGroupIndex;
            m_iMaxWinRate = iWinRate;
        }
        
        public bool IsRare()
        {
            return m_bRare;
        }

        public void SetGroupRare(bool bRare)
        {
            m_bRare = bRare;
        }

        public void SetItemData(int nCount, int nWinRate, string szItemId)
        {
            if (m_aGachaItems.Count >= P_SZ.MAX_GACHA_ITEMLIST_NUM)
            {
                CServerLog.GetLogger().error(
                    "{0} OutOfMemory!! MAX_GACHA_ITEMLIST_NUM!!",
                    szItemId);
            }

            var nLastProb = 1;
            if (m_aGachaItems.Count > 0)
            {
                nLastProb = m_aGachaItems[m_aGachaItems.Count - 1].nTotalProb;
                nWinRate += m_aGachaItems[m_aGachaItems.Count - 1].nTotalProb;
            }
            
            m_aGachaItems.Add(new GACHA_ITEM
            {
                nPrevProb = nLastProb,
                nTotalProb = nWinRate,
                nProb = nWinRate - nLastProb,
                nCount = nCount,
                szItemId = szItemId
            });
        }

        public void GetPrizeItem(ref int iCount, ref int iProb, ref string szItemId, double dLucky)
        {
            var randomValue = CRandomUtil.GetRandomNumber() % 10001 + 1;
            if (randomValue >= 10000) randomValue = 10000;
            if (randomValue < 1) randomValue = 1;

            if (randomValue < m_iMinWinRate || randomValue > m_iMaxWinRate)
            {
                if (m_nGroupIndex != 3 && m_iMaxWinRate != 0)
                {
                    CServerLog.PrintGachaLog(
                        "CGachaGroup::GetPrizeItem()[{0}~{1}] {2}",
                        m_iMinWinRate, m_iMaxWinRate, m_nGroupIndex);
                }
                
                return;
            }

            randomValue = CRandomUtil.GetRandomNumber() % 10001 + 1;
            if (randomValue >= 10000) randomValue = 10000;
            if (randomValue < 1) randomValue = 1;

            var nLuckyProb = 0;
            for (var i = 0; i < m_aGachaItems.Count; i++)
            {
                var nMin = m_aGachaItems[i].nPrevProb;
                var nMax = m_aGachaItems[i].nTotalProb;
                
                if (dLucky > 0)
                {
                    if (i == 0)
                    {
                        nLuckyProb = (int) (nMax * dLucky / 100);
                        nMax += nLuckyProb;
                    }
                    else if (i == 1)
                    {
                        nMin += nLuckyProb;
                    }
                }

                if (randomValue >= nMin && randomValue <= nMax)
                {
                    iCount = m_aGachaItems[i].nCount;
                    iProb = nMax - nMin;
                    szItemId = m_aGachaItems[i].szItemId;
                    return;
                }
            }
            
            if (m_nGroupIndex != 3)
            {
                CServerLog.PrintGachaLog("CGachaGroup::GetPrizeItem() {0}", randomValue);
            }
        }
    }
}