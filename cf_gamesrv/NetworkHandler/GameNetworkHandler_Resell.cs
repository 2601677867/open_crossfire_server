using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

using static Network.Protocol.SV_PK;
using static Network.Protocol.LG_PK;
using static Network.Protocol.MM_PK;
using static Network.Protocol.CHATTING_PK;
using static Network.Protocol.SP_PK;
using static Network.Protocol.P_IGC;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.MMACTION;
using static Network.Protocol.SPECTATING_PK;
using static Network.Protocol.GMS_PK;
using static Network.Assert.ProtocolAssert;

using static DBGWMGR.E_GDBGW_DEFS;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static CItem GetResellItem(CMMUserContext cContext, long lInvenSrl)
        {
            var cItem = cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, lInvenSrl);
            if (cItem == null)
            {
                cItem = cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, lInvenSrl);
                if (cItem == null) return null;
            }

            var cItemInfo = cItem.GetInfo();
            if (cItemInfo == null) return null;

            if (cItemInfo.eType == ITEM_TYPE.IT_FUNC &&
                cItemInfo.GetPropertyVal() != IP_WAVE_CARD) return null;

            return cItem;
        }

        private static int GetWaveCardCount(CMMUserContext cContext, CItem cWaveCardItem)
        {
            var nWaveCardCount = 0;
            
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
            {
                var cItem = cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                if (cItem == null || cItem.GetInvenSRL() <= 0) continue;

                if (cItem.GetIndex() == cWaveCardItem.GetIndex())
                    nWaveCardCount++;
            }

            return nWaveCardCount;
        }

        private static void OnResellItem(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_RESELL_ITEM tResellReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tResellReq) );
            
            var tResellRet = new PROTO_RESELL_ITEM_RESULT();
            
            var cItem = GetResellItem(cContext, tResellReq.nInvenSrl);
            if (cItem == null)
            {
                tResellRet.eResult = RESELLITEM.RESELLITEM_NOITEM;
                goto SEND_RESULT;
            }

            if (cItem.GetPropertyVal() == IP_WAVE_CARD)
            {
                var cFuncItem = (CFuncItem) cItem;
                
                if (GetWaveCardCount(cContext, cFuncItem) == 1)
                {
                    tResellRet.eResult = RESELLITEM.RESELLITEM_WAVECARD_NOMORE;
                    goto SEND_RESULT;
                }

                if (cFuncItem.GetUseOn())
                {
                    tResellRet.eResult = RESELLITEM.RESELLITEM_FAIL;
                    goto SEND_RESULT;
                }
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_RESELL_ITEM, out var cParser,
                cContext.tStatInfo.nUserID, tResellReq.nInvenSrl);

            if (!bSuccess)
            {
                tResellRet.eResult = RESELLITEM.RESELLITEM_FAIL;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result == -1)
                    tResellRet.eResult = RESELLITEM.RESELLITEM_NOITEM;
                else
                    tResellRet.eResult = RESELLITEM.RESELLITEM_FAIL;

                goto SEND_RESULT;
            }

            cContext.tStatInfo.nGamePoint = (int) cParser.Result;
            tResellRet.nNewGamePoint = (uint) cContext.tStatInfo.nGamePoint;
            tResellRet.nInvenSrl = tResellReq.nInvenSrl;
            cContext.cInven.DeleteItem(cItem.GetInfo().eType, cItem.m_nInvenIndex);

            for (var i = 0; i < P_SZ.MAX_WEAPONBUYLIST_SIZE; i++)
            {
                if (cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[i] == tResellRet.nInvenSrl)
                {
                    cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[i] = -1;
                }
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_RESELL_ITEM_RESULT);
            cPacket.CopyToUserDataArea(tResellRet);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnResellItemReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_RESELL_ITEM_COMPENSATION_REQ tResellItemReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tResellItemReq) );
            
            var tResellItemRet = new PROTO_RESELL_ITEM_COMPENSATION_REQ_RESULT();

            var cWeaponItem = (CWeaponItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, tResellItemReq.nInvenSrl);
            if (cWeaponItem == null)
            {
                tResellItemRet.eResult = RESELLITEM_COMPENSATION_REQ.RESELLITEM_COMPENSATION_REQ_NOITEM;
                goto SEND_RESULT;
            }

            var nGauge = cWeaponItem.GetGauge();
            var nMaxGauge = cWeaponItem.GetInfo().nUseCount;
            if (nGauge >= 0 && nGauge <= nMaxGauge)
            {
                var dGauge = nGauge / nMaxGauge;
                var nCurGauge = dGauge * 100;
                
                tResellItemRet.nCurItemGauge = dGauge * 100;
                tResellItemRet.eResult = RESELLITEM_COMPENSATION_REQ.RESELLITEM_COMPENSATION_REQ_SUCCESS;
            }
            else
            {
                tResellItemRet.nCurItemGauge = 0;
                tResellItemRet.eResult = RESELLITEM_COMPENSATION_REQ.RESELLITEM_COMPENSATION_REQ_FAIL;
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_RESELL_ITEM_COMPENSATION_REQ_RESULT);
            cPacket.CopyToUserDataArea(tResellItemRet);
            CServer.SendMessage(cContext, cPacket);
        }
    }
}