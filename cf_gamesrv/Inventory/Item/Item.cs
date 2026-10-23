using System;
using System.Diagnostics;
using cf_gamesrv.Inventory.Common;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Inventory.ItemTime;
using Commons.Native;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;

namespace cf_gamesrv.Inventory.Item
{
    public abstract class CItem : CListItem
    {
        protected string m_szItemId;
        private string m_szItemCode;
        public int m_nInvenIndex;
        private int m_nItemIndex;
        private long m_lInvenSrl;
        private CItemTime m_cItemTime;
        protected int m_nGauge;
        private int m_nRepairCost;
        private int m_nCurrentGauge;
        private bool m_bWeeklyWeapon;

        protected CItem(ITEM_INST ptItem)
        {
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(ptItem.szItemId, ptItem.szItemCode);
            Debug.Assert(cItemInfo != null);
            if (cItemInfo == null) return;

            m_szItemId = ptItem.szItemId;
            if (string.IsNullOrEmpty(ptItem.szItemCode))
                m_szItemCode = cItemInfo.szItemCode;
            else
                m_szItemCode = ptItem.szItemCode;

            m_nInvenIndex = -1;
            m_nItemIndex = cItemInfo.nIndex;
            m_lInvenSrl = ptItem.lInvenSrl;
            m_cItemTime = CItemTime.CreateItemTime(ref ptItem.tItemTime);
            m_nGauge = ptItem.nGaugeBar;
            m_nRepairCost = ptItem.nRepairCost;
            m_nCurrentGauge = ptItem.nCurrentGauge;
            SetGauge(ptItem.nGaugeBar, cItemInfo.dRepairRate);
            m_bWeeklyWeapon = ptItem.bWeeklyWeapon;
        }

        public virtual unsafe void GetInst(PROTO_ITEM_INST* pInst, int caller)
        {
            Debug.Assert(pInst != null);
            if (pInst == null) return;

            NativeUtil.strcpy(pInst->szItemId, ref m_szItemId);
            NativeUtil.strcpy(pInst->szItemCode, ref m_szItemCode);
            
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(m_szItemId, m_szItemCode);
            if (cItemInfo == null) return;

            pInst->lInvenSrl = m_lInvenSrl;
            pInst->tItemTime = m_cItemTime.GetTime(caller);
            if (P_SZ.g_eSavedItemInstType == SAVEDITEMINSTTYPE.SAVEDITEMINSTTYPE_CLIENT || caller != 0)
                pInst->nGaugeBar = m_nGauge;
            else
            {
                pInst->nCurrentGauge = m_nGauge;
                if (m_nGauge == P_SZ.MAX_ITEM_GAUGE)
                {
                    pInst->nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
                }
                else if (cItemInfo.eType == ITEM_TYPE.IT_FUNC)
                {
                    pInst->nGaugeBar = m_nGauge;
                }
                else
                {
                    if (cItemInfo.nUseCount != 0)
                        pInst->nGaugeBar = m_nGauge * 100 / cItemInfo.nUseCount;
                    else
                        pInst->nGaugeBar = 0;
                    if (m_nGauge > 0 && pInst->nGaugeBar == 0) pInst->nGaugeBar = 1;
                }
            }
        }

        public string GetItemID()
        {
            return m_szItemId;
        }

        public int GetIndex()
        {
            return m_nItemIndex;
        }
        
        public CItemInfo GetInfo()
        {
            return CItemSystem.GetInstance().GetItemInfo(m_nItemIndex);
        }

        public int GetTeamEffect()
        {
            return GetInfo().nTeamEffect;
        }

        public void SetGauge(int nNewGauge, double dRepairRate = 0)
        {
            m_nGauge = nNewGauge;
            if (P_SZ.g_eSavedItemInstType == SAVEDITEMINSTTYPE.SAVEDITEMINSTTYPE_CLIENT) return;

            if (CItemSystem.GetInstance().GetItemInfo(m_nItemIndex).eType == ITEM_TYPE.IT_WEAPON &&
                CItemSystem.GetInstance().GetItemInfo(m_nItemIndex).bRepairYN)
            {
                var nItemMaxGauge = CItemSystem.GetInstance().GetItemInfo(m_nItemIndex).nUseCount;
                if (nItemMaxGauge == m_nGauge)
                    SetRepairCost(0);
                else
                {
                    var nNewRepair = (nItemMaxGauge - m_nGauge) / 2;
                    if ((nItemMaxGauge - m_nGauge) % 2 != 0)
                        nNewRepair++;
                    SetRepairCost((int)(nNewRepair * dRepairRate));
                }
            }
        }

        private void SetRepairCost(int nRepair)
        {
            m_nRepairCost = nRepair;
        }

        public int GetRepairCost()
        {
            return m_nRepairCost;
        }

        public string GetItemCode()
        {
            return m_szItemCode;
        }
        
        public CItemTime GetItemTime()
        {
            return m_cItemTime;
        }
        
        public int GetGauge()
        {
            return m_nGauge;
        }

        public long GetInvenSRL()
        {
            return m_lInvenSrl;
        }

        public int GetModeFlag()
        {
            return GetInfo().GetModeFlag();
        }

        public ITEM_PROPERTY GetPropertyVal()
        {
            return GetInfo().GetPropertyVal();
        }
        
        public int GetExtraVal()
        {
            return GetInfo().GetExtraVal();
        }
        
        public int GetFuncVal()
        {
            return GetInfo().GetFuncVal();
        }
        
        public void SetWeeklyWeapon(bool bWeeklyWeapon)
        {
            m_bWeeklyWeapon = bWeeklyWeapon;
        }

        public bool IsWeeklyWeapon()
        {
            return m_bWeeklyWeapon;
        }

        public static bool operator <(CItem a, CItem b)
        {
            var cMyItemInfo = a.GetInfo();
            var cCompareItemInfo = b.GetInfo();
            
            if ((int)cMyItemInfo.eType < (int)cCompareItemInfo.eType) return true;
            if (cMyItemInfo.eType == cCompareItemInfo.eType) return false;

            if (cMyItemInfo.eType != ITEM_TYPE.IT_WEAPON)
            {
                if (cMyItemInfo.eType == ITEM_TYPE.IT_DRESS || cMyItemInfo.eType != ITEM_TYPE.IT_CHAR)
                    return true;
                return cMyItemInfo.nCharItemIndex < cCompareItemInfo.nCharItemIndex;
            }

            if (cMyItemInfo.nItemCategory1 >= cCompareItemInfo.nItemCategory1)
                if (cMyItemInfo.nItemCategory1 == cCompareItemInfo.nItemCategory1)
                    if (cMyItemInfo.nItemCategory2 >= cCompareItemInfo.nItemCategory2)
                        if (cMyItemInfo.nItemCategory2 == cCompareItemInfo.nItemCategory2)
                            if (cMyItemInfo.nSortIndex <= cCompareItemInfo.nSortIndex)
                                if (cMyItemInfo.nSortIndex == cCompareItemInfo.nSortIndex)
                                    return string.CompareOrdinal(cMyItemInfo.szName, cCompareItemInfo.szName) < 0;
                                else return false;
                            else return true;
                        else return false;
                    else return true;
                else return false;
            else return true;
        }

        public static bool operator >(CItem a, CItem b)
        {
            throw new NotImplementedException();
        }
        
        public bool IsSameItem(string szItemId, string szItemCode)
        {
            Debug.Assert(!string.IsNullOrEmpty(szItemId) || !string.IsNullOrEmpty(szItemCode));
            if (string.IsNullOrEmpty(szItemId) && string.IsNullOrEmpty(szItemCode)) return false;
            
            if (!string.IsNullOrEmpty(szItemId))
            {
                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
                if (cItemInfo == null) return false;
                
                return cItemInfo.szItemCode == m_szItemCode;
            }
            if (!string.IsNullOrEmpty(szItemCode))
                return szItemCode == m_szItemCode;
            return false;
        }
    }
    
    public abstract class ITEM_INST
    {
        public string szItemId;
        public string szItemCode;
        public long lInvenSrl;
        public ITEM_TIME tItemTime;
        public int nGaugeBar;
        public int nRepairCost;
        public int nCurrentGauge;
        public bool bWeeklyWeapon;

        protected ITEM_INST()
        {
            szItemId = "";
            szItemCode = "";
            nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
            nRepairCost = 0;
            nCurrentGauge = 0;
            bWeeklyWeapon = false;

            tItemTime = new ITEM_TIME
            {
                wYear = 3000,
                wMonth = 12,
                wDay = 31,
                wHour = 23,
                wMinute = 59,
            };
        }
    }
}