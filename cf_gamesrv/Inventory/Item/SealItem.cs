using System.Diagnostics;
using Network.Protocol;
using Network.ProtocolStruct.Inven;

namespace cf_gamesrv.Inventory.Item
{
    public class CSealItem : CItem
    {
        private int[] m_aItemIndex;

        public CSealItem(SEALITEM_INST ptSealItem) : base(ptSealItem)
        {
            m_aItemIndex = ptSealItem.m_aItemIndex;
        }

        public override unsafe void GetInst(PROTO_ITEM_INST* pInst, int caller)
        {
            Debug.Assert(pInst != null);
            if (pInst == null) return;
            
            base.GetInst(pInst, caller);
            
            var ptProtoSealItem = (PROTO_SEALITEM_INST*) pInst;
            
            for (var i = 0; i < P_SZ.MAX_SEAL_ITEM_COUNT; i ++)
                ptProtoSealItem->aItemIndex[i] = m_aItemIndex[i];
        }
    }
    
    public class SEALITEM_INST : ITEM_INST
    {
        public int[] m_aItemIndex;

        public SEALITEM_INST()
        {
            m_aItemIndex = new int[P_SZ.MAX_SEAL_ITEM_COUNT];
            for (var i = 0; i < P_SZ.MAX_SEAL_ITEM_COUNT; i++)
                m_aItemIndex[i] = 0;
        }
    }
}