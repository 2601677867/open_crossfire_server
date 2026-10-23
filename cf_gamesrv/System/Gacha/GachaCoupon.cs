using System.Collections.Generic;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Gacha;

namespace cf_gamesrv.System.Gacha
{
    public class CGachaCoupon
    {
        public class CGachaCouponData
        {
            public int nCouponID;
            public int nChangeNeedCnt;
            public string szItemID;
            public int nGachaItemIndex;
        }
        
        public MM_PK.PROTO_GACHA_COUPON_LIST_RESULT m_tGachaCouponList;
        private readonly List<CGachaCouponData> m_lstGachaCoupons; // internal usage for managed code

        public CGachaCoupon()
        {
            m_tGachaCouponList.nListCount = 0;
            m_tGachaCouponList.stCouponInfo = new PROTO_COUPON_DATA[P_SZ.MAX_COUPON_LIST_NUM];
            m_lstGachaCoupons = new List<CGachaCouponData>();
        }

        public void Clear()
        {
            m_tGachaCouponList.nListCount = 0;
            m_lstGachaCoupons.Clear();
        }
        
        public void AddGachaCoupon(int nCouponID, int nChangeNeedCnt, string szItemID, int nGachaItemIndex)
        {
            m_tGachaCouponList.stCouponInfo[m_tGachaCouponList.nListCount].nCouponID = nCouponID;
            m_tGachaCouponList.stCouponInfo[m_tGachaCouponList.nListCount].nChangeNeedCnt = nChangeNeedCnt;
            m_tGachaCouponList.stCouponInfo[m_tGachaCouponList.nListCount].szItemID = szItemID;
            m_tGachaCouponList.stCouponInfo[m_tGachaCouponList.nListCount].nGachaItemIndex = nGachaItemIndex;
            m_tGachaCouponList.nListCount++;
            
            m_lstGachaCoupons.Add(new CGachaCouponData
            {
                nCouponID = nCouponID,
                nChangeNeedCnt = nChangeNeedCnt,
                szItemID = szItemID,
                nGachaItemIndex = nGachaItemIndex
            });
        }

        public CGachaCouponData GetCouponData(int nCouponID, string szItemID)
        {
            for (var i = 0; i < m_lstGachaCoupons.Count; i++)
            {
                if (m_lstGachaCoupons[i].nCouponID == nCouponID &&
                    m_lstGachaCoupons[i].szItemID == szItemID &&
                    m_lstGachaCoupons[i].nGachaItemIndex == 0)
                {
                    return m_lstGachaCoupons[i];
                }
            }

            return null;
        }
        
        public CGachaCouponData GetCouponData(int nCouponID, string szItemID, int nChangeNeedCnt, int nGachaItemIndex)
        {
            for (var i = 0; i < m_lstGachaCoupons.Count; i++)
            {
                if (m_lstGachaCoupons[i].nCouponID == nCouponID &&
                    m_lstGachaCoupons[i].szItemID == szItemID &&
                    m_lstGachaCoupons[i].nChangeNeedCnt == nChangeNeedCnt &&
                    m_lstGachaCoupons[i].nGachaItemIndex == nGachaItemIndex)
                {
                    return m_lstGachaCoupons[i];
                }
            }

            return null;
        }

        public eGACHA_USE_COUPON UseCoupon(int nCouponID, string szItemID, int nGauge, ref int nUseCount)
        {
            var cCouponData = GetCouponData(nCouponID, szItemID);
            if (cCouponData == null) return eGACHA_USE_COUPON.GACHA_USE_COUPON_NOITEM;

            var eResult = nGauge < cCouponData.nChangeNeedCnt 
                ? eGACHA_USE_COUPON.GACHA_USE_COUPON_NOT_ENOUGH 
                : eGACHA_USE_COUPON.GACHA_USE_COUPON_SUCCESS;
            nUseCount = cCouponData.nChangeNeedCnt;
            
            return eResult;
        }
    }
}