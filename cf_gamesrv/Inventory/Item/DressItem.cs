namespace cf_gamesrv.Inventory.Item
{
    public class CDressItem : CItem
    {
        public CCharItem m_cCharacterItem;
        private bool m_bDefaultFuncItem;

        public CDressItem(DRESSITEM_INST ptItem) : base(ptItem)
        {
            m_cCharacterItem = null;
            SetDefaultFuncItem(false);
        }

        public CCharItem GetCharacterItem()
        {
            return m_cCharacterItem;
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
    
    public class DRESSITEM_INST : ITEM_INST
    {
        public int nDummy1;
        public int nDummy2;

        public DRESSITEM_INST()
        {
            nDummy1 = 0;
            nDummy2 = 0;
        }
    }
}