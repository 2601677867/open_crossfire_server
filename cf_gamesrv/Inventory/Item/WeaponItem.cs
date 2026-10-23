using System.Diagnostics;
using cf_gamesrv.Inventory.Sack;
using Network.ProtocolStruct.Inven;

namespace cf_gamesrv.Inventory.Item
{
    public class CWeaponItem : CItem
    {
        public CSack m_pcSack;
        public int m_nSlotIndex;
        private bool m_bDefaultFuncItem;

        public CWeaponItem(WEAPONITEM_INST ptItem) : base(ptItem)
        {
            m_pcSack = null;
            m_nSlotIndex = -1;
            SetDefaultFuncItem(false);
        }

        public CSack GetSack()
        {
            return m_pcSack;
        }

        public int GetSlotIndex()
        {
            return m_nSlotIndex;
        }

        public bool IsDefaultFuncItem()
        {
            return m_bDefaultFuncItem;
        }
        
        public void SetDefaultFuncItem(bool bDefault)
        {
            m_bDefaultFuncItem = bDefault;
        }
    }
    
    public class WEAPONITEM_INST : ITEM_INST
    {
        public bool bVScope;
        public int nVScopeMin;
        public int nVScopeMax;
        public bool bWeaponUpgrade;

        public WEAPONITEM_INST()
        {
            bVScope = false;
            nVScopeMin = 0;
            nVScopeMax = 0;
            bWeaponUpgrade = false;
        }
    }
}