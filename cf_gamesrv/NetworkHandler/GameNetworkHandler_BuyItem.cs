using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.System.Gacha;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Package;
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
    public partial class CGameNetworkHandler
    {
        private static BUYITEM_SERVER_RESULT UpdateBuyGPItem(
            CMMUserContext cContext,
            ref PROTO_BUY_ITEM tProtoBuyItem, 
            short nLogType,
            bool bAddToInven,
            bool bItemPeriodContinue)
        {
            CItemInfo cItemInfo;
            CItemSaleInfo cSaleInfo;
            
            // Item Count Check...
            if (tProtoBuyItem.nCount == 0 || tProtoBuyItem.nCount > P_SZ.MAX_BUY_ITEM_COUNT)
            {
                return SendBuyItemResult(cContext, 
                    PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                    BUYITEM.BUYITEM_FAIL);
            }

            // Valid Check...
            for (var i = 0; i < tProtoBuyItem.nCount; i++)
            {
                var bValidPurchase = false;
                var nItemIndex = tProtoBuyItem.nItemIndex[i];
                if (nItemIndex < P_SZ.MAX_ITEM)
                {
                    cItemInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);
                    for (var j = 0; j < cItemInfo.byPeriodCount; j++)
                    {
                        if (cItemInfo.aPeriodItem[j].szItemId == tProtoBuyItem.aItemID[i].szItemID)
                        {
                            bValidPurchase = true;
                            break;
                        }
                    }
                }

                if (!bValidPurchase)
                {
                    CServerLog.GetLogger().error(
                        "DEFEND_PURCHASE_HACK - usn {0}, item_index {1},  item_id {2} ",
                        cContext.tStatInfo.nUserID, nItemIndex, tProtoBuyItem.aItemID[i].szItemID);
                    return SendBuyItemResult(cContext, 
                        PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                        BUYITEM.BUYITEM_FAIL);
                }
            }

            // Check Item Buy Count, InvenFull and so on...
            for (var i = 0; i < tProtoBuyItem.nCount; i++)
            {
                if (CheckUserInventoryFull(cContext, tProtoBuyItem.aItemID[i].szItemID, out var bUnknownItem) ||
                    bUnknownItem)
                {
                    return SendBuyItemResult(cContext, 
                        PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                        BUYITEM.BUYITEM_MY_INVEN_LIMIT_FAIL);
                }
                
                cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtoBuyItem.nItemIndex[i]);
                if (cItemInfo == null) continue;

                if (cItemInfo.GetPropertyVal() == IP_AI_FARMING_CARD)
                {
                    if (!CheckUserAIGachaLimit(cContext, tProtoBuyItem.aItemID[i].szItemID))
                    {
                        return SendBuyItemResult(cContext, 
                            PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                            BUYITEM.BUYITEM_AI_GACHA_LIMIT_FAIL);
                    }
                }
            }

            for (var i = 0; i < tProtoBuyItem.nCount; i++)
            {
                for (var j = 0; j < P_SZ.MAX_SHOP_LIST; j++)
                {
                    if (CMainServer.m_aShopList[j].nItemIndex == tProtoBuyItem.nItemIndex[i] &&
                        CMainServer.m_aShopList[j].cItemInfo == 'D')
                    {
                        return SendBuyItemResult(cContext, 
                            PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                            BUYITEM.BUYITEM_FAIL);
                    }
                }
            }

            var tProtoBuyItemRet = new PROTO_BUY_ITEM_RESULT();
            
            /*if ( (tProtoBuyItem.dwBuyTime & 0x80000000) == 0)
            {
                // GachaEvent System
                // TODO
                tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                
                CServerLog.GetLogger().info(
                    "CBaseGameNetworkHandler::UpdateBuyGPItem, CouponIndex:{0}, Result:{1}",
                    tProtoBuyItem.dwBuyTime, tProtoBuyItemRet.eResult);

                if (tProtoBuyItemRet.eResult != BUYITEM.BUYITEM_SUCCESS)
                {
                    return SendBuyItemResult(cContext, 
                        MM_PK.PROTOCOL_MM_FIRST, MM_PK.PROTOCOL_BUY_ITEM_SECOND,
                        tProtoBuyItemRet.eResult);
                }
            }*/

            // Check if we need to contact BillServer
            cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtoBuyItem.nItemIndex[0]);
            if (cItemInfo == null)
            {
                return SendBuyItemResult(cContext, 
                    PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                    BUYITEM.BUYITEM_FAIL);
            }

            cSaleInfo = cItemInfo.GetSaleInfo(tProtoBuyItem.aItemID[0].szItemID);
            if (cSaleInfo == null)
            {
                return SendBuyItemResult(cContext, 
                    PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                    BUYITEM.BUYITEM_FAIL);
            }
            
            // US Billing, one at a time
#if USE_US_BILLING
            if (cSaleInfo.bCashItem)
            {
                var nPrice = 0;
                
                //if ((tProtoBuyItem.dwBuyTime & 0x80000000) == 0)
                //{
                //    // GachaEvent System
                //    // TODO
                //    
                //    nLogType = 39;
                //}
                //else
                {
                    for (var n = 0; n < cItemInfo.nItemCount; n++)
                    {
                        if (cItemInfo.aShopItems[n].szItemId == tProtoBuyItem.aItemID[0].szItemID)
                        {
                            nPrice = cItemInfo.aShopItems[n].nPrice;
                            break;
                        }
                    }
                }
                
                if (nPrice <= 0)
                {
                    return SendBuyItemResult(cContext, 
                        MM_PK.PROTOCOL_MM_FIRST, MM_PK.PROTOCOL_BUY_ITEM_SECOND,
                        BUYITEM.BUYITEM_FAIL);
                }

                if (!CPayLetter.GetInstance()
                    .RequestDeduct(cContext, ref tProtoBuyItem, 0, nPrice, bItemPeriodContinue, nLogType))
                {
                    return SendBuyItemResult(cContext, 
                        MM_PK.PROTOCOL_MM_FIRST, MM_PK.PROTOCOL_BUY_ITEM_SECOND,
                        BUYITEM.BUYITEM_FAIL);
                }

                return BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_DONT_PROCESS_EXTRA_INFO;
            }
#endif

            if (cItemInfo.eType == IT_PACKAGE)
            {
                ProcessBuyPackage(
                    cContext,
                    tProtoBuyItem.aItemID[0].szItemID,
                    tProtoBuyItem.nItemIndex[0],
                    false,
                    tProtoBuyItem.nInvenSRL,
                    -1,
                    null,
                    nLogType,
                    false);
                
                return BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_NORMAL;
            }
            
            if (tProtoBuyItem.nInstalmentCount >= 2)
            {
                CInstallmentSystem.GetInstance().ProcessBuy(
                    cContext,
                    tProtoBuyItem.nInstalmentCount,
                    tProtoBuyItem.bInstalmentAll,
                    tProtoBuyItem.aItemID[0].szItemID,
                    tProtoBuyItem.nItemIndex[0], 
                    nLogType,
                    tProtoBuyItem.nInvenSRL);
                
                return BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_DONT_PROCESS_EXTRA_INFO;
            }

            if (tProtoBuyItem.tGachaFlag == 1) // gacha_benefit freebuy
            {
                // todo
                return SendBuyItemResult(cContext, 
                    PROTOCOL_MM_FIRST, PROTOCOL_BUY_ITEM_SECOND,
                    BUYITEM.BUYITEM_FAIL);
            }
            else if (tProtoBuyItem.tGachaFlag == 2) // gacha_benefit discount
            {
                if (cContext.tStatInfo.iDiscountCooldown > NativeUtil.GetTimestamp())
                {
                    return SendBuyItemResult(cContext, 
                        PROTOCOL_MATCHMAKING, PROTOCOL_BUY_ITEM_RESULT,
                        BUYITEM.BUYITEM_FAIL);
                }
            }

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_BUY_ITEM_RESULT);
            
            tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_SUCCESS;
            tProtoBuyItemRet.nCount = 0;
            tProtoBuyItemRet.nItemIndex = new int[P_SZ.MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.aItemID = new PROTO_ITEM_ID_DATA[P_SZ.MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.nInvenSrl = new long[P_SZ.MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.nItemIndex = new int[P_SZ.MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.nDefaultDressInvenSrl = new PROTO_DEFAULT_DRESS_DATA[P_SZ.MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.nDefaultFuncInvenSrl = new PROTO_DEFAULT_FUNC_DATA[P_SZ.MAX_BUY_ITEM_COUNT];
            
            if (bItemPeriodContinue)
            {
                if (!CheckItemPeriodContinue(cContext, ref tProtoBuyItem))
                {
                    tProtoBuyItemRet.bItemPeriodContinue = true;
                    tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                    SendBuyItemResultFrame(cContext, cPacket, tProtoBuyItemRet);
                    
                    return BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_NORMAL;
                }
            }

            var eServerResult = BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_NORMAL;
            var nCharIndex = -1;

            for (var i = 0; i < tProtoBuyItem.nCount && bAddToInven; i++)
            {
                cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtoBuyItem.nItemIndex[i]);
                cSaleInfo = cItemInfo.GetSaleInfo(tProtoBuyItem.aItemID[i].szItemID);

                var bBuySuccess = true;
                var szItemType = cItemInfo.GetItemTypeString();

                //if (cItemInfo.eItemType == ITEM_TYPE.IT_WEAPON &&
                //    cItemInfo.nItemCategory1 == (int) WEAPON_CATEGORY.WC_MAIN)
                
                // user can only buy one weapon at a time, so we don't need to process extra info for function items
                if (cItemInfo.eType == IT_WEAPON)
                    eServerResult = BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_DONT_PROCESS_EXTRA_INFO;
                
                /* Check Mileage */
                if (cSaleInfo.bMileagePointItem)
                {
                    var eMPCheckBuyResult = 
                        CMileageSystem.GetInstance().CheckBuy(cContext.tStatInfo.nUserID, 
                            cItemInfo.szItemCode, tProtoBuyItem.aItemID[i].szItemID);

                    if (eMPCheckBuyResult != BUYITEM.BUYITEM_SUCCESS)
                    {
                        tProtoBuyItemRet.eResult = eMPCheckBuyResult;
                        break;
                    }
                }
                
                var bClanLimit = CheckBuyItemClanLimit(tProtoBuyItem.nItemIndex[i], cItemInfo.GetPropertyVal());

                if (bClanLimit && cContext.tStatInfo.byClanMember == 0)
                {
                    tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_NO_CLAN;
                    break;
                }

                CGDBGWParser cParser;
                bool bSuccess;
                if (cSaleInfo.bFriendPointItem)
                {
                    bSuccess = CServerDataManager.ExecuteGameSP(
                        STORE_BUY_FP_ITEM, out cParser,
                        cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, nLogType.ToString("00"),
                        tProtoBuyItem.aItemID[i].szItemID, szItemType, tProtoBuyItem.nInvenSRL);
                }
                else if (cSaleInfo.bMileagePointItem)
                {
                    bSuccess = CServerDataManager.ExecuteGameSP(
                        STORE_BUY_MP_ITEM, out cParser,
                        cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                        tProtoBuyItem.aItemID[i].szItemID, szItemType, tProtoBuyItem.nInvenSRL);
                }
                else if (cSaleInfo.bCashItem)
                {
#if USE_US_BILLING
                    // US Billing only allow one Cash item at a time
                    tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                    break;
#else
                    bSuccess = CServerDataManager.ExecuteGameSP(
                        STORE_BUY_CASH_ITEM, out cParser,
                        cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                        tProtoBuyItem.aItemID[i].szItemID, szItemType, "-", "-", 
                        cContext.tStatInfo.bSpecialUser ? "Y" : "N", tProtoBuyItem.nInvenSRL);
#endif
                }
                else
                {
                    if (bItemPeriodContinue)
                    {
                        if (tProtoBuyItem.nInvenSRL <= 0)
                        {
                            CServerLog.GetLogger().error("ITEM_PERIOD_CONTINUE 실패: {0}", tProtoBuyItem.nInvenSRL);
                            tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                            break;
                        }

                        bSuccess = CServerDataManager.ExecuteGameSP(
                            STORE_BUY_GP_ITEM, out cParser,
                            cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                            tProtoBuyItem.aItemID[i].szItemID, szItemType, 
                            cContext.tStatInfo.bSpecialUser ? "Y" : "N", tProtoBuyItem.nInvenSRL);
                    }
                    else
                    {
                        bSuccess = CServerDataManager.ExecuteGameSP(
                            STORE_BUY_GP_ITEM, out cParser,
                            cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                            tProtoBuyItem.aItemID[i].szItemID, szItemType, 
                            cContext.tStatInfo.bSpecialUser ? "Y" : "N", -1);
                    }
                }
                
#if DEBUG
                CServerLog.GetLogger().info(
                    "BuyItem - after DB Query, szItemID {0}, cParser.Result {1}", 
                    tProtoBuyItem.aItemID[i].szItemID, cParser.Result);
#endif

                if (!bSuccess)
                {
                    tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                    break;
                }

                if (cParser.Result >= 0)
                {
                    // GachaEvent
                    //if ((tProtoBuyItem.dwBuyTime & 0x80000000) == 0)
                    //{
                    //    
                    //}
                    //else
                    //{
                    //    
                    //}
                
                    // Process Achievement
                    // TODO
                    
                    var lInvenSrl = cParser.Result;
                    
#if !USE_US_BILLING
                    if (cSaleInfo.bCashItem)
                    {
                        var nPrice = cSaleInfo.nPrice;

                        if (tProtoBuyItem.tGachaFlag == 2)
                        {
                            CGachaSystem.GetInstance().GetDiscountPrice(ref nPrice);
                        }

                        if (!CPayLetter.GetInstance().RequestDeduct(
                            cContext, ref tProtoBuyItem, i, nPrice,
                            bItemPeriodContinue, nLogType))
                        {
                            tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                            break;
                        }

                        cContext.tStatInfo.nCash -= nPrice;
                    }
#endif
                    
                    tProtoBuyItemRet.nItemIndex[tProtoBuyItemRet.nCount] = tProtoBuyItem.nItemIndex[i];
                    tProtoBuyItemRet.aItemID[tProtoBuyItemRet.nCount].szItemID = tProtoBuyItem.aItemID[i].szItemID;

                    if (cItemInfo.nDefaultPosition >= 0 && cItemInfo.nDefaultPosition < P_SZ.MAX_WEAPONBUYLIST_SIZE &&
                        cItemInfo.eType == IT_WEAPON)
                    {
                        if (cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[cItemInfo.nDefaultPosition] == -1)
                            cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[cItemInfo.nDefaultPosition] = lInvenSrl;
                    }

                    GetDefaultDressInvenSrl(cContext,
                        cItemInfo.eType, tProtoBuyItem.nItemIndex[i], lInvenSrl, ref tProtoBuyItemRet,
                        ref nCharIndex);
                }
                else
                {
                    tProtoBuyItemRet.eResult = ParseBuyItemResult(cParser.Result, cSaleInfo);
                    bBuySuccess = false;
                }

                if (tProtoBuyItemRet.eResult == BUYITEM.BUYITEM_NOMONEY ||
                    tProtoBuyItemRet.eResult == BUYITEM.BUYITEM_FAIL)
                    break;
                if (bBuySuccess)
                {
                    tProtoBuyItemRet.nCount++;
                    
                    if (cSaleInfo.bMileagePointItem)
                    {
                        CMileageSystem.GetInstance().OnBuyItem(cContext.tStatInfo.nUserID, 
                            tProtoBuyItemRet.aItemID[i].szItemID, cItemInfo.szItemCode);
                        cContext.tStatInfo.nMileagePoint -= cSaleInfo.nPrice;
                    }
                }
            }

            if (bAddToInven)
            {
                for (var i = 0; i < tProtoBuyItemRet.nCount; i++)
                {
                    cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtoBuyItemRet.nItemIndex[i]);
                    cSaleInfo = cItemInfo.GetSaleInfo(tProtoBuyItemRet.aItemID[i].szItemID);
                    
                    var nPrice = cContext.cInven.BuyItem(
                        tProtoBuyItemRet.aItemID[i].szItemID,
                        tProtoBuyItemRet.nInvenSrl[i],
                        tProtoBuyItemRet.nDefaultDressInvenSrl[i].nDefaultDressInvenSrl,
                        tProtoBuyItemRet.nDefaultFuncInvenSrl[i].nDefaultFuncInvenSrl,
                        tProtoBuyItemRet.nItemIndex[i],
                        bItemPeriodContinue);

                    //if ((tProtoBuyItem.dwBuyTime & 0x80000000) == 0)
                    //{
                    //    // CouponEvent
                    //}
                    //else
                    //{
                    //    // LeagueTickets
                    //

                    if (nPrice > 0)
                    {
                        if (cSaleInfo.bCashItem || cSaleInfo.bFriendPointItem || cSaleInfo.bMileagePointItem)
                        {
                            ProcessBuyBonusPoint(cContext, ref tProtoBuyItemRet, i, nPrice);
                        }
                        else
                        {
                            cContext.tStatInfo.nGamePoint -= nPrice;
                        }
                    }

                    BuyItemAutoEquip(cContext, ref tProtoBuyItemRet, i, bItemPeriodContinue, nCharIndex);
                } // for
            } // bAddToInven
            else
            {
                tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
            }

            if (tProtoBuyItemRet.eResult == BUYITEM.BUYITEM_SUCCESS)
            {
                if (tProtoBuyItem.tGachaFlag == 1) // gacha_benefit freebuy
                {
                    cContext.tStatInfo.iFreeBuyCooldown = 
                        NativeUtil.GetTimestamp() + CGachaSystem.GetInstance().GetFreeBuyCooldownDaysTS();
                    
                    CServerDataManager.AExecuteGameQuery(
                        QUERY_UPDATE_USER_GACHA_FREEBUY_COOLDOWN, null, null,
                        cContext.tStatInfo.iFreeBuyCooldown,
                        cContext.tStatInfo.nUserID);
                    
                    tProtoBuyItemRet.nGachaBenefitFreeBuyCooldown =
                        CGachaSystem.GetInstance().GetFreeBuyCooldownDaysTS();
                }
                else if (tProtoBuyItem.tGachaFlag == 2) // gacha_benefit discount
                {
                    cContext.tStatInfo.iDiscountCooldown = 
                        NativeUtil.GetTimestamp() + CGachaSystem.GetInstance().GetDiscountCooldownDaysTS();
                    
                    CServerDataManager.AExecuteGameQuery(
                        QUERY_UPDATE_USER_GACHA_DISCOUNT_COOLDOWN, null, null,
                        cContext.tStatInfo.iDiscountCooldown,
                        cContext.tStatInfo.nUserID);
                    
                    tProtoBuyItemRet.nGachaBenefitDiscountCooldown =
                        CGachaSystem.GetInstance().GetDiscountCooldownDaysTS();
                }
            }

            SEND_RESULT:
            tProtoBuyItemRet.nUserCash = cContext.tStatInfo.nCash;
            tProtoBuyItemRet.nUserGP = cContext.tStatInfo.nGamePoint;
            SendBuyItemResultFrame(cContext, cPacket, tProtoBuyItemRet);

            return eServerResult;
        }
        
        private static void OnBuyItem(CMMUserContext cContext, CPacket cPacket)
        {
            var tProtoBuyItem10 = default(PROTO_BUY_ITEM_10);
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoBuyItem10) );
            var tProtoBuyItem = tProtoBuyItem10.ToBuyItem();

            // Check Item Buy Count...
            if (tProtoBuyItem.nCount > P_SZ.MAX_BUY_ITEM_COUNT || tProtoBuyItem.nCount < 0)
            {
                CServerLog.GetLogger().error("[ INVALID COUNT : iItemCount({0}) ]", tProtoBuyItem.nCount);
                return;
            }

            // The 1.0 client is the only authority on which ITEM_ID its buy window uses, and
            // this is the one place it states it, so keep it on the log.
            for (var i = 0; i < tProtoBuyItem.nCount; i++)
            {
                CServerLog.GetLogger().etcinfo(
                    "[ BUY_ITEM ] i({0}) , iItem({1}) , szItemID({2}) , nInvenSRL({3}) , bContinue({4})",
                    i, tProtoBuyItem.nItemIndex[i], tProtoBuyItem.aItemID[i].szItemID,
                    tProtoBuyItem.nInvenSRL, tProtoBuyItem.bItemPeriodContinue);
            }

            // Check Item Index...
            var bValidPurchase = true;
            for (var i = 0; i < tProtoBuyItem.nCount; i++)
            {
                var nItemIndex = tProtoBuyItem.nItemIndex[i];
                if (nItemIndex < 0 || nItemIndex >= P_SZ.MAX_ITEM_10)
                {
                    CServerLog.GetLogger().error("[ INVALID INDEX : i({0}) , iItem({1}) ]",
                        i, nItemIndex);
                    bValidPurchase = false;
                    break;
                }

                var cItemInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);
                if (cItemInfo == null)
                {
                    CServerLog.GetLogger().error("[ NOT ITEM : i({0}) , iItem({1}) ]", i, nItemIndex);
                    bValidPurchase = false;
                    break;
                }
            }

            if (!bValidPurchase)
            {
                var tProtoBuyItemRet = new PROTO_BUY_ITEM_RESULT();
                tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_BUY_ITEM_RESULT);
                SendBuyItemResultFrame(cContext, cPacket, tProtoBuyItemRet);
                return;
            }

            var aAutoLeagueTickets = new int[8];
            /*for (var i = 0; i < tProtoBuyItem.nCount; i++)
            {
                var nItemIndex = tProtoBuyItem.nItemIndex[i];
                if (nItemIndex < 0 || nItemIndex >= P_SZ.MAX_ITEM) continue;
                
                var nPropertyVal = CItemSystem.GetInstance().GetByItemIndex(nItemIndex).GetPropertyVal();
                if (nPropertyVal != P_SZ.ITEM_PROPERTY_AUTO_LEAGUE_CREATE_TICKET_8 &&
                    nPropertyVal != P_SZ.ITEM_PROPERTY_AUTO_LEAGUE_CREATE_TICKET_16 &&
                    nPropertyVal != P_SZ.ITEM_PROPERTY_AUTO_LEAGUE_CREATE_TICKET_32) continue;
                
                
            }*/

            var eBuyItemServerResult = UpdateBuyGPItem(cContext, ref tProtoBuyItem, 11, true, tProtoBuyItem.bItemPeriodContinue);
            ProcessAutoBuy(cContext, tProtoBuyItem.nCount, tProtoBuyItem.aItemID, eBuyItemServerResult);

            // OnBuyItem End...
        }
    }
}