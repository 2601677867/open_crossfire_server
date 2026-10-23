using System.Diagnostics;
using cf_gamesrv.Inventory.Common;
using cf_gamesrv.Log;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;

using static Network.Protocol.P_SZ;
using static Network.ProtocolStruct.ITEM_TYPE;

namespace cf_gamesrv.Inventory.Item
{
    public class CCharItem : CItem
    {
        private CDressItem[,] m_aCharParts;
        private bool m_bPeriodCharacter;
        private CFuncItem[] m_aDefaultFuncItems;
        private long[] m_aDefaultFuncItemSrl;

        public CCharItem(CHARITEM_INST ptItem) : base(ptItem)
        {
            m_aCharParts = new CDressItem[MAX_DRESS_PART, MAX_DRESS_LAYER];
            m_aDefaultFuncItems = new CFuncItem[MAX_PERIOD_CHAR_FUNC];
            SetPeriodCharacter(false);
            m_aDefaultFuncItemSrl = new long[MAX_PERIOD_CHAR_FUNC];
        }

        public override unsafe void GetInst(PROTO_ITEM_INST* pInst, int caller)
        {
            Debug.Assert(pInst != null);
            if (pInst == null) return;
            
            base.GetInst(pInst, caller);
            
            var ptProtoCharItem = (PROTO_CHARITEM_INST*) pInst;

            // 1.0 carries one default dress per body part ; the second layer has no wire slot.
            for (var i = 0; i < MAX_DRESS_PART; i++)
            {
                var cDressItem = m_aCharParts[i, 0] != null ? m_aCharParts[i, 0] : m_aCharParts[i, 1];
                ptProtoCharItem->nDefaultDressInvenSrl[i] =
                    cDressItem != null ? cDressItem.GetInvenSRL() : 0;
            }
            
            for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
            {
                if (m_aDefaultFuncItems[i] != null)
                    ptProtoCharItem->nDefaultFuncInvenSrl[i] = m_aDefaultFuncItems[i].GetInvenSRL();
                else
                    ptProtoCharItem->nDefaultFuncInvenSrl[i] = 0;
            }
        }

        public bool IsPeriodCharacter()
        {
            return m_bPeriodCharacter;
        }

        public CDressItem GetDressItem(int nDressCategory, int nLayer)
        {
            return m_aCharParts[nDressCategory, nLayer];
        }

        public bool HaveDefaultFuncItem()
        {
            for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i ++)
                if (m_aDefaultFuncItems[i] != null)
                    return true;

            return false;
        }

        public bool SetDefaultFuncItemUseOn(bool bUse)
        {
            for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i ++)
                if (m_aDefaultFuncItems[i] != null)
                    m_aDefaultFuncItems[i].SetUseOn(bUse);
            
            return true;
        }

        /*public long GetDefaultFuncItemSrl(int index)
        {
            return index >= 0 && index < P_SZ.MAX_PERIOD_CHAR_FUNC ? m_aDefaultFuncItemSrl[index] : 0;
        }*/
        
        public CFuncItem GetDefaultFuncItem(int nFuncIndex)
        {
            Debug.Assert(nFuncIndex >= 0);
            Debug.Assert(nFuncIndex < MAX_PERIOD_CHAR_FUNC);
            
            return nFuncIndex >= 0 && nFuncIndex < MAX_PERIOD_CHAR_FUNC ? m_aDefaultFuncItems[nFuncIndex] : null;
        }

        public bool Update(CDressItem[,] aNewDressItem)
        {
            Debug.Assert(aNewDressItem != null);
            if (aNewDressItem == null) return false;

            for (var i = 0; i < MAX_DRESS_PART; i++)
            for (var j = 0; j < MAX_DRESS_LAYER; j++)
            {
                if (aNewDressItem[i, j] != null)
                {
                    if (aNewDressItem[i, j] != GetDressItem(i, j) && !PutOnDress(aNewDressItem[i, j], out _))
                        return false;
                }
                else if (GetDressItem(i, j) != null && !TakeOffDress(i, j))
                    return false;
            }

            return true;
        }
        
        public bool TakeOffDress(int nDressCategory, int nLayer)
        {
            if (m_aCharParts[nDressCategory, nLayer] == null) return false;

            m_aCharParts[nDressCategory, nLayer].m_cCharacterItem = null;
            m_aCharParts[nDressCategory, nLayer] = null;
            return true;
        }
        
        public bool PutOnDress(CDressItem cDressItem, out CDressItem cExistDressItem)
        {
            cExistDressItem = null;
            Debug.Assert(cDressItem != null);
            if (cDressItem == null) return false;
            
            var pDressItemInfo = cDressItem.GetInfo();

            Debug.Assert(pDressItemInfo.eType == IT_DRESS);
            if (pDressItemInfo.eType != IT_DRESS) return false;
            
            if (pDressItemInfo.szCharItemId != "-" &&
                !IsSameItem(pDressItemInfo.szCharItemId, null))
            {
                CServerLog.GetLogger().error(
                    "[CCharItem::PutOnDress] Error this->item_id:[{0}], pDressItemInfo_id:[{1}], " +
                    "pDressItemInfo->szCharItemID:[{2}],  pDressItemInfo->szCode:[{3}]",
                    m_szItemId, pDressItemInfo.szItemId, 
                    pDressItemInfo.szCharItemId, pDressItemInfo.szItemCode);
                return false;
            }

            var nDressCategory = pDressItemInfo.nItemCategory2;
            var byDressLayer = pDressItemInfo.byDressItemLayer;
            if (nDressCategory >= MAX_DRESS_PART)
            {
                if (byDressLayer == 1)
                    nDressCategory -= MAX_DRESS_PART;
            }
            
            if (nDressCategory >= MAX_DRESS_PART || byDressLayer >= MAX_DRESS_LAYER)
                return false;

            if (cDressItem.m_cCharacterItem != null)
                TakeOffDress(nDressCategory, byDressLayer);
            if (m_aCharParts[nDressCategory, byDressLayer] != null)
            {
                cExistDressItem = m_aCharParts[nDressCategory, byDressLayer];
                TakeOffDress(nDressCategory, byDressLayer);
            }
            
            cDressItem.m_cCharacterItem = this;
            m_aCharParts[nDressCategory, byDressLayer] = cDressItem;
            
            return true;
        }

        public bool AddDefaultFuncItem(CFuncItem cFuncItem, int nIndex)
        {
            Debug.Assert(cFuncItem != null);
            if (cFuncItem == null) return false;

            var cFuncItemInfo = cFuncItem.GetInfo();
            
            Debug.Assert(cFuncItemInfo.eType == IT_FUNC);
            if (cFuncItemInfo.eType != IT_FUNC) return false;

            cFuncItem.m_cCharacterItem = this;
            m_aDefaultFuncItems[nIndex] = cFuncItem;
            
            return true;
        }
        
        public void SetPeriodCharacter(bool bDefault)
        {
            m_bPeriodCharacter = bDefault;
        }
    }

    public class CHARITEM_INST : ITEM_INST
    {
        public long[,] nDefaultDressInvenSrl;
        public long[] nDefaultFuncInvenSrl;

        public CHARITEM_INST()
        {
            nDefaultDressInvenSrl = new long[MAX_DRESS_PART, MAX_DRESS_LAYER];
            nDefaultFuncInvenSrl = new long[MAX_PERIOD_CHAR_FUNC];

            for (var i = 0; i < MAX_DRESS_PART; i++)
                for (var j = 0; j < MAX_DRESS_LAYER; j ++)
                    nDefaultDressInvenSrl[i, j] = 0;

            for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                nDefaultFuncInvenSrl[i] = 0;
        }
    }
}