using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using cf_gamesrv.Inventory.Common;
using Commons.Native;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;

using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Inventory.Item
{
    public class CFuncItem : CItem
    {
        private bool m_bFuncUse;
        private string m_szUCCSprayText1;
        private string m_szUCCSprayText2;
        private byte m_nUCCTextColorIndex;
        private byte m_nUCCBackGroudIndex;
        private byte m_nColorChattingColor;
        private byte m_nColorNameColor;
        public CCharItem m_cCharacterItem;
        private bool m_bDefaultFuncItem;
        private CItemSpecialData m_cSpecialData;

        public CFuncItem(FUNCITEM_INST ptItem) : base(ptItem)
        {
            m_cSpecialData = new CItemSpecialData();
            m_cCharacterItem = null;
            m_bFuncUse = ptItem.bFuncUse;
            m_szUCCSprayText1 = ptItem.szUCCSprayText1;
            m_szUCCSprayText2 = ptItem.szUCCSprayText2;
            m_nUCCTextColorIndex = ptItem.nUCCTextColorIndex;
            m_nUCCBackGroudIndex = ptItem.nUCCBackGroudIndex;
            m_nColorChattingColor = ptItem.nColorChattingColor;
            if (m_nColorChattingColor == (int) UCCCOLOR.UCCCOLOR_EMPTY || m_nColorChattingColor >= (int) UCCCOLOR.UCCCOLOR_MAX)
                m_nColorChattingColor = (int) UCCCOLOR.NO_COLOR;
            m_nColorNameColor = ptItem.nColorNameColor;
            if (m_nColorNameColor == (int) UCCCOLOR.UCCCOLOR_EMPTY || m_nColorNameColor >= (int) UCCCOLOR.UCCCOLOR_MAX)
                m_nColorNameColor = (int) UCCCOLOR.NO_COLOR;
            
            SetDefaultFuncItem(false);
            m_cSpecialData.SetData(GetInfo(), ref ptItem.tWaveCardData);
        }
        
        public override unsafe void GetInst(PROTO_ITEM_INST* pInst, int caller)
        {
            Debug.Assert(pInst != null);
            if (pInst == null) return;
            
            base.GetInst(pInst, caller);

            var ptProtoFuncItem = (PROTO_FUNCITEM_INST*) pInst;
            ptProtoFuncItem->bFuncUse = m_bFuncUse;
            NativeUtil.strcpy(ptProtoFuncItem->szUCCSprayText1, ref m_szUCCSprayText1);
            NativeUtil.strcpy(ptProtoFuncItem->szUCCSprayText2, ref m_szUCCSprayText2);
            ptProtoFuncItem->nUCCBackGroudIndex = m_nUCCBackGroudIndex;
            ptProtoFuncItem->nUCCTextColorIndex = m_nUCCTextColorIndex;
        }

        public CItemSpecialData GetSpecialData()
        {
            return m_cSpecialData;
        }

        public void SetUCCText(string szUCCText1, string szUCCText2)
        {
            m_szUCCSprayText1 = szUCCText1;
            m_szUCCSprayText2 = szUCCText2;
        }
        
        public void SetUCCTextColorIndex(byte byTextColorIndex)
        {
            m_nUCCTextColorIndex = byTextColorIndex;
        }
        
        public void SetUCCBackGroundIndex(byte byBackGroundIndex)
        {
            m_nUCCBackGroudIndex = byBackGroundIndex;
        }

        public void SetColorChatting(UCCCOLOR eColor)
        {
            m_nColorChattingColor = (byte)eColor;
        }
        
        public void SetColorCallName(UCCCOLOR eColor)
        {
            m_nColorNameColor = (byte)eColor;
        }
        
        public void SetDefaultFuncItem(bool bDefault)
        {
            m_bDefaultFuncItem = bDefault;
        }
        
        public bool IsDefaultFuncItem()
        {
            return m_bDefaultFuncItem;
        }

        public bool GetUseOn()
        {
            return m_bFuncUse;
        }

        public void SetUseOn(bool bUse)
        {
            m_bFuncUse = bUse;
        }
        
        public void UseItem(ref int nUseCount, double dRepairRate = 0)
        {
            if (m_nGauge == P_SZ.MAX_ITEM_GAUGE)
            {
                nUseCount = 0;
            }
            else
            {
                var nNewGauge = m_nGauge - nUseCount;
                if (nNewGauge < 0)
                {
                    nUseCount = m_nGauge;
                    nNewGauge = 0;
                }
                SetGauge(nNewGauge, dRepairRate);
            }
        }
    }
    
    public class FUNCITEM_INST : ITEM_INST
    {
        public bool bFuncUse;
        public string szUCCSprayText1;
        public string szUCCSprayText2;
        public byte nUCCTextColorIndex;
        public byte nUCCBackGroudIndex;
        public byte nColorChattingColor;
        public byte nColorNameColor;
        public PROTO_WAVECARD_INST tWaveCardData;

        public unsafe FUNCITEM_INST()
        {
            //tWaveCardData.aSlots = new short[P_SZ.MAX_WAVE_SLOT_COUNT];

            bFuncUse = false;
            szUCCSprayText1 = "";
            szUCCSprayText2 = "";
            nUCCTextColorIndex = 0;
            nUCCBackGroudIndex = 0;
            nColorChattingColor = 0;
            nColorNameColor = 0;

            tWaveCardData.bFavorite = 0;
            tWaveCardData.nWaveCardEnchant = 0;
            for (var i = 0; i < P_SZ.MAX_WAVE_SLOT_COUNT; i++)
                tWaveCardData.aSlots[i] = -1;
        }
    }
}