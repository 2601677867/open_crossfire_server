using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.System.Gacha;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Gacha;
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
using static Network.ProtocolStruct.ITEM_TYPE;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public class CAISystemHandler : CBaseNetworkHandler
    {
        private static void OnAIWeaponPieceCombine(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_AI_WEAPON_PIECE_COMBINE tProtoAIWeaponPieceCombine = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoAIWeaponPieceCombine) );
            
            var tResult = new PROTO_AI_WEAPON_PIECE_COMBINE_RESULT();
            tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;

            CServerLog.GetLogger().info(
                "Combine Weapon | coupon id {0}, item_id {1}, count {2}, inven_srl {3}",
                tProtoAIWeaponPieceCombine.nCouponID,
                tProtoAIWeaponPieceCombine.szItemID,
                tProtoAIWeaponPieceCombine.nCount,
                tProtoAIWeaponPieceCombine.lInvenSrl);

            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(IT_FUNC,
                tProtoAIWeaponPieceCombine.lInvenSrl);

            if (cFuncItem == null)
            {
                tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_NOTFOUND_ITEM;
                goto SEND_RESULT;
            }

            if (cFuncItem.GetPropertyVal() != IP_AI_WEAPON_PIECE)
            {
                tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;
                goto SEND_RESULT;
            }

            var cGachaCoupon = CGachaSystem.GetInstance().GetDisplayCouponList();
            if (cGachaCoupon == null)
            {
                tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;
                goto SEND_RESULT;
            }

            var cCouponData = cGachaCoupon.GetCouponData(
                tProtoAIWeaponPieceCombine.nCouponID,
                tProtoAIWeaponPieceCombine.szItemID,
                tProtoAIWeaponPieceCombine.nCount,
                cFuncItem.GetIndex());
            
            if (cCouponData == null)
            {
                tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;
                goto SEND_RESULT;
            }

            var nUseCount = cCouponData.nChangeNeedCnt;
            if (cFuncItem.GetGauge() < nUseCount)
            {
                tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;
                goto SEND_RESULT;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USE_COUPON, out var cParser,
                tProtoAIWeaponPieceCombine.lInvenSrl, tProtoAIWeaponPieceCombine.szItemID);
            if (!bSuccess)
            {
                tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_DB_FAIL;
                goto SEND_RESULT;
            }
            
            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tProtoAIWeaponPieceCombine.szItemID);

            if (cItemInfo == null)
            {
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result >= -3 && cParser.Result <= -2)
                {
                    tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;
                }
                else if (cParser.Result == -1)
                {
                    tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_NOTFOUND_ITEM;
                }
                else
                {
                    tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;
                }
                
                goto SEND_RESULT;
            }

            tResult.tRewardItemInfo.eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_ITEM;
            tResult.tRewardItemInfo.szItemID = tProtoAIWeaponPieceCombine.szItemID;
            tResult.tRewardItemInfo.nItemIndex = cItemInfo.nIndex;
            tResult.tRewardItemInfo.nItemCnt = 1;

            if (cItemInfo.eType == IT_CHAR)
            {
                tResult.tRewardItemInfo.nInvenSrl = 0;
                var b1 = CItemSystem.CopyDefaultDressInvenSrl(tResult.tRewardItemInfo.szItemID, cContext,
                    ref tResult.tRewardItemInfo.nDefaultDressInvenSrl);
                var b2 = CItemSystem.CopyDefaultFuncInvenSrl(tResult.tRewardItemInfo.szItemID, cContext,
                    ref tResult.tRewardItemInfo.nDefaultFuncInvenSrl);
                if (!b1 || !b2)
                    tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.PIECE_COMBINE_FAIL;
            }
            else
            {
                tResult.tRewardItemInfo.nInvenSrl = cParser.Result;
            }

            cContext.cInven.BuyItem(
                tResult.tRewardItemInfo.szItemID, 
                tResult.tRewardItemInfo.nInvenSrl,
                tResult.tRewardItemInfo.nDefaultDressInvenSrl,
                tResult.tRewardItemInfo.nDefaultFuncInvenSrl,
                tResult.tRewardItemInfo.nItemIndex, 
                0, 
                false);

            tResult.eResult = PROTO_AI_WEAPON_PIECE_COMBINE_RESULT.RESULT.SUCCESS;
            CServerLog.GetLogger().info(
                "[USN : {0}][WEAPON_PIECE_COMBINE_SUCCESS][ItemID : {1}][InvenSRL : {2}][ItemIndex : {3}]",
                cContext.tStatInfo.nUserID, tResult.tRewardItemInfo.szItemID, 
                cParser.Result, tResult.tRewardItemInfo.nItemIndex);
            
            cFuncItem.UseItem(ref nUseCount);
            tResult.wRemainCount = (short) cFuncItem.GetGauge();
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_AI_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_AI_WEAPON_PIECE_COMBINE_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }

        public static string OnPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_AI_WEAPON_PIECE_COMBINE:
                    OnAIWeaponPieceCombine(cContext, cPacket);
                    return "AI_WEAPON_PIECE_COMBINE";
            }

            return null;
        }
    }
}