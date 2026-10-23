using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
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

using static DBGWMGR.E_GDBGW_DEFS;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler
    {
        // Every BUY_ITEM_RESULT leaves as the fixed 0x158 byte 1.0 frame. The 3.0 struct is a
        // different shape, and a result the 1.0 client cannot size would leave the buy window
        // waiting, so the copy goes through PROTO_BUY_ITEM_RESULT_10 at every send site.
        protected static void SendBuyItemResultFrame(CMMUserContext cContext, CPacket cPacket,
            PROTO_BUY_ITEM_RESULT tProtoBuyItemRet)
        {
            cPacket.CopyToUserDataArea(PROTO_BUY_ITEM_RESULT_10.From(tProtoBuyItemRet));
            CServer.SendMessage(cContext, cPacket);
        }

        protected static BUYITEM_SERVER_RESULT SendBuyItemResult(CMMUserContext cContext, 
            byte chFirst, byte chSecond, BUYITEM eResult)
        {
            var tProtoBuyItemResult = new PROTO_BUY_ITEM_RESULT();
            tProtoBuyItemResult.eResult = eResult;
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(chFirst);
            cPacket.SetSecondClass(chSecond);
            cPacket.SetThirdClass(0);
            SendBuyItemResultFrame(cContext, cPacket, tProtoBuyItemResult);
            
            return BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_NORMAL;
        }

        public static void BuyItemAutoEquip(CMMUserContext cContext, 
            ref PROTO_BUY_ITEM_RESULT tProtoBuyItemRet,
            int nIndexInProto, bool bItemPeriodContinue, int nCharIndex)
        {
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtoBuyItemRet.nItemIndex[nIndexInProto]);
            
            if (cItemInfo.eType == ITEM_TYPE.IT_FUNC)
            {
                var cFuncItem =
                    (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, tProtoBuyItemRet.nInvenSrl[nIndexInProto]);

                if (cFuncItem != null)
                {
                    if (cFuncItem.GetPropertyVal() == IP_WAVE_CARD ||
                        cFuncItem.GetPropertyVal() == IP_WAVE_RUBY ||
                        cFuncItem.GetPropertyVal() == IP_WAVE_ENCHANT_STABILISER ||
                        cFuncItem.GetPropertyVal() == IP_JEWELLRY_COLLECT_TICKET)
                    {
                        cFuncItem.SetUseOn(true);
                        SetFuncItemUseOn(cContext, cFuncItem.m_nInvenIndex,
                            false);
                    }
                    else
                    {
                        SetFuncItemUseOn(cContext, cFuncItem.m_nInvenIndex, true);
                    }

                    if (cFuncItem.GetPropertyVal() == IP_NAMECARD)
                    {
                        cContext.tStatInfo.m_nNameCardIndex1 = 0;
                        cContext.tStatInfo.m_nNameCardIndex2 = cFuncItem.GetExtraVal();
                        cContext.tStatInfo.szNameCardItemCode = cFuncItem.GetItemCode();
                    }

                    if (cFuncItem.GetPropertyVal() == IP_UCC_SPRAY)
                    {
                        cFuncItem.SetUCCText(cContext.tStatInfo.szUCCSprayText1, cContext.tStatInfo.szUCCSprayText2);
                        cFuncItem.SetUCCBackGroundIndex(cContext.tStatInfo.nUCCBackGroudIndex);
                        cFuncItem.SetUCCTextColorIndex(cContext.tStatInfo.nUCCTextColorIndex);
                    }

                    if (cFuncItem.GetPropertyVal() == IP_COLOR_CHATTING)
                    {
                        cFuncItem.SetColorChatting(UCCCOLOR.NO_COLOR);
                    }
                    
                    if (cFuncItem.GetPropertyVal() == IP_COLOR_CALLNAME)
                    {
                        cFuncItem.SetColorCallName(UCCCOLOR.NO_COLOR);
                    }

                    if (cFuncItem.GetPropertyVal() == IP_HIDDEN2_SOUND_SETTING)
                    {
                        cContext.tStatInfo.bHasHidden2VolSetItem = true;
                    }
                } // cFuncItem != null
            } // cItemInfo.eItemType == ITEM_TYPE.IT_FUNC
            
            if (cContext.tStatInfo.szDefaultCharId == "-" && nCharIndex != -1)
            {
                cContext.tStatInfo.szDefaultCharId = tProtoBuyItemRet.aItemID[nCharIndex].szItemID;
                cContext.tStatInfo.szOldDefaultCharId = cContext.tStatInfo.szDefaultCharId;
                cContext.cInven.SetMainCharByID(cContext.tStatInfo.szDefaultCharId);
            }

            tProtoBuyItemRet.bItemPeriodContinue = bItemPeriodContinue;
        }

        public static void ProcessBuyBonusPoint(CMMUserContext cContext, 
            ref PROTO_BUY_ITEM_RESULT tProtoBuyItemRet, int nIndexInProto, int nPrice)
        {
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtoBuyItemRet.nItemIndex[nIndexInProto]);
            if (cItemInfo == null) return;
            var cSaleInfo = cItemInfo.GetSaleInfo(tProtoBuyItemRet.aItemID[nIndexInProto].szItemID);
            if (cSaleInfo == null) return;
            
            var index = 0;
            for (var n = 0; n < cItemInfo.byPeriodCount; n++)
            {
                if (cItemInfo.aPeriodItem[n].szItemId == tProtoBuyItemRet.aItemID[nIndexInProto].szItemID)
                {
                    index = n;
                    break;
                }
            }

            //tProtoBuyItemRet.nBonusFP = cItemInfo.aShopItems[index].nAdditionalFP;
            //cContext.tStatInfo.nFriendPoint += tProtoBuyItemRet.nBonusFP;
            tProtoBuyItemRet.nBonusGP = cItemInfo.aPeriodItem[index].nAdditionalGP;
            cContext.tStatInfo.nGamePoint += tProtoBuyItemRet.nBonusGP;

            if (cSaleInfo.bCashItem)
            {
                CClanSystem.GetInstance().ItemUseClanPointUp(cContext, nPrice);
            }
        }
        
        public static long GetDefaultDressInvenSrl(CMMUserContext cContext, int nItemIndex, string szItemId,
            ref long[] aDefaultDressInvenSrl, ref long[] aDefaultFuncInvenSrl)
        {
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);
            if (cItemInfo.eType == ITEM_TYPE.IT_CHAR)
            {
                var b1 = CItemSystem.CopyDefaultDressInvenSrl(szItemId, cContext, ref aDefaultDressInvenSrl);
                var b2 = CItemSystem.CopyDefaultFuncInvenSrl(szItemId, cContext, ref aDefaultFuncInvenSrl);

                if (!b1 || !b2)
                {
                    CServerLog.GetLogger().error(
                        "[PROTOCOL_BUY_ITEM:GetDefaultDressInvenSrl] {0} Critical!!!!!",
                        cContext.tStatInfo.szCallName);
                }

                return 0;
            }

            if (cItemInfo.eType == ITEM_TYPE.IT_SACK)
                return nItemIndex - P_SZ.MAX_ITEM;
            
            return -1;
        }

        protected static void GetDefaultDressInvenSrl(
            CMMUserContext cContext, 
            ITEM_TYPE eItemType, int nItemIndex, long lInvenSrl,
            ref PROTO_BUY_ITEM_RESULT tProtoBuyItemRet,
            ref int nCharIndex)
        {
            if (eItemType == ITEM_TYPE.IT_CHAR)
            {
                tProtoBuyItemRet.nInvenSrl[tProtoBuyItemRet.nCount] = 0;
                nCharIndex = tProtoBuyItemRet.nCount;
                
                var b1 = CItemSystem.CopyDefaultDressInvenSrl(
                    tProtoBuyItemRet.aItemID[tProtoBuyItemRet.nCount].szItemID, 
                    cContext, 
                    ref tProtoBuyItemRet.nDefaultDressInvenSrl[tProtoBuyItemRet.nCount].nDefaultDressInvenSrl);
                var b2 = CItemSystem.CopyDefaultFuncInvenSrl(
                    tProtoBuyItemRet.aItemID[tProtoBuyItemRet.nCount].szItemID, 
                    cContext, 
                    ref tProtoBuyItemRet.nDefaultFuncInvenSrl[tProtoBuyItemRet.nCount].nDefaultFuncInvenSrl);
                        
                if (!b1 || !b2)
                    CServerLog.GetLogger().error(
                        "[PROTOCOL_BUY_ITEM] {0} : Fail to create virtual inventory srl!",
                        cContext.tStatInfo.szCallName);
            }
            else if (eItemType == ITEM_TYPE.IT_SACK)
            {
                tProtoBuyItemRet.nInvenSrl[tProtoBuyItemRet.nCount] = nItemIndex - P_SZ.MAX_ITEM;
            }
            else
            {
                tProtoBuyItemRet.nInvenSrl[tProtoBuyItemRet.nCount] = lInvenSrl;
            }
        }

        private static void ProcessAutoEquipFuncItem(CMMUserContext cContext, int nItemIndex, long lInvenSrl)
        {
            if (CItemSystem.GetInstance().GetItemInfo(nItemIndex).eType != ITEM_TYPE.IT_FUNC) return;

            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, lInvenSrl);
            if (cFuncItem == null) return;
            
            if (cFuncItem.GetPropertyVal() == IP_WAVE_CARD ||
                cFuncItem.GetPropertyVal() == IP_WAVE_RUBY ||
                cFuncItem.GetPropertyVal() ==  IP_WAVE_ENCHANT_STABILISER)
            {
                cFuncItem.SetUseOn(true);
                SetFuncItemUseOn(cContext, cFuncItem.m_nInvenIndex, false);
            }
            else
            {
                SetFuncItemUseOn(cContext, cFuncItem.m_nInvenIndex, true);
            }

            if (cFuncItem.GetPropertyVal() == IP_NAMECARD)
            {
                cContext.tStatInfo.m_nNameCardIndex1 = 0;
                cContext.tStatInfo.m_nNameCardIndex2 = cFuncItem.GetExtraVal();
                cContext.tStatInfo.szNameCardItemCode = cFuncItem.GetItemCode();
            }

            if (cFuncItem.GetPropertyVal() == IP_HIDDEN2_SOUND_SETTING)
            {
                cContext.tStatInfo.bHasHidden2VolSetItem = true;
            }
        }

        private static void CalcRemainCashOrGP(CMMUserContext cContext, int nPrice,
            int nItemIndex, string szItemId, long lInvenSrl, bool bFreeItem,
            ref PROTO_BUY_PACKAGE_ITEM_RESULT tProtoBuyPackageItemRet)
        {
            if (nPrice <= 0) return;
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);
            if (cItemInfo == null)
            {
                CServerLog.GetLogger().error(
                    "[CBaseGameNetworkHandler::CalcRemainCashOrGP] cannot found item! item_index: {0}",
                    nItemIndex);
                return;
            }

            var cSaleInfo = cItemInfo.GetSaleInfo(szItemId);

            if (cSaleInfo.bFriendPointItem || cSaleInfo.bCashItem || cSaleInfo.bMileagePointItem)
            {
                for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                {
                    if (cItemInfo.aPeriodItem[i].szItemId == szItemId)
                    {
                        tProtoBuyPackageItemRet.nAdditionalGP = cItemInfo.aPeriodItem[i].nAdditionalGP;
                        //tProtoBuyPackageItemRet.nAdditionalFP = cItemInfo.aShopItems[i].nAdditionalFP;
                        break;
                    }
                }

                cContext.tStatInfo.nGamePoint += tProtoBuyPackageItemRet.nAdditionalGP;
                //cContext.tStatInfo.nFriendPoint += tProtoBuyPackageItemRet.nAdditionalFP;
                cContext.tStatInfo.nCash -= nPrice;
            }
            else if (!bFreeItem)
            {
                cContext.tStatInfo.nGamePoint -= nPrice;
            }

            tProtoBuyPackageItemRet.nNowGamePoint = cContext.tStatInfo.nGamePoint;
            tProtoBuyPackageItemRet.nNowCash = cContext.tStatInfo.nCash;
        }

        protected static BUYITEM ParseBuyItemResult(long nSPErr, CItemSaleInfo cSaleInfo)
        {
            if (nSPErr == -12)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_NOPACKAGEITEM][{0}]", nSPErr);
                return BUYITEM.BUYITEM_FAIL;
            }
            if (nSPErr == -32)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_LIMIT_FAIL][{0}]", nSPErr);
                return BUYITEM.BUYITEM_LIMIT_FAIL;
            }
#if USE_CFVIP_SYSTEM
            if (nSPErr == -90)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_ONLY_SPECIAL_USER][{0}]", nSPErr);
                return BUYITEM.BUYITEM_ONLY_SPECIAL_USER;
            }
#endif
            if (nSPErr == -10)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_NOMONEY][{0}]", nSPErr);
                return BUYITEM.BUYITEM_NOMONEY;
            }
            if (nSPErr == -99981 && cSaleInfo.bFriendPointItem)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_FPOINT_NO_FPOINT][{0}]", nSPErr);
                return BUYITEM.BUYITEM_FPOINT_NO_FPOINT;
            }
            if (nSPErr == -99981 && cSaleInfo.bMileagePointItem)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_MPOINT_NO_MPOINT][{0}]", nSPErr);
                return BUYITEM.BUYITEM_MPOINT_NO_MPOINT;
            }
            if (nSPErr == -99981)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_FPOINT_NO_FPOINT][{0}]", nSPErr);
                return BUYITEM.BUYITEM_FPOINT_NO_FPOINT;
            }
            if (nSPErr > -3 && nSPErr < 0)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_FAIL][{0}]", nSPErr);
                return BUYITEM.BUYITEM_FAIL;
            }
            if (nSPErr >= 0)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_UNKNOWN_ERROR][{0}]", nSPErr);
                return BUYITEM.BUYITEM_FAIL;
            }
            
            CServerLog.GetLogger().error("[ExecuteQuery Failed - BUYITEM_SOMEFAIL][{0}]", nSPErr);
            return BUYITEM.BUYITEM_SOMEFAIL;
        }

        protected static int ProcessBuyPackage(CMMUserContext cContext,
            string szItemId, int nItemIndex, bool bCashItem, long lInvenSrl, long lPackageInvenSrl, 
            string szItemList, int nLogType, bool bFreeItem)
        {
            var tProtoBuyPackageItemRet = new PROTO_BUY_PACKAGE_ITEM_RESULT();
            tProtoBuyPackageItemRet.aItems = new PROTO_REFORM_PACKAGE_ITEM[P_SZ.MAX_PACKAGE_ITEM_COUNT];
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BUY_ITEM_SECOND);

            tProtoBuyPackageItemRet.eResult = BUYITEM.BUYITEM_SUCCESS;
            tProtoBuyPackageItemRet.szItemId = szItemId;
            tProtoBuyPackageItemRet.bCashItem = bCashItem;
            
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);
            if (cItemInfo == null) return -1;
            var cSaleInfo = cItemInfo.GetSaleInfo(szItemId);
            if (cSaleInfo == null) return -1;
            
            if (lPackageInvenSrl == -1)
            {
                var szItemType = cItemInfo.GetItemTypeString();
                
                /* Check Mileage */
                if (cSaleInfo.bMileagePointItem)
                {
                    var eMPCheckBuyResult = 
                        CMileageSystem.GetInstance().CheckBuy(cContext.tStatInfo.nUserID, 
                            cItemInfo.szItemCode, szItemId);

                    if (eMPCheckBuyResult != BUYITEM.BUYITEM_SUCCESS)
                    {
                        tProtoBuyPackageItemRet.eResult = eMPCheckBuyResult;
                        cPacket.CopyToUserDataArea(tProtoBuyPackageItemRet);
                        CServer.SendMessage(cContext, cPacket);
                        return -1;
                    }
                }
                
                tProtoBuyPackageItemRet.bCashItem = cSaleInfo.bCashItem;
                tProtoBuyPackageItemRet.bFPItem = cSaleInfo.bFriendPointItem;
                // US removed bFPItem

                if (cSaleInfo.bFriendPointItem) return -1;

                CGDBGWParser cParser;
                bool bSuccess;

                if (cSaleInfo.bCashItem)
                {
                    bSuccess = CServerDataManager.ExecuteGameSP(
                        STORE_BUY_CASH_ITEM, out cParser,
                        cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                        szItemId, szItemType, "-", "-", 
                        cContext.tStatInfo.bSpecialUser ? "Y" : "N", -1);
                }
                else if (cSaleInfo.bMileagePointItem)
                {
                    bSuccess = CServerDataManager.ExecuteGameSP(
                        STORE_BUY_MP_ITEM, out cParser,
                        cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                        szItemId, szItemType, -1);
                }
                else
                {
                    bSuccess = CServerDataManager.ExecuteGameSP(
                        STORE_BUY_GP_ITEM, out cParser,
                        cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                        szItemId, szItemType, 
                        cContext.tStatInfo.bSpecialUser ? "Y" : "N", -1);
                }

                if (!bSuccess)
                {
                    CServerLog.GetLogger().error("[ExecuteQuery Failed][CGameNetworkHandler::ProcessBuyPackage]");
                    tProtoBuyPackageItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                    cPacket.CopyToUserDataArea(tProtoBuyPackageItemRet);
                    CServer.SendMessage(cContext, cPacket);
                    return -1;
                }

                if (cParser.Result < 0)
                {
                    tProtoBuyPackageItemRet.eResult = ParseBuyItemResult(cParser.Result, cSaleInfo);
                    cPacket.CopyToUserDataArea(tProtoBuyPackageItemRet);
                    CServer.SendMessage(cContext, cPacket);
                    return -1;
                }
                
                // Achievement reserved TODO
                
                for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                {
                    if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;
                    if (!cSaleInfo.bCashItem) continue;
                    
                    CClanSystem.GetInstance().ItemUseClanPointUp(cContext, cItemInfo.aPeriodItem[i].nPrice);
                    break;
                }

                szItemList = cParser.GetString(1);
            }
            
            if (!string.IsNullOrEmpty(szItemList))
            {
                if (cSaleInfo.bMileagePointItem)
                {
                    CMileageSystem.GetInstance().OnBuyItem(cContext.tStatInfo.nUserID, 
                        szItemId, cItemInfo.szItemCode);
                    cContext.tStatInfo.nMileagePoint -= cSaleInfo.nPrice;
                }

                var aItemList = szItemList.Split('/');
                long lItemInvenSrl = 0;
                
                // InvenSRL1/ItemID1/InvenSRL2/ItemID2...
                
                if (aItemList.Length % 2 != 0)
                    CServerLog.GetLogger().warn(
                        "ProcessBuyPackage item_index = {0}, item list is unpaired!!!");
                
                for (var i = 0; i < aItemList.Length; i++)
                {
                    if (string.IsNullOrEmpty(aItemList[i]))
                        CServerLog.GetLogger().warn(
                            "ProcessBuyPackage item_index = {0}, item list [i={1}] is empty!!!",
                            nItemIndex, i);

                    if (i % 2 != 0)
                    {
                        var cReformItemInfo = CItemSystem.GetInstance().GetInfoByID(aItemList[i]);
                        if (cReformItemInfo == null)
                        {
                            CServerLog.GetLogger().error("REFORM_PACKAGE_ITEM : Not Find ItemID : {0}", aItemList[i]);
                            tProtoBuyPackageItemRet.nItemCount = 0;
                            break;
                        }

                        tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].nItemIndex =
                            cReformItemInfo.nIndex;
                        tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].szItemId = aItemList[i];
                        
                        tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].nDefaultDressInvenSrl = new long[P_SZ.MAX_DRESS_PART];
                        tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].nDefaultFuncInvenSrl = new long[P_SZ.MAX_PERIOD_CHAR_FUNC];
                        
                        var lDefaultInvenSrl = GetDefaultDressInvenSrl(
                            cContext,
                            cReformItemInfo.nIndex,
                            aItemList[i],
                            ref tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].nDefaultDressInvenSrl,
                            ref tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].nDefaultFuncInvenSrl);
                        
                        if (lDefaultInvenSrl == -1)
                        {
                            tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].lInvenSrl = lItemInvenSrl;
                        }
                        else
                        {
                            tProtoBuyPackageItemRet.aItems[tProtoBuyPackageItemRet.nItemCount].lInvenSrl = lDefaultInvenSrl;
                        }

                        /* Weapon Buy List */
                        if (cReformItemInfo.nDefaultPosition >= 0 &&
                            cReformItemInfo.nDefaultPosition < P_SZ.MAX_WEAPONBUYLIST_SIZE &&
                            cReformItemInfo.eType == ITEM_TYPE.IT_WEAPON)
                        {
                            if (cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[cReformItemInfo.nDefaultPosition] == -1)
                                cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[cReformItemInfo.nDefaultPosition] = lItemInvenSrl;
                        }
                        /*                 */
                        
                        tProtoBuyPackageItemRet.nItemCount++;
                        lItemInvenSrl = 0;
                        if (cReformItemInfo.GetPropertyVal() == IP_HIDDEN2_SOUND_SETTING)
                        {
                            cContext.tStatInfo.bHasHidden2VolSetItem = true;
                        }
                    }
                    else
                    {
                        lItemInvenSrl = Convert.ToInt64(aItemList[i]);
                    }
                }
            }
            else
            {
                tProtoBuyPackageItemRet.nItemCount = 0;
            }

            if (tProtoBuyPackageItemRet.nItemCount == 0)
            {
                tProtoBuyPackageItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                cPacket.CopyToUserDataArea(tProtoBuyPackageItemRet);
                CServer.SendMessage(cContext, cPacket);
                return -1;
            }

            var cPackageInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);
            var nPrice = 0;
                
            for (var i = 0; i < cPackageInfo.byPeriodCount; i++)
            {
                if (cPackageInfo.aPeriodItem[i].szItemId == szItemId)
                {
                    nPrice = cPackageInfo.aPeriodItem[i].nPrice;
                    tProtoBuyPackageItemRet.nPrice = nPrice;
                    break;
                }
            }

            CalcRemainCashOrGP(cContext, nPrice, 
                nItemIndex, szItemId, lInvenSrl, bFreeItem, ref tProtoBuyPackageItemRet);

            for (var i = 0; i < tProtoBuyPackageItemRet.nItemCount; i++)
            {
                //var cItemInfo = CItemSystem.GetInstance().GetByItemId(tProtoBuyPackageItemRet.aItems[i].szItemId);

                //var bPeriodItem = false;
                //if (cItemInfo != null)
                //    bPeriodItem = !cItemInfo.aShopItems[0].bAutomaticEquip;

                cContext.cInven.BuyItem(
                    tProtoBuyPackageItemRet.aItems[i].szItemId,
                    tProtoBuyPackageItemRet.aItems[i].lInvenSrl,
                    tProtoBuyPackageItemRet.aItems[i].nDefaultDressInvenSrl,
                    tProtoBuyPackageItemRet.aItems[i].nDefaultFuncInvenSrl,
                    tProtoBuyPackageItemRet.aItems[i].nItemIndex,
                    false);

                ProcessAutoEquipFuncItem(cContext, tProtoBuyPackageItemRet.aItems[i].nItemIndex, 
                    tProtoBuyPackageItemRet.aItems[i].lInvenSrl);
            }
            
            cPacket.CopyToUserDataArea(tProtoBuyPackageItemRet);
            CServer.SendMessage(cContext, cPacket);

            return nPrice;
        }

        protected static bool CheckBuyItemClanLimit(int nItemIndex, ITEM_PROPERTY nPropertyVal)
        {
            //if (nItemIndex == 48 || nItemIndex == 49 || nItemIndex == 50 || nItemIndex == 51 || nItemIndex == 291)
            //    return true;
            if (nPropertyVal == IP_CLAN_EXPANSION || 
                nPropertyVal == IP_CLAN_ITEM_67 ||
                nPropertyVal == IP_CHANGE_CLAN_MARK || 
                nPropertyVal == IP_CHANGE_CLAN_NAME ) 
                return true;

            return false;
        }

        protected static bool CheckItemPeriodContinue(CMMUserContext cContext, ref PROTO_BUY_ITEM tProtoBuyItem)
        {
            if (cContext == null) return false;

            for (var i = 0; i < tProtoBuyItem.nCount; i++)
            {
                var cItemInfo = CItemSystem.GetInstance().GetItemInfo(tProtoBuyItem.nItemIndex[i]);
                if (cItemInfo == null) return false;
                
                var cItem = cContext.cInven.GetItemBySrl(cItemInfo.eType, tProtoBuyItem.nInvenSRL);
                if (cItem == null) return false;

                if (!cItem.IsSameItem(tProtoBuyItem.aItemID[i].szItemID, cItem.GetItemCode()))
                    return false;
            }

            return true;
        }

        protected static bool CheckUserAIGachaLimit(CMMUserContext cContext, string szItemId)
        {
            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
            if (cItemInfo == null) return false;

            var nTotalCount = 0;
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                if (cFuncItem == null) continue;

                if (cFuncItem.GetPropertyVal() == IP_AI_FARMING_CARD)
                {
                    // make sure it is the same type of ai gacha card
                    if (cItemInfo.GetExtraVal() == cFuncItem.GetExtraVal())
                    {
                        nTotalCount += cFuncItem.GetGauge();
                    }
                }
            }

            var nBuyCount = 0;
            for (var i = 0; i < cItemInfo.byPeriodCount; i++)
            {
                if (cItemInfo.aPeriodItem[i].szItemId == szItemId)
                {
                    nBuyCount = cItemInfo.aPeriodItem[i].nUseCount;
                    break;
                }
            }
            
            if (nBuyCount != 0)
                return nBuyCount + nTotalCount <= P_SZ.MAX_AIGACHA_LIMIT_NUM;
            
            return false;
        }
        
        public static void ProcessAutoBuy(CMMUserContext cContext, int nCount, PROTO_ITEM_ID_DATA[] aItemID,
            BUYITEM_SERVER_RESULT eBuyItemServerResult)
        {
            if (cContext == null) return;
            if (eBuyItemServerResult != BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_NORMAL) return;
            
            for (var i = 0; i < nCount; i++)
            {
                var szItemId = aItemID[i].szItemID;
                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
                if (cItemInfo == null) continue;

                if (cItemInfo.GetPropertyVal() == IP_UCC_SPRAY)
                {
                    var cPacket = new CPacket();
                    cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(PROTOCOL_UCC_SPRAY_ITEM);
                    cPacket.SetThirdClass(PROTOCOL_UCC_SPRAY_ITEM_S_REQ);

                    var tProtoUCCSprayItemSReq = new PROTO_UCC_SPRAY_ITEM_S_REQ();
                    NativeUtil.strncpy(ref tProtoUCCSprayItemSReq.szSSprayText1, 
                        cContext.tStatInfo.szUCCSprayText1, P_SZ.MAX_UCC_SPRAY_TEXT);
                    NativeUtil.strncpy(ref tProtoUCCSprayItemSReq.szSSprayText2, 
                        cContext.tStatInfo.szUCCSprayText2, P_SZ.MAX_UCC_SPRAY_TEXT);
                    tProtoUCCSprayItemSReq.nSTextColorIndex = cContext.tStatInfo.nUCCTextColorIndex;
                    tProtoUCCSprayItemSReq.nSBackGroudIndex = cContext.tStatInfo.nUCCBackGroudIndex;
                    
                    cPacket.CopyToUserDataArea(tProtoUCCSprayItemSReq);
                    CServer.SendMessage(cContext, cPacket);
                }
                
                if (cItemInfo.GetPropertyVal() == IP_COLOR_CHATTING)
                {
                    var cPacket = new CPacket();
                    cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(PROTOCOL_UCC_SPRAY_ITEM);
                    cPacket.SetThirdClass(PROTOCOL_COLOR_CHATTING_ITEM_S_REQ);
                    
                    var tProtoColorChattingItemSReq = new PROTO_COLOR_CHATTING_ITEM_S_REQ();
                    tProtoColorChattingItemSReq.nSChattingColorIndex = (byte)cContext.tStatInfo.m_eChattingColor;
                    
                    cPacket.CopyToUserDataArea(tProtoColorChattingItemSReq);
                    CServer.SendMessage(cContext, cPacket);
                }
                
                if (cItemInfo.GetPropertyVal() == IP_COLOR_CALLNAME)
                {
                    var cPacket = new CPacket();
                    cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(PROTOCOL_UCC_SPRAY_ITEM);
                    cPacket.SetThirdClass(PROTOCOL_COLOR_CALLNAME_ITEM_S_REQ);
                    
                    var tProtoColorCallnameItemSReq = new PROTO_COLOR_CALLNAME_ITEM_S_REQ();
                    tProtoColorCallnameItemSReq.nSCallNameColorIndex = (byte)cContext.tStatInfo.m_eNameColor;
                    
                    cPacket.CopyToUserDataArea(tProtoColorCallnameItemSReq);
                    CServer.SendMessage(cContext, cPacket);
                }
            }
        }

        public static bool ProcessBuyCashItem(CMMUserContext cContext,
            ref PROTO_BUY_ITEM_RESULT tProtoBuyItemRet,
            ref BILLING_PK.PROTO_BILLING_BUYITEM tProtoBuyItem,
            bool bItemPeriodContinue,
            short nLogType,
            ref int nCharIndex)
        {
            if (cContext == null) return false;

            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tProtoBuyItem.szItemId);
            if (cItemInfo == null) return false;
            var cSaleInfo = cItemInfo.GetSaleInfo(tProtoBuyItem.szItemId);
            if (cSaleInfo == null) return false;
            
            var szItemType = cItemInfo.GetItemTypeString();
            
            //if ( (tProtoBuyItem.dwBuyTime & 0x80000000) == 0 )
            //{
            //    nLogType = 29;
            //}
            
            CGDBGWParser cParser;
            bool bSuccess;
            
            if (bItemPeriodContinue)
            {
                if (tProtoBuyItem.nInvenSRL <= 0)
                {
                    CServerLog.GetLogger().error("ITEM_PERIOD_CONTINUE 실패: {0}", tProtoBuyItem.nInvenSRL);
                    tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                    return false;
                }
                
                bSuccess = CServerDataManager.ExecuteGameSP(
                    STORE_BUY_CASH_ITEM, out cParser,
                    cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                    tProtoBuyItem.szItemId, szItemType, "-", "-", "N", tProtoBuyItem.nInvenSRL);
            }
            else
            {
                bSuccess = CServerDataManager.ExecuteGameSP(
                    STORE_BUY_CASH_ITEM, out cParser,
                    cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                    tProtoBuyItem.szItemId, szItemType, "-", "-", "N", -1);
            }
            
            if (!bSuccess)
            {
                tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                CServerLog.GetLogger().error("[ExecuteQuery Failed - InternalExecuteQuery() Error]");
                return false;
            }

            if (cParser.IsResultError())
            {
                tProtoBuyItemRet.eResult = ParseBuyItemResult(cParser.Result, cSaleInfo);
                return false;
            }
            
            // Achievement reserved - TODO
            var lInvenSrl = cParser.Result;
            tProtoBuyItemRet.nItemIndex[tProtoBuyItemRet.nCount] = tProtoBuyItem.nItemIndex;
            tProtoBuyItemRet.aItemID[tProtoBuyItemRet.nCount].szItemID = tProtoBuyItem.szItemId;

            if (cItemInfo.nDefaultPosition >= 0 && cItemInfo.nDefaultPosition < P_SZ.MAX_WEAPONBUYLIST_SIZE &&
                cItemInfo.eType == ITEM_TYPE.IT_WEAPON)
            {
                if (cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[cItemInfo.nDefaultPosition] == -1)
                    cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[cItemInfo.nDefaultPosition] = lInvenSrl;
            }

            GetDefaultDressInvenSrl(cContext,
                cItemInfo.eType, tProtoBuyItem.nItemIndex, lInvenSrl, ref tProtoBuyItemRet,
                ref nCharIndex);

            return true;
        }
    }
}