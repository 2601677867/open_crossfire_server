using System.Diagnostics;
using cf_gamesrv.Inventory.Common;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Inventory.ItemTime;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;

using static Network.Protocol.P_SZ;
using static Network.ProtocolStruct.ITEM_TYPE;

namespace cf_gamesrv.Inventory.Sack
{
    public class CSack : CListItem
    {
        private int m_nItemIndex;
        private string m_szCode;
        private int nSackSRL2;
        private int nSackSRL;
        private CWeaponItem[,] m_aWeapons;
        private CItemTime m_cItemTime;
        private int m_nInvenIndex;
        private bool m_bEnabled;
        private CFuncItem m_pcFuncItem;
        private int nDummy2;
        private int nDummy3;

        public CSack(SACK_INST ptSackInst)
        {
            m_aWeapons = new CWeaponItem[(int)WEAPON_CATEGORY.MAX_WEAPON_CATEGORY, MAX_WEAPON_SLOT];
            
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(ptSackInst.szID, ptSackInst.szCode);
           
            m_szCode = ptSackInst.szCode;
            m_nItemIndex = cItemInfo.nIndex;
            nSackSRL2 = 0;
            nSackSRL = ptSackInst.nSackSRL;
            m_cItemTime = CItemTime.CreateItemTime(ref ptSackInst.Time);
            m_nInvenIndex = -1;
            m_bEnabled = !m_cItemTime.IsExpired();
            nDummy2 = -1;
            nDummy3 = -1;
            
            for (var i = 0; i < (int)WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++) 
            for (var j = 0; j < g_aWeaponSlotCount[i]; j++) 
                m_aWeapons[i, j] = null;

            m_pcFuncItem = null;
        }

        public virtual unsafe void GetInst(PROTO_SACK_INST* pInst, int caller)
        {
            Debug.Assert(pInst != null);
            if (pInst == null) return;

            NativeUtil.strcpy(pInst->szCode, ref m_szCode);
            pInst->nSackSRL = nSackSRL;
            pInst->Time = m_cItemTime.GetTime(caller);
            for (var i = 0; i < (int)WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++) 
            for (var j = 0; j < g_aWeaponSlotCount[i]; j++)
                if (m_aWeapons[i, j] != null)
                    pInst->aaWeaponItemInvenSRL[MAX_WEAPON_SLOT * i + j] = m_aWeapons[i, j].GetInvenSRL();
                else
                    pInst->aaWeaponItemInvenSRL[MAX_WEAPON_SLOT * i + j] = 0;
        }

        public CItemTime GetSackTime()
        {
            return m_cItemTime;
        }

        public void SetSackTime(ITEM_TIME tItemTime)
        {
            m_cItemTime.SetItemTime(ref tItemTime);
        }

        public void SetInvenIndex(int nInvenIndex)
        {
            m_nInvenIndex = nInvenIndex;
        }

        public int GetInvenIndex()
        {
            return m_nInvenIndex;
        }

        public int GetItemIndex()
        {
            return m_nItemIndex;
        }

        public int GetSrl()
        {
            return nSackSRL;
        }

        public void SetEnabled(bool bEnabled)
        {
            m_bEnabled = bEnabled;
        }
        
        public bool IsEnabled()
        {
            return m_bEnabled;
        }

        public void SetBagSetFuncItem(CFuncItem pcFuncItem)
        {
            m_pcFuncItem = pcFuncItem;
        }

        public CFuncItem GetBagSetFuncItem()
        {
            return m_pcFuncItem;
        }

        public CWeaponItem GetWeaponItem(WEAPON_CATEGORY eCategory, int nSlotIndex)
        {
            Debug.Assert(nSlotIndex >= 0 && nSlotIndex < g_aWeaponSlotCount[(int) eCategory]);
            if (nSlotIndex >= 0 && nSlotIndex < g_aWeaponSlotCount[(int) eCategory])
                return m_aWeapons[(int) eCategory, nSlotIndex];

            return null;
        }
        
        public CWeaponItem GetWeaponItem(long nInvenSRL)
        {
            Debug.Assert(nInvenSRL > 0);
            if (nInvenSRL <= 0) return null;
            
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i++)
            for (var j = 0; j < g_aWeaponSlotCount[i]; j++)
                if (m_aWeapons[i, j] != null &&
                    m_aWeapons[i, j].GetInvenSRL() == nInvenSRL)
                    return m_aWeapons[i, j];

            return null;
        }

        public bool Update(CWeaponItem[,] aWeaponItems)
        {
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i++)
            for (var j = 0; j < g_aWeaponSlotCount[i]; j++)
                if (GetWeaponItem((WEAPON_CATEGORY) i, j) != null)
                    TakeOutWeapon(i, j, 0);
            
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i++)
            for (var j = 0; j < g_aWeaponSlotCount[i]; j++)
                if (aWeaponItems[i, j] != null &&
                    GetWeaponItem((WEAPON_CATEGORY) i, j) != aWeaponItems[i, j] &&
                    !PutInWeapon(aWeaponItems[i, j]))
                    return false;

            return true;
        }

        public bool TakeOutWeapon(int nWeaponType, int nWeaponSlot, int caller)
        {
            if (nWeaponSlot < 0 || nWeaponSlot >= g_aWeaponSlotCount[nWeaponType]) return false;
            if (m_aWeapons[nWeaponType, nWeaponSlot] == null) return false;

            m_aWeapons[nWeaponType, nWeaponSlot].m_pcSack = null;
            m_aWeapons[nWeaponType, nWeaponSlot].m_nSlotIndex = -1;
            m_aWeapons[nWeaponType, nWeaponSlot] = null;
            return true;
        }

        public bool PutInWeapon(CWeaponItem pcWeaponItem)
        {
            Debug.Assert(pcWeaponItem != null);
            if (pcWeaponItem == null) return false;
            var cItemInfo = pcWeaponItem.GetInfo();

            Debug.Assert(cItemInfo.eType == IT_WEAPON);
            if (cItemInfo.eType != IT_WEAPON) return false;
            if (pcWeaponItem.m_pcSack == this) return false;

            var nIndex = -1;
            var nWeaponSlot = cItemInfo.nItemCategory1;
            for (var i = 0; i < g_aWeaponSlotCount[nWeaponSlot]; i++)
            {
                if (m_aWeapons[nWeaponSlot, i] != null)
                {
                    if (nWeaponSlot == (int) WEAPON_CATEGORY.WC_THROW &&
                        m_aWeapons[nWeaponSlot, i].GetInfo().nItemCategory2 == cItemInfo.nItemCategory2)
                    {
                        // flashbang, grenede, smoking granede can only exist 1 type at one time
                        nIndex = i;
                    }
                }
                else if (nIndex < 0)
                    nIndex = i;
            }

            if (nIndex < 0) nIndex = g_aWeaponSlotCount[nWeaponSlot] - 1;

            nDummy2 = -1;
            nDummy3 = -1;

            if (m_aWeapons[nWeaponSlot, nIndex] != null)
                TakeOutWeapon(nWeaponSlot, nIndex, 0);
            if (pcWeaponItem.m_pcSack != null)
                pcWeaponItem.m_pcSack.TakeOutWeapon(nWeaponSlot, pcWeaponItem.GetSlotIndex(), 1);

            if (nWeaponSlot == (int) WEAPON_CATEGORY.WC_THROW)
            {
                if (nDummy3 == -1)
                {
                    pcWeaponItem.m_pcSack = this;
                    pcWeaponItem.m_nSlotIndex = nIndex;
                    m_aWeapons[nWeaponSlot, nIndex] = pcWeaponItem;
                }
                else
                {
                    pcWeaponItem.m_pcSack = this;
                    pcWeaponItem.m_nSlotIndex = nDummy3;
                    m_aWeapons[nWeaponSlot, nDummy3] = pcWeaponItem;
                }
            }
            else
            {
                pcWeaponItem.m_pcSack = this;
                pcWeaponItem.m_nSlotIndex = nIndex;
                m_aWeapons[nWeaponSlot, nIndex] = pcWeaponItem;
            }

            return true;
        }
    }
}