using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.System.Gacha;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Gacha;
using Network.Server;

using static Network.Protocol.P_SZ;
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
    public class CGachaHandler : CBaseNetworkHandler
    {
        private static void ReqGachaOpen(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_IDENTIFY tProtocolGachaIdentify = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtocolGachaIdentify) );

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GACHA_IDENTIFY_RESULT);

            var tProtoGachaIdentifyResult = new PROTO_GACHA_IDENTIFY_RESULT();
            tProtoGachaIdentifyResult.aItemIndex = new int[MAX_GACHA_GROUP_NUM];
            tProtoGachaIdentifyResult.aItemID = new PROTO_ITEM_ID_DATA[MAX_GACHA_GROUP_NUM];
            tProtoGachaIdentifyResult.aCurrentGauge = new int[MAX_GACHA_GROUP_NUM];
            tProtoGachaIdentifyResult.aInvenSrl = new long[MAX_GACHA_GROUP_NUM];
            tProtoGachaIdentifyResult.aDefaultDressInvenSrl = new PROTO_DEFAULT_DRESS_DATA[MAX_GACHA_GROUP_NUM];
            tProtoGachaIdentifyResult.aDefaultFuncInvenSrl = new PROTO_DEFAULT_FUNC_DATA[MAX_GACHA_GROUP_NUM];
            tProtoGachaIdentifyResult.aItemCnt = new int[MAX_GACHA_GROUP_NUM];
            tProtoGachaIdentifyResult.lExtraItemSrl = -1;
            
            CGachaMachine pcGachaMachine = null;

            var nGachaType = 1;
            var nGachaIndex = -1;
            var nSendToInvenCount = 0;
            var iRareItemGroupId = -1;
            var nPrizeCnt = 0;
            var bSendToInven = true;
            string szWinnerNickName = null;

            var aProbs = new int[MAX_GACHA_GROUP_NUM];
            var aItemId = new PROTO_ITEM_ID_DATA[MAX_GACHA_GROUP_NUM];
            var aItemCnt = new int[MAX_GACHA_GROUP_NUM];
            var aPrizeItemId = new PROTO_ITEM_ID_DATA[MAX_GACHA_GROUP_NUM];
            var aPrizeItemCnt = new int[MAX_GACHA_GROUP_NUM];
            var bUseFreeCoupon = false;
            long nFreeCouponInvenSrl = -1;
            
            CFuncItem cFreeCouponItem = null;

            if (tProtocolGachaIdentify.nGachaItemIndex > 0)
            {
                cFreeCouponItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, tProtocolGachaIdentify.nInvenSrl);
                
                if (cFreeCouponItem == null || cFreeCouponItem.GetGauge() <= 0)
                {
                    tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_FAIL;
                    cPacket.CopyToUserDataArea(tProtoGachaIdentifyResult);
                    CServer.SendMessage(cContext, cPacket);
                    CServerLog.PrintGachaLog(
                        "[USN : {0}][tProtocolGachaIdentify.nGachaItemIndex {1}]",
                        cContext.tStatInfo.nUserID, tProtocolGachaIdentify.nGachaItemIndex);
                    return;
                }

                bUseFreeCoupon = true;
                nFreeCouponInvenSrl = cFreeCouponItem.GetInvenSRL();
            }

            //var iItemIndex = CItemManager.GetItemIndexBySrl(cContext.tStatInfo.lUSN, tProtocolGachaIdentify.nInvenSrl);
            //var cItem = CStorageManager.GetCFItemProfileByIndex(iItemIndex);
            var cFuncItem =
                (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, tProtocolGachaIdentify.nInvenSrl);

            var nPropertyVal = IP_NONE;
            
            if (cFreeCouponItem != null)
            {
                var cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtocolGachaIdentify.nGachaItemIndex);
                if (cItemInfo != null)
                {
                    nPropertyVal = cItemInfo.GetPropertyVal();
                    nGachaIndex = cItemInfo.GetExtraVal();
                }
            }
            else if (cFuncItem != null)
            {
                nPropertyVal = cFuncItem.GetPropertyVal();
                nGachaIndex = cFuncItem.GetExtraVal();
            }
            
            if ((cFuncItem != null || cFreeCouponItem != null) &&
                (nPropertyVal == IP_CASH_GACHA ||
                 nPropertyVal == IP_GP_GACHA))
            {
                var nNowTick = NativeUtil.GetTickCount();
                
                if (nNowTick - cContext.tStatInfo.lGachaLastOpenTicks <= 1500)
                {
                    tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_INCORRECT_OPEN_TIME;
                    cPacket.CopyToUserDataArea(tProtoGachaIdentifyResult);
                    CServer.SendMessage(cContext, cPacket);
                    CServerLog.PrintGachaLog(
                        "GachaHandler::ReqGachaOpen : Check hack user : Usn = {0}, Req_SEC = {1}",
                        cContext.tStatInfo.nUserID,
                        nNowTick - cContext.tStatInfo.lGachaLastOpenTicks);
                    return;
                }

                cContext.tStatInfo.lGachaLastOpenTicks = nNowTick;
            }

            // check if storage is full
            uint nTotalStorageItemCount = 0;
            var bIsStorageFull = false;
            for (var i = 0; i < (int) ITEM_TYPE.MAX_ITEM_TYPE; i++)
            {
                var nItemCount = cContext.cInven.GetItemCount((ITEM_TYPE) i);
                nTotalStorageItemCount += nItemCount;
                if (nItemCount + MAX_GACHA_GROUP_NUM >= MAX_LIST_ITEM - 10)
                    bIsStorageFull = true;
            }

            if (nTotalStorageItemCount + MAX_GACHA_GROUP_NUM >= MAX_ITEM)
                bIsStorageFull = true;

            if (cFuncItem != null || cFreeCouponItem != null)
            {
                if (nPropertyVal == IP_CASH_GACHA)
                    nGachaType = (int)GACHA.CASH_GACHA;
                else if (nPropertyVal == IP_GP_GACHA)
                    nGachaType = (int)GACHA.GP_GACHA;
                else if (nPropertyVal == IP_AI_GACHA_BOX)
                    nGachaType = (int)GACHA.AI_GACHA;
                else if (nPropertyVal == IP_AI_GACHA_SPECIAL_BOX)
                    nGachaType = (int)GACHA.AI_BOSS_GACHA;
                else if (nPropertyVal == IP_AI_FARMING_CARD)
                {
                    tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_NOT_ENOUGH;
                    cPacket.CopyToUserDataArea(tProtoGachaIdentifyResult);
                    CServer.SendMessage(cContext, cPacket);
                    return;
                }
                else if (nPropertyVal == IP_NEW_RECOMMEND_PRESENT_BOX)
                    nGachaType = (int)GACHA.FPOINT_NEW_GACHA;
                else if (nPropertyVal == IP_LEVEL_UP_PRESENT_BOX)
                    nGachaType = (int)GACHA.FPOINT_LEVELUP_GACHA;
                else if (nPropertyVal == IP_AUTOLEAGUE_REWARD_GACHA)
                    nGachaType = (int)GACHA.AUTOLEAGUE_REWARD_GACHA;
                else
                {
                    tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_FAIL;
                    cPacket.CopyToUserDataArea(tProtoGachaIdentifyResult);
                    CServer.SendMessage(cContext, cPacket);
                    CServerLog.PrintPrimaryError(
                        "[USN : {0}][tProtocolGachaIdentify.nInvenSrl {1}]",
                        cContext.tStatInfo.nUserID, tProtocolGachaIdentify.nInvenSrl);
                    return;
                }
                
                pcGachaMachine = CGachaSystem.GetInstance().GetGachaMachine(nGachaType, nGachaIndex);
                if (pcGachaMachine == null)
                {
                    CServerLog.PrintPrimaryError(
                        "GachaHandler::ReqGachaOpen : Not found GachaMachine : Key = {0}, Type = {1}, Index = {2}",
                        cContext.nClientKey, nGachaType, nGachaIndex);
                }

                tProtoGachaIdentifyResult.nCashType = (int) nPropertyVal;
            }

            if (cFreeCouponItem == null && cFuncItem == null
                || nPropertyVal != IP_CASH_GACHA
                && nPropertyVal != IP_GP_GACHA
                && nPropertyVal != IP_AI_GACHA_BOX
                && nPropertyVal != IP_AI_GACHA_SPECIAL_BOX
                && nPropertyVal != IP_NEW_RECOMMEND_PRESENT_BOX
                && nPropertyVal != IP_LEVEL_UP_PRESENT_BOX
                && nPropertyVal != IP_AUTOLEAGUE_REWARD_GACHA
                || cFuncItem != null && cFuncItem.GetGauge() <= 0
                || pcGachaMachine == null)
            {
                tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_NOT_ENOUGH;
                CServerLog.PrintGachaLog(
                    "[USN : {0}][GACHA_IDENTIFY_NOT_ENOUGH]",
                    cContext.tStatInfo.nUserID);

                if (pcGachaMachine == null)
                {
                    CServerLog.PrintGachaLog(
                        " GachaMachine == NULL : gachaid={0}, gachatype={1} ",
                        nGachaIndex, nGachaType);
                }

                goto LABEL_GACHA_IDENTIFY_END;
            }

            CServerLog.PrintGachaLog(
                "GachaHandler::ReqGachaOpen : Type = {0}, Index = {1}",
                nGachaType, nGachaIndex);

            // CN doesn't give rare prize when lucky is full
            var dLucky = cContext.tStatInfo.iGachaLucky / CGachaSystem.GetInstance().GetMaxLuckyGauge() * 100;
            if (cFreeCouponItem != null)
                dLucky = 100;
            
            pcGachaMachine.GetPrizeItem(
                ref aItemCnt,
                ref aItemId,
                ref aProbs,
                dLucky);

            CServerLog.PrintGachaLog(
                "[USN : {0}][CGachaMachine::GetPrizeItem {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}",
                cContext.tStatInfo.nUserID,
                aItemCnt[0], aItemId[0].szItemID,
                aItemCnt[1], aItemId[1].szItemID,
                aItemCnt[2], aItemId[2].szItemID,
                aItemCnt[3], aItemId[3].szItemID);

            var v126 = false;
            var v166 = false;

            for (var i = 0; i < MAX_GACHA_GROUP_NUM; i++)
            {
                if (aItemCnt[i] <= 0) continue;
                
                var eItemType = CItemSystem.GetInstance().GetItemTypeByID(aItemId[i].szItemID);
                var bNewGachaItem = false;
                var v118 = 0;
                if (eItemType == ITEM_TYPE.IT_CHAR && !v166)
                {
                    var cItemInfo = CItemSystem.GetInstance().GetInfoByID(aItemId[i].szItemID);

                    if (cItemInfo != null)
                    {
                        for (var n = 0; n < cContext.cInven.GetItemCount(ITEM_TYPE.IT_CHAR); n++)
                        {
                            var cCharItem = (CCharItem) cContext.cInven.GetItem(ITEM_TYPE.IT_CHAR, n);
                            if (cCharItem == null) continue;

                            if (cCharItem.GetInfo().aPeriodItem[0].wDayPeriod == 0 &&
                                cCharItem.GetInfo().aPeriodItem[0].wMinutePeriod == 0)
                            {
                                if (cCharItem.GetItemCode() == cItemInfo.szItemCode)
                                {
                                    v166 = true;
                                    if (bIsStorageFull)
                                        bNewGachaItem = true;
                                    break;
                                }
                            }
                        }

                        if (!v166)
                        {
                            v126 = true;
                            bNewGachaItem = true;
                        }
                    }
                }
                else if (eItemType == ITEM_TYPE.IT_FUNC)
                {
                    var cItemInfo = CItemSystem.GetInstance().GetInfoByID(aItemId[i].szItemID);
                    if (cItemInfo != null && cItemInfo.GetPropertyVal() == IP_GACHA_COUPON)
                    {
                        var v115 = false;
                        for (var n = 0; n < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); n++)
                        {
                            var cExistFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, n);
                            if (cExistFuncItem == null ||
                                cExistFuncItem.GetPropertyVal() != IP_GACHA_COUPON) continue;

                            v115 = true;
                            if (aItemCnt[i] + cExistFuncItem.GetGauge() <= MAX_COUPON_COUNT)
                            {
                                bNewGachaItem = true;
                            }
                            else
                            {
                                if (cExistFuncItem.GetGauge() < MAX_COUPON_COUNT)
                                {
                                    v118 = MAX_COUPON_COUNT - (aItemCnt[i] + cExistFuncItem.GetGauge());
                                    bNewGachaItem = true;
                                    break;
                                }

                                if (cExistFuncItem.GetGauge() > MAX_COUPON_COUNT)
                                {
                                    if (CBaseGameNetworkHandler.UseFuncItem(cContext, cExistFuncItem.GetInvenSRL(),
                                        true) == -1)
                                    {
                                        CServerDataManager.UseItem_ExecuteQuery(cContext.tStatInfo.nUserID,
                                            new[] {cExistFuncItem.GetInvenSRL()}, 
                                            new[] {cExistFuncItem.GetGauge() - MAX_COUPON_COUNT}, 1);
                                    }

                                    break;
                                }
                            }
                        }

                        if (!v115)
                            bNewGachaItem = true;
                    }
                    else if (cItemInfo != null && cItemInfo.GetPropertyVal() == IP_MEDICAL_GUN)
                    {
                        bNewGachaItem = true;

                        for (var n = 0; n < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); n++)
                        {
                            var cExistFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, n);
                            if (cExistFuncItem == null ||
                                cExistFuncItem.GetPropertyVal() != IP_MEDICAL_GUN) continue;
                            if (cExistFuncItem.GetItemCode() != cItemInfo.szItemCode) continue;

                            if (aItemCnt[i] + cExistFuncItem.GetGauge() >= MAX_AI_MEDICAL_GUN)
                            {
                                //cExistFuncItem.GetGauge() + aItemCnt[i] - P_SZ.MAX_AI_MEDICAL_GUN;
                                break;
                            }
                        }
                    }
                    else
                    {
                        bNewGachaItem = true;
                    }
                }
                else if (eItemType == ITEM_TYPE.IT_WEAPON)
                {
                    var nExistWeaponCount = 0;
                    var cItemInfo = CItemSystem.GetInstance().GetInfoByID(aItemId[i].szItemID);

                    if (cItemInfo.aPeriodItem[0].wDayPeriod != 0 ||
                        cItemInfo.aPeriodItem[0].wMinutePeriod != 0)
                    {
                        bNewGachaItem = true;
                    }
                    else
                    {
                        for (var n = 0; n < cContext.cInven.GetItemCount(ITEM_TYPE.IT_WEAPON); n++)
                        {
                            var cWeaponItem = (CWeaponItem) cContext.cInven.GetItem(ITEM_TYPE.IT_WEAPON, n);
                            if (cWeaponItem.GetItemCode() == cItemInfo.szItemCode)
                                nExistWeaponCount++;
                        }

                        bNewGachaItem = nExistWeaponCount + 1 <= MAX_SACK_PER_USER;
                    }
                }
                else
                {
                    bNewGachaItem = true;
                }

                if (bNewGachaItem)
                {
                    aPrizeItemCnt[nPrizeCnt] = v118 + aItemCnt[i];
                    aPrizeItemId[nPrizeCnt] = aItemId[i];
                    nPrizeCnt++;
                }
                else
                {
                    aItemCnt[i] = -100;
                }
            }

            var v127 = 0;
            if (bIsStorageFull)
            {
                for (var i = 0; i < MAX_GACHA_GROUP_NUM; i++)
                {
                    if (aItemCnt[i] <= 0 || aItemId[i].szItemID == "-1" || aItemId[i].szItemID == "-2") continue;
                    //var cPrizeItem = CStorageManager.GetCFItemProfileByShopID(tGachaResult.aItemID[i].szItemID);
                    var cPrizeItemInfo = CItemSystem.GetInstance().GetInfoByID(aItemId[i].szItemID);

                    if (cPrizeItemInfo != null && cPrizeItemInfo.GetPropertyVal() == IP_GACHA_COUPON)
                    {
                        v127++;
                        tProtoGachaIdentifyResult.aItemIndex[i] = cPrizeItemInfo.nIndex;
                        tProtoGachaIdentifyResult.aItemID[i] = aItemId[i];
                        tProtoGachaIdentifyResult.aItemCnt[i] = aItemCnt[i];
                    }
                    else
                    {
                        if (CServerDataManager.SetItemStorageMovement(cContext,
                            aItemId[i].szItemID, cFuncItem.GetInfo().szItemCode, 19, out _))
                        {
                            aItemCnt[i] = -200;
                            tProtoGachaIdentifyResult.nTotalStorageCount = cContext.tStatInfo.nStorageItemCount;
                            tProtoGachaIdentifyResult.aItemIndex[i] = cPrizeItemInfo.nIndex;
                            tProtoGachaIdentifyResult.aItemCnt[i] = aItemCnt[i];
                            tProtoGachaIdentifyResult.aItemID[i] = aItemId[i];
                        }

                        if (aItemCnt[i] > 0)
                            v127++;
                    }
                }

                if (bIsStorageFull && v127 == 0)
                    bSendToInven = false;
            }

            if (nPrizeCnt < 1 || !bSendToInven)
                goto LABEL_GACHA_IDENTIFY_END;

            // Format szPrizeList
            var szPrizeList = "";
            var aPrizeIndex = new int[MAX_GACHA_GROUP_NUM];
            for (var i = 0; i < MAX_GACHA_GROUP_NUM; i++) aPrizeIndex[i] = -1;
            var nPrizeIndexCnt = 0;
            var bHasRareItem = false;

            for (var i = 0; i < nPrizeCnt; i++)
            {
                if (!bHasRareItem)
                    bHasRareItem = pcGachaMachine.IsRareItem(aPrizeItemId[i].szItemID);
            }
            
            if (!bUseFreeCoupon)
            {
                if (cContext.tStatInfo.iGachaLucky >= CGachaSystem.GetInstance().GetMaxLuckyGauge())
                {
                    cContext.tStatInfo.iGachaLucky = 0;

                    if (!bHasRareItem)
                    {
                        tProtoGachaIdentifyResult.bExtraReward = true;
                        // CStorageManager.GetNextPlayerSrl(cContext.tStatInfo.lUSN)
                        CGachaSystem.GetInstance().GetExtraReward(ref tProtoGachaIdentifyResult.szExtraItemId);
                        //tProtoGachaIdentifyResult.lExtraItemSrl = cContext.CreateVirtualInvenSrl();

                        // double the item count
                        /*for (var i = 0; i < P_SZ.MAX_GACHA_GROUP_NUM; i++)
                        {
                            if (aPrizeItemCnt[i] == 1)
                                aPrizeItemCnt[i] = 2;
                        }*/
                    }
                }
                else
                {
                    // only add gauge if it is cash spin
                    if (nGachaType == 0)
                    {
                        cContext.tStatInfo.iGachaLucky++;
                    }
                }
            }

            for (var i = 0; i < nPrizeCnt; i++)
            {
                var eGachaWinType = eGACHA_WINTYPE.GACHA_WIN_BLANK;
                if (aPrizeItemId[i].szItemID == "-1")
                    eGachaWinType = eGACHA_WINTYPE.GACHA_WIN_GP;
                else if (aPrizeItemId[i].szItemID == "-2")
                    eGachaWinType = eGACHA_WINTYPE.GACHA_WIN_FP;
                else
                {
                    var cItemInfo = CItemSystem.GetInstance().GetInfoByID(aPrizeItemId[i].szItemID);
                    eGachaWinType = CGachaSystem.GetGachaWinType(cItemInfo);
                }

                if (aItemCnt[i] == -200)
                    eGachaWinType = eGACHA_WINTYPE.GACHA_WIN_STORAGE;

                if (eGachaWinType != eGACHA_WINTYPE.GACHA_WIN_BLANK && 
                    eGachaWinType != eGACHA_WINTYPE.GACHA_WIN_STORAGE)
                {
                    var bIsRareItem = false;
                    if (eGachaWinType != eGACHA_WINTYPE.GACHA_WIN_GP)
                        bIsRareItem = pcGachaMachine.IsRareItem(aPrizeItemId[i].szItemID);

                    if (szPrizeList != "") szPrizeList += "_";

                    var nCnt = aPrizeItemCnt[i];
                    if (tProtoGachaIdentifyResult.bExtraReward)
                    {
                        nCnt = aPrizeItemCnt[i] * 2;
                    }
                    
                    szPrizeList += string.Format(
                        "{0}{1}{2}/{3}", 
                        (int) eGachaWinType, 
                        bIsRareItem ? 'Y' : 'N', 
                        aPrizeItemId[i].szItemID,
                        nCnt);
                }

                aPrizeIndex[nPrizeIndexCnt] = i;
                nPrizeIndexCnt++;
            }

            // Execute StoredProcedure...
            
            // ISRL|I|INT
            // PRIZECNT|I|INT
            // PRIZELIST|I|STR
            // GACHATYPE|I|INT
            // GACHAID|I|INT
            // NICK|I|STR
            // PRIZESRLS|O|STR
            // RNICK|O|STR
            // RESULT|R|INT

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_CONFIRM_GACHA_STORAGE, out var cParser,
                tProtocolGachaIdentify.nInvenSrl, nPrizeCnt, szPrizeList,
                nGachaType, nGachaIndex, CBase64.Encode(cContext.tStatInfo.szCallName),
                cContext.tStatInfo.iGachaLucky, tProtoGachaIdentifyResult.bExtraReward ? 1 : 0,
                tProtoGachaIdentifyResult.szExtraItemId);
            
            if (!bSuccess)
            {
                CServerLog.GetLogger().error(
                    "ReqGachaOpen execute query failed! [PrizeList : {0}]",
                    szPrizeList);
                tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_FAIL;
                goto LABEL_GACHA_IDENTIFY_END;
            }
            
            if (cParser.Result != 1)
            {
                CServerLog.GetLogger().error(
                    "ReqGachaOpen execute query failed [PrizeList : {0}] [nSPErr : {1}]", 
                    szPrizeList, cParser.Result);
                if (cParser.Result == -1)
                {
                    tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_NOT_ENOUGH;
                    goto LABEL_GACHA_IDENTIFY_END;
                }
                    
                tProtoGachaIdentifyResult.eResult = eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_FAIL;
                goto LABEL_GACHA_IDENTIFY_END;
            }

            tProtoGachaIdentifyResult.nLuckyGauge = cContext.tStatInfo.iGachaLucky;
            tProtoGachaIdentifyResult.lExtraItemSrl = cParser.GetLong(5);
            tProtoGachaIdentifyResult.nTotalTempStorageCount = cParser.GetShort(4);
            tProtoGachaIdentifyResult.szStorageSrlStr = cParser.GetString(2);
            var aPrizeSrls = cParser.GetString(1).Split('/');
            var nidx = 0;
            foreach (var szPrizeSrl in aPrizeSrls)
            {
                if (aPrizeIndex[nidx] == -1 || aPrizeIndex[nidx] >= MAX_GACHA_GROUP_NUM)
                {
                    CServerLog.PrintGachaLog("ReqGachaOpen {0},{1},{2},{3},{4},{5},{6}",
                        cContext.tStatInfo.nUserID,
                        nGachaType,
                        nGachaIndex,
                        aPrizeIndex[0], aPrizeIndex[1], aPrizeIndex[2], aPrizeIndex[3]);
                    break;
                }

                if (aPrizeItemId[nidx].szItemID == "-1")
                {
                    tProtoGachaIdentifyResult.aItemIndex[nidx] = -1;
                    tProtoGachaIdentifyResult.aInvenSrl[nidx] = 0;
                    tProtoGachaIdentifyResult.aItemCnt[nidx] = aPrizeItemCnt[nidx];
                    tProtoGachaIdentifyResult.aItemID[nidx].szItemID = "-1";
                    cContext.tStatInfo.nGamePoint += aPrizeItemCnt[nidx];
                    CServerLog.PrintGachaLog(
                        "[USN : {0}][Win Type : WIN_GP][GP : {1}][ItemID :{2}]",
                        cContext.tStatInfo.nUserID, aPrizeItemCnt[nidx],
                        tProtoGachaIdentifyResult.aItemID[nidx].szItemID);
                }
                else if (aPrizeItemId[nidx].szItemID == "-2")
                {
                    tProtoGachaIdentifyResult.aItemIndex[nidx] = -2;
                    tProtoGachaIdentifyResult.aInvenSrl[nidx] = 0;
                    tProtoGachaIdentifyResult.aItemCnt[nidx] = aPrizeItemCnt[nidx];
                    tProtoGachaIdentifyResult.aItemID[nidx].szItemID = "-2";
                    cContext.tStatInfo.nFriendPoint += aPrizeItemCnt[nidx];
                    CServerLog.PrintGachaLog(
                        "[USN : {0}][Win Type : WIN_FP][GP : {1}][ItemID :{2}]",
                        cContext.tStatInfo.nUserID, aPrizeItemCnt[nidx],
                        tProtoGachaIdentifyResult.aItemID[nidx].szItemID);
                }
                else
                {
                    if (pcGachaMachine.IsRareItem(aPrizeItemId[nidx].szItemID))
                    {
                        if (iRareItemGroupId == -1)
                            iRareItemGroupId = nidx;

                        szWinnerNickName = CBase64.Decode(cParser.GetString(3));
                        pcGachaMachine.AddRarePrizeWinner(
                            aPrizeItemId[nidx].szItemID, szWinnerNickName, cContext.tStatInfo.nLevel, false);
                        CGachaSystem.GetInstance().AddRarePrizeWinner(
                            aPrizeItemId[nidx].szItemID, szWinnerNickName, cContext.tStatInfo.nLevel, false);
                    }

                    var cItemInfo = CItemSystem.GetInstance().GetInfoByID(aPrizeItemId[nidx].szItemID);
                    var eGachaWinType = CGachaSystem.GetGachaWinType(cItemInfo);
                    if (cItemInfo != null)
                    {
                        // transfer to gacha storage, not required
                        var lInvenSrl = Convert.ToInt64(szPrizeSrl);
                        if (lInvenSrl > 0)
                        {
                            tProtoGachaIdentifyResult.aItemIndex[nidx] = cItemInfo.nIndex;
                        }

                        //tProtoGachaIdentifyResult.aCurrentGauge[nidx] = cItemInfo.nUseCount;
                        tProtoGachaIdentifyResult.aCurrentGauge[nidx] = 0;
                        tProtoGachaIdentifyResult.aItemID[nidx].szItemID = aPrizeItemId[nidx].szItemID;

                        if (eGachaWinType == eGACHA_WINTYPE.GACHA_WIN_CHARACTER)
                        {
                            tProtoGachaIdentifyResult.aInvenSrl[nidx] = 0;
                            tProtoGachaIdentifyResult.aItemCnt[nidx] = 1;

                            var b1 = CItemSystem.CopyDefaultDressInvenSrl(
                                tProtoGachaIdentifyResult.aItemID[nidx].szItemID,
                                cContext,
                                ref tProtoGachaIdentifyResult.aDefaultDressInvenSrl[nidx].nDefaultDressInvenSrl);
                            var b2 = CItemSystem.CopyDefaultFuncInvenSrl(
                                tProtoGachaIdentifyResult.aItemID[nidx].szItemID,
                                cContext,
                                ref tProtoGachaIdentifyResult.aDefaultFuncInvenSrl[nidx].nDefaultFuncInvenSrl);

                            if (!b1 || !b2)
                            {
                                CServerLog.PrintGachaLog(
                                    "[USN : {0}][WIN_CHARACTER ERROR b1:{0}, b2:{1}][InvenSRL : {2}]",
                                    cContext.tStatInfo.nUserID, b1, b2,
                                    tProtoGachaIdentifyResult.aDefaultFuncInvenSrl[nidx].nDefaultFuncInvenSrl[0]);
                            }
                            
                            CServerLog.PrintGachaLog(
                                "[USN : {0}][Win Type : WIN_CHARACTER][ItemIndex : {1}][ItemID :{2}]",
                                cContext.tStatInfo.nUserID,
                                tProtoGachaIdentifyResult.aItemIndex[nidx],
                                tProtoGachaIdentifyResult.aItemID[nidx].szItemID);
                        }
                        else if (eGachaWinType == eGACHA_WINTYPE.GACHA_WIN_SACK)
                        {
                            tProtoGachaIdentifyResult.aInvenSrl[nidx] = 
                                tProtoGachaIdentifyResult.aItemIndex[nidx] - MAX_ITEM;
                            tProtoGachaIdentifyResult.aItemCnt[nidx] = 1;
                            
                            CServerLog.PrintGachaLog(
                                "[USN : {0}][Win Type : WIN_SACK][ItemIndex : {1}][ItemID :{2}][InvenSRL : {3}]",
                                cContext.tStatInfo.nUserID,
                                tProtoGachaIdentifyResult.aItemIndex[nidx],
                                tProtoGachaIdentifyResult.aItemID[nidx].szItemID,
                                tProtoGachaIdentifyResult.aInvenSrl[nidx]);
                        }
                        else
                        {
                            if (lInvenSrl > 0)
                            {
                                tProtoGachaIdentifyResult.aInvenSrl[nidx] = lInvenSrl;
                            }
                            tProtoGachaIdentifyResult.aItemCnt[nidx] = aPrizeItemCnt[nidx];
                            
                            CServerLog.PrintGachaLog(
                                "[USN : {0}][Win Type : WIN_ITEM][ItemIndex : {1}][ItemID :{2}][InvenSRL : {3}]",
                                cContext.tStatInfo.nUserID,
                                tProtoGachaIdentifyResult.aItemIndex[nidx],
                                tProtoGachaIdentifyResult.aItemID[nidx].szItemID,
                                tProtoGachaIdentifyResult.aInvenSrl[nidx]);
                        }

                        if (lInvenSrl > 0)
                        {
                            for (var i = 0; i < tProtoGachaIdentifyResult.aItemCnt[nidx]; i++)
                            {
                                cContext.cInven.BuyItem(
                                    tProtoGachaIdentifyResult.aItemID[nidx].szItemID,
                                    tProtoGachaIdentifyResult.aInvenSrl[nidx],
                                    tProtoGachaIdentifyResult.aDefaultDressInvenSrl[nidx].nDefaultDressInvenSrl,
                                    tProtoGachaIdentifyResult.aDefaultFuncInvenSrl[nidx].nDefaultFuncInvenSrl,
                                    tProtoGachaIdentifyResult.aItemIndex[nidx],
                                    0,
                                    false);
                            }
                        }

                        /*for (var i = 0; i < tProtoGachaIdentifyResult.aItemCnt[nidx]; i++)
                        {
                            if (aItemCnt[nidx] == -200) continue;

                            cContext.cInven.BuyItem(
                                tProtoGachaIdentifyResult.aItemID[nidx].szItemID,
                                tProtoGachaIdentifyResult.aInvenSrl[nidx],
                                tProtoGachaIdentifyResult.aDefaultDressInvenSrl[nidx],
                                tProtoGachaIdentifyResult.aDefaultFuncInvenSrl[nidx],
                                tProtoGachaIdentifyResult.aItemIndex[nidx],
                                0,
                                false);

                            if (cItemInfo.eItemType == ITEM_TYPE.IT_FUNC)
                            {
                                var cPrizeFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC,
                                    tProtoGachaIdentifyResult.aInvenSrl[nidx]);

                                if (cPrizeFuncItem != null)
                                {
                                    if (cPrizeFuncItem.GetPropertyVal() == P_SZ.ITEM_PROPERTY_WAVE_CARD ||
                                        cPrizeFuncItem.GetPropertyVal() == P_SZ.ITEM_PROPERTY_WAVE_RUBY ||
                                        cPrizeFuncItem.GetPropertyVal() == P_SZ.ITEM_PROPERTY_WAVE_ENCHANT_STABILISER ||
                                        cPrizeFuncItem.GetPropertyVal() == P_SZ.ITEM_PROPERTY_JEWELLRY_COLLECT_TICKET)
                                    {
                                        cFuncItem.SetUseOn(true);
                                        CBaseGameNetworkHandler.SetFuncItemUseOn(cContext, cFuncItem.m_nInvenIndex,
                                            false);
                                    }
                                    else
                                    {
                                        // extra validation
                                        CBaseGameNetworkHandler.SetFuncItemUseOn(cContext, cFuncItem.m_nInvenIndex,
                                            true);
                                    }
                                    
                                    if (cPrizeFuncItem.GetPropertyVal() == P_SZ.ITEM_PROPERTY_NAMECARD)
                                    {
                                        cContext.tStatInfo.m_nNameCardIndex1 = 0;
                                        cContext.tStatInfo.m_nNameCardIndex2 = cPrizeFuncItem.GetExtraVal();
                                        cContext.tStatInfo.szNameCardItemCode = cPrizeFuncItem.GetItemCode();
                                    }
                                }
                            }
                        }*/
                    }
                }
                
                nidx++;
            }
            
            if (nidx < nPrizeCnt)
                CServerLog.PrintGachaLog("[nidx {0}]", nidx);

            if (tProtoGachaIdentifyResult.bExtraReward &&
                !string.IsNullOrEmpty(tProtoGachaIdentifyResult.szExtraItemId) &&
                tProtoGachaIdentifyResult.lExtraItemSrl > 0)
            {
                cContext.cInven.BuyItem(
                    tProtoGachaIdentifyResult.szExtraItemId,
                    tProtoGachaIdentifyResult.lExtraItemSrl,
                    null,
                    null,
                    -1,
                    0,
                    false);
            }

            LABEL_GACHA_IDENTIFY_END:
            if (tProtoGachaIdentifyResult.eResult == eGACHA_IDENTIFY_RESULT.GACHA_IDENTIFY_SUCCESS)
            {
                if (bUseFreeCoupon)
                    CBaseGameNetworkHandler.UseFuncItem(cContext, nFreeCouponInvenSrl, !bSendToInven);
                else
                    CBaseGameNetworkHandler.UseFuncItem(cContext, tProtocolGachaIdentify.nInvenSrl, !bSendToInven);
            }
            
            //CItemManager.UseFunctionItem(cContext.tStatInfo.lUSN, tProtocolGachaIdentify.nInvenSrl, cContext);

            for (var i = 0; i < MAX_GACHA_GROUP_NUM; i++)
            {
                if (bSendToInven)
                {
                    if (aItemCnt[i] == -100)
                    {
                        tProtoGachaIdentifyResult.aItemCnt[nPrizeCnt] = aItemCnt[i];
                        tProtoGachaIdentifyResult.aItemID[nPrizeCnt] = aItemId[i];
                        nPrizeCnt++;
                        
                        CServerLog.PrintGachaLog("[USN : {0}][ABLANK][ItemID :{1}]", 
                            cContext.tStatInfo.nUserID, aItemId[i].szItemID);
                    }

                    if (aItemCnt[i] == -200)
                    {
                        tProtoGachaIdentifyResult.aItemCnt[i] = aItemCnt[i];
                        tProtoGachaIdentifyResult.aItemID[i] = aItemId[i];
                    }
                }
                else
                {
                    tProtoGachaIdentifyResult.aItemCnt[i] = aItemCnt[i];
                    tProtoGachaIdentifyResult.aItemID[i] = aItemId[i];
                    
                    if (tProtoGachaIdentifyResult.aItemCnt[i] != 0) 
                        nSendToInvenCount++;
                }
            }

            if (bSendToInven)
                tProtoGachaIdentifyResult.nCount = nPrizeCnt;
            else
                tProtoGachaIdentifyResult.nCount = nSendToInvenCount;

            CServerLog.PrintGachaLog(
                "[USN : {0}][WinCount:{1}][ItemID :{2},{3},{4},{5}]",
                cContext.tStatInfo.nUserID, tProtoGachaIdentifyResult.nCount,
                tProtoGachaIdentifyResult.aItemID[0].szItemID, 
                tProtoGachaIdentifyResult.aItemID[1].szItemID, 
                tProtoGachaIdentifyResult.aItemID[2].szItemID,
                tProtoGachaIdentifyResult.aItemID[3].szItemID);
            
            cPacket.CopyToUserDataArea(tProtoGachaIdentifyResult);
            CServer.SendMessage(cContext, cPacket);
            
            if (szWinnerNickName != null && pcGachaMachine != null &&
                iRareItemGroupId >= 0 && iRareItemGroupId <= MAX_GACHA_GROUP_NUM)
            {
                cContext.tStatInfo.iGachaLucky = 0;
                
                var tWinner = new PROTO_GACHA_WINNER_NTY();
                NativeUtil.strncpy(
                    ref tWinner.stWinnerInfo.szWinnerNickname,
                    szWinnerNickName,
                    SF_MAX_CHARACTER_NAME_LENGTH);
                tWinner.stWinnerInfo.szRareItemID = tProtoGachaIdentifyResult.aItemID[iRareItemGroupId].szItemID;
                tWinner.stWinnerInfo.iLevel = cContext.tStatInfo.nLevel;
                
                var cSirPacket = new CSirPacket();
                cSirPacket.SetFirstClass(LMS_PK.PROTOCOL_LOGIN_MGMT);
                cSirPacket.SetSecondClass(LMS_PK.PROTOCOL_MGMT_GACHA_WINNER_NTY);
                cSirPacket.CopyToUserDataArea(tWinner);
                CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
            }
        }
    
        private static void ReqPrizeWinnerList(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_WINNERLIST_REQ tRequest = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRequest) );

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_GACHA_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GACHA_WINNERLIST_RES);

            if (tRequest.nGachaType == -1 && tRequest.nGachaID == -1)
            {
                var tWinnerList = CGachaSystem.GetInstance().GetWinnerList();
                cPacket.CopyToUserDataArea(tWinnerList, tWinnerList.GetSize());
            }
            else
            {
                var pcGachaMachine = CGachaSystem.GetInstance().GetGachaMachine(tRequest.nGachaType, tRequest.nGachaID);
                if (pcGachaMachine != null)
                {
                    var tWinnerList = pcGachaMachine.GetWinnerList();
                    cPacket.CopyToUserDataArea(tWinnerList, tWinnerList.GetSize());
                }
                else
                {
                    var tWinnerList = new PROTO_GACHA_WINNERLIST_RES();
                    cPacket.CopyToUserDataArea(tWinnerList);
                
                    CServerLog.GetLogger().error("GetWinnerList == NULL");
                }
            }

            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void ReqDisplayList(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GACHA_DISPLAY_LIST_RESULT);
            
            var nCurrSendCnt = 1;
            var nGachaMachineCount = CGachaSystem.GetInstance().GetGachaMachineCount();

            for (var i = 0; i < MAX_GACHA_TYPE_NUM; i++)
            {
                var pcGachaMachines = CGachaSystem.GetInstance().GetGachaMachines(i);

                foreach (var pcGachaMachine in pcGachaMachines)
                {
                    if (pcGachaMachine != null)
                    {
                        var tList = pcGachaMachine.GetDisplayList();
                        tList.nCurrGachaMachineCount = nCurrSendCnt;
                        tList.nTotalGachaMachineCount = nGachaMachineCount;
                        tList.nLimitFlag = -1;
                        tList.nLimitTiming = -1;
                        tList.bySale = 1;
                        
                        cPacket.CopyToUserDataArea(tList, tList.GetSize());
                        CServer.SendMessage(cContext, cPacket);
                    }

                    nCurrSendCnt++;
                }
            }

            if (nCurrSendCnt < nGachaMachineCount)
            {
                CServerLog.GetLogger().error(
                    "nCurrSendCnt : {0} <  CGachaSystem::GetInstance()->GetGachaMachineCount() : {1}",
                    nCurrSendCnt, nGachaMachineCount);
            }

            CGachaSystem.GetInstance().SendGachaSystemInfo(cContext);
            CGachaEvent.GetInstance().SendGachaEventItemInfo(cContext);
        }
        
        private static void ReqCouponList(CMMUserContext cContext, CPacket cPacket)
        {
            var pcGachaCoupon = CGachaSystem.GetInstance().GetDisplayCouponList();

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GACHA_COUPON_LIST_RESULT);
            
            if (pcGachaCoupon != null)
            {
                cPacket.CopyToUserDataArea(
                    pcGachaCoupon.m_tGachaCouponList,
                    pcGachaCoupon.m_tGachaCouponList.GetSize());
            }
            else
            {
                var tGachaCouponListResult = new PROTO_GACHA_COUPON_LIST_RESULT();
                cPacket.CopyToUserDataArea(tGachaCouponListResult);
                CServerLog.GetLogger().error("GetDisplayCouponList == NULL");
            }
            
            CServer.SendMessage(cContext, cPacket);
        }

        private static void ReqUseCoupon(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_USE_COUPON tUseCoupon = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tUseCoupon) );
            
            var tResult = new PROTO_GACHA_USE_COUPON_RESULT();
            tResult.eResult = eGACHA_USE_COUPON.GACHA_USE_COUPON_FAIL;

            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, tUseCoupon.nInvenSrl);
            var pcGachaCoupon = CGachaSystem.GetInstance().GetDisplayCouponList();
            
            if (cFuncItem == null || pcGachaCoupon == null || 
                cFuncItem.GetPropertyVal() != IP_GACHA_COUPON)
            {
                goto SEND_RESULT;
            }
            
            var nUseCount = 0;
            tResult.eResult = pcGachaCoupon.UseCoupon(
                tUseCoupon.nCouponID, tUseCoupon.szItemID, cFuncItem.GetGauge(), ref nUseCount);

            if (tResult.eResult != eGACHA_USE_COUPON.GACHA_USE_COUPON_SUCCESS)
            {
                goto SEND_RESULT;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USE_COUPON, out var cParser,
                tUseCoupon.nInvenSrl, tUseCoupon.szItemID);
            if (!bSuccess)
            {
                tResult.eResult = eGACHA_USE_COUPON.GACHA_USE_COUPON_FAIL;
                goto SEND_RESULT;
            }

            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tUseCoupon.szItemID);

            if (cItemInfo == null)
            {
                goto SEND_RESULT;
            }

            if (cParser.Result < 0)
            {
                if (cParser.Result >= -3 && cParser.Result <= -2)
                {
                    tResult.eResult = eGACHA_USE_COUPON.GACHA_USE_COUPON_FAIL;
                }
                else if (cParser.Result == -1)
                {
                    tResult.eResult = eGACHA_USE_COUPON.GACHA_USE_COUPON_NOITEM;
                }
                else
                {
                    tResult.eResult = eGACHA_USE_COUPON.GACHA_USE_COUPON_FAIL;
                }
                
                goto SEND_RESULT;
            }
            
            tResult.szItemID = tUseCoupon.szItemID;
            tResult.nItemIndex = cItemInfo.nIndex;

            if (cItemInfo.eType == ITEM_TYPE.IT_CHAR)
            {
                tResult.nInvenSrl = 0;
                var b1 = CItemSystem.CopyDefaultDressInvenSrl(tResult.szItemID, cContext,
                    ref tResult.aDefaultDressInvenSrl);
                var b2 = CItemSystem.CopyDefaultFuncInvenSrl(tResult.szItemID, cContext,
                    ref tResult.aDefaultFuncInvenSrl);
                if (!b1 || !b2)
                    tResult.eResult = eGACHA_USE_COUPON.GACHA_USE_COUPON_FAIL;
            }
            else
            {
                tResult.nInvenSrl = cParser.Result;
            }

            cContext.cInven.BuyItem(
                tResult.szItemID, 
                tResult.nInvenSrl,
                tResult.aDefaultDressInvenSrl,
                tResult.aDefaultFuncInvenSrl,
                tResult.nItemIndex, 
                0, 
                false);

            tResult.eResult = eGACHA_USE_COUPON.GACHA_USE_COUPON_SUCCESS;
            CServerLog.GetLogger().info(
                "[USN : {0}][GACHA_USE_COUPON_SUCCESS][ItemID : {1}][InvenSRL : {2}][ItemIndex : {3}]",
                cContext.tStatInfo.nUserID, tResult.szItemID, cParser.Result, tResult.nItemIndex);
            cFuncItem.UseItem(ref nUseCount);

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GACHA_USE_COUPON_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);

            if (tResult.eResult == eGACHA_USE_COUPON.GACHA_USE_COUPON_NOITEM)
            {
                CServerLog.GetLogger().error("[USN : {0}][GACHA_USE_COUPON_NOITEM]", cContext.tStatInfo.nUserID);
            }
            else if (tResult.eResult == eGACHA_USE_COUPON.GACHA_USE_COUPON_NOT_ENOUGH)
            {
                CServerLog.GetLogger().error("[USN : {0}][GACHA_USE_COUPON_NOT_ENOUGH]", cContext.tStatInfo.nUserID);
            }
        }

        private static void ReqWeaponPartsUnion(CMMUserContext cContext, CPacket cPacket)
        {
            CItemInfo cItemInfo;
            
            PROTO_GACHA_USE_WEAPON_PART tProtoGachaUseWeaponPart = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoGachaUseWeaponPart) );
            
            var tProtoGachaUSeWeaponPartRet = new PROTO_GACHA_USE_WEAPON_PART_RESULT();
            var aPartsUse = new bool[(int) eGACHA_WEAPON_PART.MAX_WEAPON_PART];
            var aPartsId = new string[(int) eGACHA_WEAPON_PART.MAX_WEAPON_PART];
            
            tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_SUCCESS;

            for (var i = 0; i < (int) eGACHA_WEAPON_PART.MAX_WEAPON_PART; i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, 
                    tProtoGachaUseWeaponPart.nInvenSrl[i]);
                aPartsUse[i] = false;
                
                if (cFuncItem == null || cFuncItem.GetPropertyVal() != IP_WEAPON_PARTS) continue;

                switch (cFuncItem.GetExtraVal())
                {
                    case (int) eGACHA_WEAPON_PART.WEAPON_PART_BODY:
                    {
                        if (cFuncItem.GetGauge() <= 0) break;
                        
                        aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY] = true;
                        if (tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY] < 0) break;
                        
                        cItemInfo = CItemSystem.GetInstance().GetItemInfo(
                            tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY]);
                        if (cItemInfo.szItemCode == cFuncItem.GetItemCode())
                        {
                            aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY] = cItemInfo.szCharItemId;
                        }
                        
                        break;
                    }
                    case (int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE:
                    {
                        if (cFuncItem.GetGauge() <= 0) break;
                        
                        aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE] = true;
                        if (tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE] < 0) break;
                        
                        cItemInfo = CItemSystem.GetInstance().GetItemInfo(
                            tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE]);
                        if (cItemInfo.szItemCode == cFuncItem.GetItemCode())
                        {
                            aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE] = cItemInfo.szCharItemId;
                        }
                        
                        break;
                    }
                    case (int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE:
                    {
                        if (cFuncItem.GetGauge() <= 0) break;
                        
                        aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE] = true;
                        if (tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE] < 0) break;
                        
                        cItemInfo = CItemSystem.GetInstance().GetItemInfo(
                            tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE]);
                        if (cItemInfo.szItemCode == cFuncItem.GetItemCode())
                        {
                            aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE] = cItemInfo.szCharItemId;
                        }
                        
                        break;
                    }
                    case (int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL:
                    {
                        if (cFuncItem.GetGauge() <= 0) break;
                        
                        aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL] = true;
                        if (tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL] < 0) break;
                        
                        cItemInfo = CItemSystem.GetInstance().GetItemInfo(
                            tProtoGachaUseWeaponPart.aItemIndex[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL]);
                        if (cItemInfo.szItemCode == cFuncItem.GetItemCode())
                        {
                            aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL] = cItemInfo.szCharItemId;
                        }
                        
                        break;
                    }
                }
            }

            if (!aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY] ||
                !aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE] ||
                !aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE] ||
                !aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL])
            {
                if (aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY] ||
                    aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE] ||
                    aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE] ||
                    aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL])
                {
                    if (!aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY])
                        tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_NO_WEAPON_PART_BODY;
                    if (!aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE])
                        tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_NO_WEAPON_PART_HANDLE;
                    if (!aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE])
                        tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_NO_WEAPON_PART_BUTTPLATE;
                    if (!aPartsUse[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL])
                        tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_NO_WEAPON_PART_GUNBARREL;
                }
                else
                {
                    tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_NO_WEAPON_PART_ALL;
                    CServerLog.PrintGachaLog("[USN : {0}][GACHA_NO_WEAPON_PART_ALL]", cContext.tStatInfo.nUserID);
                }
                goto SEND_RESULT;
            }

            var bValidParts = true;

            for (var i = 0; i < (int) eGACHA_WEAPON_PART.MAX_WEAPON_PART; i++)
            {
                if (string.IsNullOrEmpty(aPartsId[i]) || aPartsId[i] == "-" ||
                    aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY] != aPartsId[i])
                {
                    bValidParts = false;
                    break;
                }
            }

            if (!bValidParts)
            {
                tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_FAIL;
                CServerLog.PrintGachaLog("[USN : {0}][GACHA_USE_WEAPON_PART_FAIL(NO SET)]", cContext.tStatInfo.nUserID);
                goto SEND_RESULT;
            }

            cItemInfo = CItemSystem.GetInstance().GetInfoByID(aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY]);
            if (cItemInfo == null)
            {
                tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_NOITEM;
                CServerLog.PrintGachaLog("[USN : {0}][GACHA_USE_WEAPON_PART_NOITEM]", cContext.tStatInfo.nUserID);
                goto SEND_RESULT;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_CHANGE_PARTS, out var cParser,
                tProtoGachaUseWeaponPart.nInvenSrl[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY],
                tProtoGachaUseWeaponPart.nInvenSrl[(int) eGACHA_WEAPON_PART.WEAPON_PART_HANDLE],
                tProtoGachaUseWeaponPart.nInvenSrl[(int) eGACHA_WEAPON_PART.WEAPON_PART_BUTTPLATE],
                tProtoGachaUseWeaponPart.nInvenSrl[(int) eGACHA_WEAPON_PART.WEAPON_PART_GUNBARREL],
                aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY]);
            
            if (!bSuccess)
            {
                tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_FAIL;
                CServerLog.PrintGachaLog("[GachaHandler::ReqWeaponPartsUnion][ExecuteQuery Failed]");
                goto SEND_RESULT;
            }

            if (cParser.Result < 0)
            {
                tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_FAIL;
                CServerLog.PrintGachaLog(
                    "[GachaHandler::ReqWeaponPartsUnion][ExecuteQuery Failed][nSPErr : {0}]",
                    cParser.Result);
                
                if ( cParser.Result == -1 )
                {
                    tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_NOITEM;
                }
                else if ( cParser.Result >= -3 && cParser.Result <= -2 )
                {
                    tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_FAIL;
                }
                else
                {
                    tProtoGachaUSeWeaponPartRet.eResult = eGACHA_USE_WEAPON_PART.GACHA_USE_WEAPON_PART_FAIL;
                }
                
                goto SEND_RESULT;
            }

            var lInvenSrl = cParser.Result;
            var nItemIndex = cItemInfo.nIndex;
            var szItemId = aPartsId[(int) eGACHA_WEAPON_PART.WEAPON_PART_BODY];
            cContext.cInven.BuyItem(szItemId, lInvenSrl, null, null, nItemIndex, 0, false);
            
            CServerLog.PrintGachaLog(
                "[USN : {0}][GACHA_USE_WEAPON_PART_SUCCESS][InvenSRL : {1}][ItemIndex : {2}][ItemID : {3}]",
                cContext.tStatInfo.nUserID, lInvenSrl, nItemIndex, szItemId);
            
            var nUseCount = 1;
            for (var i = 0; i < (int) eGACHA_WEAPON_PART.MAX_WEAPON_PART; i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, 
                    tProtoGachaUseWeaponPart.nInvenSrl[i]);
                //if (cFuncItem == null) continue;
                
                cFuncItem.UseItem(ref nUseCount);
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GACHA_USE_WEAPON_PART_RESULT);
            cPacket.CopyToUserDataArea(tProtoGachaUSeWeaponPartRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void ReqCouponExtend(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_COUPON_EXTEND tReqCouponExtend = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReqCouponExtend) );
            
            var tProtoCouponExtendResult = new PROTO_GACHA_COUPON_EXTEND_RESULT();

            tProtoCouponExtendResult.eResult = CGachaSystem.GetInstance().ExtendCouponCount(cContext);
            if (tProtoCouponExtendResult.eResult == PROTO_GACHA_COUPON_EXTEND_RESULT.RESULT.SUCCESS)
            {
                tProtoCouponExtendResult.nMileagePoint = cContext.tStatInfo.nMileagePoint;
                tProtoCouponExtendResult.nNewCount = cContext.tStatInfo.iGachaMaxCouponCnt;
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_GACHA_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GACHA_COUPON_EXTEND_RES);
            cPacket.CopyToUserDataArea(tProtoCouponExtendResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void ReqGachaStorage(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_STORAGE_REQUEST tReqGachaStorage = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReqGachaStorage) );
            
            var tProtoGachaStorageResult = new PROTO_GACHA_STORAGE_RESULT();
            tProtoGachaStorageResult.wCount = 0;
            tProtoGachaStorageResult.aItems = new PROTO_GACHA_STORAGE_ITEM[MAX_GACHA_STORAGE_LIST_NUM];

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_GACHA_SECOND);
            
            cPacket.SetThirdClass(PROTOCOL_GACHA_STORAGE_ITEM_LIST_RES_START);
            cPacket.CopyToUserDataArea(null);
            CServer.SendMessage(cContext, cPacket);

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_USER_GACHA_STORAGE, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
                goto SEND_RESULT_END;
            
            var nTimeNow = NativeUtil.GetTimestamp();
            var dtNow = DateTime.Now;

            while (cParser.Peek())
            {
                tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].nStorageSrl = cParser.GetLong(1);
                tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].szItemCode = cParser.GetString(2);
                tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].szItemID = cParser.GetString(3);
                tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].nRegTime = cParser.GetInt(4);

                var nExpireTime = cParser.GetInt(5);
                if (nExpireTime == -1)
                {
                    tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].nRemainTime = -1;
                }
                else
                {
                    var nRemainTime = nExpireTime - nTimeNow;
                    tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].nRemainTime = nRemainTime;
                }

                tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].nHotFlag = cParser.GetByte(6);
                tProtoGachaStorageResult.aItems[tProtoGachaStorageResult.wCount].sMarkType = cParser.GetShort(7);

                tProtoGachaStorageResult.wCount++;
                
                if (tProtoGachaStorageResult.wCount >= MAX_GACHA_STORAGE_LIST_NUM)
                {
                    cPacket.SetThirdClass(PROTOCOL_GACHA_STORAGE_ITEM_LIST_RES);
                    cPacket.CopyToUserDataArea(tProtoGachaStorageResult);
                    CServer.SendMessage(cContext, cPacket);
                    tProtoGachaStorageResult.wCount = 0;
                }
            }
            
            if (tProtoGachaStorageResult.wCount > 0)
            {
                cPacket.SetThirdClass(PROTOCOL_GACHA_STORAGE_ITEM_LIST_RES);
                cPacket.CopyToUserDataArea(tProtoGachaStorageResult);
                CServer.SendMessage(cContext, cPacket);
            }

            SEND_RESULT_END:
            cPacket.SetThirdClass(PROTOCOL_GACHA_STORAGE_ITEM_LIST_RES_END);
            cPacket.CopyToUserDataArea(null);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void ReqGachaTransferItem(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_STORAGE_TRANSFER_ITEM tReqGachaTransferItem = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReqGachaTransferItem) );
            
            var tTransferResult = new PROTO_GACHA_STORAGE_TRANSFER_ITEM_RESULT();

            if (tReqGachaTransferItem.wCount > MAX_GACHA_TRANSFER_ITEM_COUNT)
                tReqGachaTransferItem.wCount = MAX_GACHA_TRANSFER_ITEM_COUNT;

            tTransferResult.wCount = tReqGachaTransferItem.wCount;
            tTransferResult.aResult = new eGACHA_TRANSFER_ITEM_RESULT[MAX_GACHA_TRANSFER_ITEM_COUNT];
            tTransferResult.aTransferItems = new ST_REWARD_ITEM_INFO[MAX_GACHA_TRANSFER_ITEM_COUNT];
            tTransferResult.wMaxCount = MAX_GACHA_TRANSFER_ITEM_COUNT;

            for (var i = 0; i < tReqGachaTransferItem.wCount; i++)
            {
                var szItemID = tReqGachaTransferItem.aTransferItems[i].szItemID;
                
                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemID);
                if (cItemInfo == null)
                {
                    CServerLog.PrintGachaLog(
                        "transfer item fail [usn: {0}]", 
                        cContext.tStatInfo.nUserID);
                    tTransferResult.aResult[i] = eGACHA_TRANSFER_ITEM_RESULT.GACHA_TRANSFER_ITEM_FAIL;
                    continue;
                }
                
                tTransferResult.aResult[i] = eGACHA_TRANSFER_ITEM_RESULT.GACHA_TRANSFER_ITEM_SUCCESS;

                var bSuccess = CServerDataManager.ExecuteGameSP(
                    STORE_GACHA_STORAGE_ITEM_TRANSFER, out var cParser,
                    tReqGachaTransferItem.aTransferItems[i].lStorageSRL);

                if (!bSuccess)
                {
                    tTransferResult.aResult[i] = eGACHA_TRANSFER_ITEM_RESULT.GACHA_TRANSFER_ITEM_FAIL;
                    continue;
                }
                
                if (cParser.IsResultError())
                {
                    CServerLog.PrintGachaLog(
                        "transfer item fail [usn: {0}] [nDBErr: {1}]", 
                        cContext.tStatInfo.nUserID, cParser.Result);
                    tTransferResult.aResult[i] = eGACHA_TRANSFER_ITEM_RESULT.GACHA_TRANSFER_ITEM_FAIL;
                    continue;
                }

                tTransferResult.aTransferItems[i].eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_ITEM;
                tTransferResult.aTransferItems[i].nItemIndex = cItemInfo.nIndex;
                tTransferResult.aTransferItems[i].szItemID = szItemID;

                if (cItemInfo.eType == ITEM_TYPE.IT_CHAR)
                {
                    tTransferResult.aTransferItems[i].nInvenSrl = 0;
                    
                    var b1 = CItemSystem.CopyDefaultDressInvenSrl(szItemID, cContext, ref tTransferResult.aTransferItems[i].nDefaultDressInvenSrl);
                    var b2 = CItemSystem.CopyDefaultFuncInvenSrl(szItemID, cContext, ref tTransferResult.aTransferItems[i].nDefaultFuncInvenSrl);

                    if (!b1 || !b2)
                    {
                        tTransferResult.aResult[i] = eGACHA_TRANSFER_ITEM_RESULT.GACHA_TRANSFER_ITEM_FAIL;
                        continue;
                    }
                }
                else
                {
                    tTransferResult.aTransferItems[i].nInvenSrl = cParser.Result;
                }

                cContext.cInven.BuyItem(
                    tTransferResult.aTransferItems[i].szItemID, 
                    tTransferResult.aTransferItems[i].nInvenSrl,
                    tTransferResult.aTransferItems[i].nDefaultDressInvenSrl,
                    tTransferResult.aTransferItems[i].nDefaultFuncInvenSrl,
                    tTransferResult.aTransferItems[i].nItemIndex, 
                    0, 
                    false);
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_GACHA_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GACHA_TRANSFER_ITEM_RESULT);
            cPacket.CopyToUserDataArea(tTransferResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void ReqGachaDismantle(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_DISMANTLE tReqDismantle = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReqDismantle) );
            
            var tDismantleResult = new PROTO_GACHA_DISMANTLE_RESULT();

            if (CItemSystem.GetInstance().m_cGachaCouponItemInfo == null)
            {
                tDismantleResult.eResult = PROTO_GACHA_DISMANTLE_RESULT.RESULT.UNKNOWN_ERROR;
                goto SEND_RESULT;
            }

            if (tReqDismantle.wCount > MAX_GACHA_DISMANTLE_COUNT)
            {
                tDismantleResult.eResult = PROTO_GACHA_DISMANTLE_RESULT.RESULT.UNKNOWN_ERROR;
                goto SEND_RESULT;
            }
            
            tDismantleResult.wCount = tReqDismantle.wCount;
            tDismantleResult.wCouponCount = 0;
            tDismantleResult.tRewardItem = new ST_REWARD_ITEM_INFO();
            tDismantleResult.wStorageCount = 0;

            var szItemList = "";
            for (var i = 0; i < tReqDismantle.wCount; i++)
            {
                if (szItemList != "") szItemList += "_";
                szItemList += string.Format(
                    "{0}/{1}", 
                    tReqDismantle.aItems[i].lStorageSRL, 
                    tReqDismantle.aItems[i].szItemCode);
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_GACHA_DISMANTLE, out var cParser,
                cContext.tStatInfo.nUserID,
                CItemSystem.GetInstance().m_cGachaCouponItemInfo.szItemId,
                tReqDismantle.wCount,
                szItemList,
                tReqDismantle.bOverlapped ? 1 : 0);

            if (!bSuccess)
            {
                CServerLog.PrintGachaLog(
                    "dismantle item DB_FAIL [usn: {0}]", 
                    cContext.tStatInfo.nUserID);
                tDismantleResult.eResult = PROTO_GACHA_DISMANTLE_RESULT.RESULT.DB_FAIL;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result <= -100)
                {
                    CServerLog.PrintGachaLog(
                        "dismantle item SOME_FAIL [usn: {0}] [nDBErr: {1}]", 
                        cContext.tStatInfo.nUserID, cParser.Result);
                    tDismantleResult.eResult = PROTO_GACHA_DISMANTLE_RESULT.RESULT.SOME_FAIL;
                    goto SEND_RESULT;
                }

                CServerLog.PrintGachaLog(
                    "dismantle item DB_FAIL [usn: {0}] [nDBErr: {1}]", 
                    cContext.tStatInfo.nUserID, cParser.Result);
                tDismantleResult.eResult = PROTO_GACHA_DISMANTLE_RESULT.RESULT.DB_FAIL;
                goto SEND_RESULT;
            }

            tDismantleResult.wCouponCount = cParser.GetShort(1);
            tDismantleResult.wStorageCount = cParser.GetShort(2);
            
            tDismantleResult.tRewardItem.eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_ITEM;
            tDismantleResult.tRewardItem.nInvenSrl = cParser.Result;

            GiveCoupon(cContext, 
                CItemSystem.GetInstance().m_cGachaCouponItemInfo.szItemId, 
                tDismantleResult.tRewardItem.nInvenSrl, 
                tDismantleResult.wCouponCount);

            var cCouponItem = GetCouponItemInInven(cContext);
            if (cCouponItem != null)
            {
                tDismantleResult.tRewardItem.szItemID = cCouponItem.GetItemID();
                tDismantleResult.tRewardItem.nItemIndex = cCouponItem.GetIndex();
                tDismantleResult.tRewardItem.nItemCnt = cCouponItem.GetGauge();
            }

            tDismantleResult.eResult = PROTO_GACHA_DISMANTLE_RESULT.RESULT.SUCCESS;

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_GACHA_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GACHA_DISMANTLE_RESULT);
            cPacket.CopyToUserDataArea(tDismantleResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static CFuncItem GetCouponItemInInven(CMMUserContext cContext)
        {
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);

                if (cFuncItem.GetPropertyVal() == IP_GACHA_COUPON)
                    return cFuncItem;
            }

            return null;
        }
        
        private static void AddCouponItemCount(CMMUserContext cContext, int nCount)
        {
            var cCouponItem = GetCouponItemInInven(cContext);
            if (cCouponItem != null)
            {
                var nNewGauge = cCouponItem.GetGauge() + nCount;
                if (nNewGauge < 0) nNewGauge = 0;
                cCouponItem.SetGauge(nNewGauge);
            }
        }

        private static void GiveCoupon(CMMUserContext cContext, string szItemID, long nInvenSrl, int nCount)
        {
            if (GetCouponItemInInven(cContext) == null)
            {
                cContext.cInven.BuyItem(szItemID, nInvenSrl, null, null, -1, 0, false);
                nCount--;
            }

            AddCouponItemCount(cContext, nCount);
        }

        private static void ReqGachaUserInfo(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_USER_INFO_REQ tReqGachaUserInfo = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReqGachaUserInfo) );
            
            var tGachaUserInfoResult = new PROTO_GACHA_USER_INFO_RES();

            var nTimeNow = NativeUtil.GetTimestamp();
            tGachaUserInfoResult.nLuckyGauge = cContext.tStatInfo.iGachaLucky;
            tGachaUserInfoResult.nFreeBuyCooldown = cContext.tStatInfo.iFreeBuyCooldown - nTimeNow;
            tGachaUserInfoResult.nDiscountCooldown = cContext.tStatInfo.iDiscountCooldown - nTimeNow;

            if (tGachaUserInfoResult.nFreeBuyCooldown < 0) tGachaUserInfoResult.nFreeBuyCooldown = 0;
            if (tGachaUserInfoResult.nDiscountCooldown < 0) tGachaUserInfoResult.nDiscountCooldown = 0;
            
            tGachaUserInfoResult.wMaxCouponCount = cContext.tStatInfo.iGachaMaxCouponCnt;
            tGachaUserInfoResult.wCouponCount = cContext.tStatInfo.iGachaCouponCnt;
            
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_GACHA_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GACHA_USER_INFO_RES);
            cPacket.CopyToUserDataArea(tGachaUserInfoResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnGachaMPGrowthReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GACHA_MP_GROWTH_REQ tReqGachaMPGrowth = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReqGachaMPGrowth) );
            
            var tGachaMPGrowthRet = new PROTO_GACHA_MP_GROWTH_RES();

            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, tReqGachaMPGrowth.nInvenSRL);
            if (cFuncItem == null)
            {
                tGachaMPGrowthRet.eResult = GACHA_MP_GROWTH_RESULT.GACHA_MP_GROWTH_FAILED;
                goto SEND_RESULT;
            }

            if (cFuncItem.GetGauge() <= 0 ||
                cFuncItem.GetPropertyVal() != IP_MP_GROWTH)
            {
                tGachaMPGrowthRet.eResult = GACHA_MP_GROWTH_RESULT.GACHA_MP_GROWTH_FAILED;
                goto SEND_RESULT;
            }

            if (!CMileageSystem.GetInstance().AddMileagePoint(cContext, cFuncItem.GetExtraVal()))
            {
                tGachaMPGrowthRet.eResult = GACHA_MP_GROWTH_RESULT.GACHA_MP_GROWTH_FAILED;
                goto SEND_RESULT;
            }

            tGachaMPGrowthRet.eResult = GACHA_MP_GROWTH_RESULT.GACHA_MP_GROWTH_SUCCESS;
            tGachaMPGrowthRet.nMyMileagePoint = cContext.tStatInfo.nMileagePoint;

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_GACHA_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GACHA_MP_GROWTH_RES);
            cPacket.CopyToUserDataArea(tGachaMPGrowthRet);
            CServer.SendMessage(cContext, cPacket);
        }

        public static string OnDefaultMMPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_GACHA_DISPLAY_LIST:
                    ReqDisplayList(cContext, cPacket);
                    return "GACHA_DISPLAY_LIST";
                case PROTOCOL_GACHA_IDENTIFY:
                    ReqGachaOpen(cContext, cPacket);
                    return "GACHA_IDENTIFY";
                case PROTOCOL_GACHA_USE_WEAPON_PART:
                    ReqWeaponPartsUnion(cContext, cPacket);
                    return "GACHA_WEAPON_PART";
                case PROTOCOL_GACHA_COUPON_LIST:
                    ReqCouponList(cContext, cPacket);
                    return "GACHA_COUPON_LIST";
                case PROTOCOL_GACHA_USE_COUPON:
                    ReqUseCoupon(cContext, cPacket);
                    return "GACHA_USE_COUPON";
                default:
                    return null;
            }
        }
        
        public static string OnMMPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_GACHA_WINNERLIST_REQ:
                    ReqPrizeWinnerList(cContext, cPacket);
                    return "GACHA_WINNER_REQ";
                case PROTOCOL_GACHA_STORAGE_REQUEST:
                    ReqGachaStorage(cContext, cPacket);
                    return "GACHA_STORAGE_REQUEST";
                case PROTOCOL_GACHA_DISMANTLE:
                    ReqGachaDismantle(cContext, cPacket);
                    return "GACHA_DISMANTLE";
                case PROTOCOL_GACHA_TRANSFER_ITEM:
                    ReqGachaTransferItem(cContext, cPacket);
                    return "GACHA_TRANSFER_ITEM";
                case PROTOCOL_GACHA_USER_INFO_REQ:
                    ReqGachaUserInfo(cContext, cPacket);
                    return "GACHA_USER_INFO_REQ";
                case PROTOCOL_GACHA_COUPON_EXTEND_REQ:
                    ReqCouponExtend(cContext, cPacket);
                    return "GACHA_COUPON_EXTEND_REQ";
                case PROTOCOL_GACHA_MP_GROWTH_REQ:
                    OnGachaMPGrowthReq(cContext, cPacket);
                    return "GACHA_MP_GROWTH_REQ";
                case PROTOCOL_GACHA_USER_STAT_LOG:
                    return "GACHA_USER_STAT_LOG";
                case PROTOCOL_GACHA_TRANSFER_OVERLAPPED:
                    return "GACHA_TRANSFER_OVERLAPPED";
                default:
                    return null;
            }
        }
    }
}