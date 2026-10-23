using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Inventory.Sack;
using cf_gamesrv.System;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;

using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.Inventory.Common
{
    public class CItemSpecialData
    {
        private PROTO_WAVECARD_INST m_tWaveCard;
        private bool m_bWaveCard;
        private bool m_bWaveRuby;
        private CSack m_pcSack;
        private short m_wFunction6;
        private long m_lTargetInvenSRL;

        public CItemSpecialData()
        {
            m_tWaveCard = new PROTO_WAVECARD_INST();
            m_tWaveCard.tWaveCardType = unchecked((byte) -1);
            m_bWaveCard = false;
            m_bWaveRuby = false;
            m_pcSack = null;
            m_wFunction6 = 0;
            m_lTargetInvenSRL = -1;
        }

        public void SetData(CItemInfo cItemInfo, ref PROTO_WAVECARD_INST ptWaveCardData)
        {
            if (cItemInfo == null) return;

            m_bWaveCard = cItemInfo.GetPropertyVal() == IP_WAVE_CARD;
            m_bWaveRuby = cItemInfo.GetPropertyVal() == IP_WAVE_RUBY;
            m_wFunction6 = (short) cItemInfo.GetPropertyVal();
            
            if (IsWaveCard())
            {
                m_tWaveCard = ptWaveCardData;

                if (m_tWaveCard.nWaveCardEnchant > CWaveMode.GetInstance().GetWaveCardMaxLevel())
                    m_tWaveCard.nWaveCardEnchant = CWaveMode.GetInstance().GetWaveCardMaxLevel();
                m_tWaveCard.tWaveCardType = (byte) cItemInfo.GetExtraVal();
            }
        }

        public void SetSack(CSack pcSack)
        {
            m_pcSack = pcSack;
        }
        
        public CSack GetSack()
        {
            return m_pcSack;
        }

        public void SetEnchant(byte nEnchant)
        {
            m_tWaveCard.nWaveCardEnchant = nEnchant;
        }

        public unsafe void SetSlot(byte byIndex, int nItemIndex)
        {
            if (byIndex >= CWaveMode.GetInstance().GetMaxWaveSlot() || nItemIndex <= -1) return;
            
            var cItem = CItemSystem.GetInstance().GetItemInfo(nItemIndex);
            if (cItem != null)
                m_tWaveCard.aSlots[byIndex] = (short)cItem.nIndex;
        }

        public void SetFavorite(bool bFavorite)
        {
            m_tWaveCard.bFavorite = bFavorite ? (byte) 1 : (byte) 0;
        }

        public bool IsWaveCard()
        {
            return m_bWaveCard;
        }

        public PROTO_WAVECARD_INST GetWaveCardData()
        {
            return m_tWaveCard;
        }

        public void AttachToTarget(long lTargetInvenSRL)
        {
            m_lTargetInvenSRL = lTargetInvenSRL;
        }
        
        public void DetachFromTarget()
        {
            m_lTargetInvenSRL = -1;
        }

        public long GetTargetInvenSRL()
        {
            return m_lTargetInvenSRL;
        }
    }
}