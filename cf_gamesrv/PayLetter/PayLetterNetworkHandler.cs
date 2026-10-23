using System;
using System.Diagnostics;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

using static Network.Protocol.P_SZ;
using static Network.Protocol.BILLING_PK;
using static Network.Assert.ProtocolAssert;

namespace cf_gamesrv.PayLetter
{
    public class CPayLetterNetworkHandler : CBaseNetworkHandler
    {
        private static void OnProtocol_PayletterGetMoney(CPacket cPacket)
        {
            PROTO_BILLING_GET_CASH tProtoGetCash = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoGetCash) );

            if (tProtoGetCash.tBillingBase.nReturn != 0)
            {
                CServerLog.PrintBillingLog(
                    "GET_MONEY_RESP WARN : usn[{0}], return[{1}], msg[{2}]",
                    tProtoGetCash.lUSN, tProtoGetCash.tBillingBase.nReturn, tProtoGetCash.tBillingBase.szMsg);
                return;
            }
            
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(tProtoGetCash.nClientKey);
            if (cContext == null)
            {
                CServerLog.PrintBillingLog("GET_MONEY_RESP WARN : Notfound User | usn[{0}]", tProtoGetCash.lUSN);
                return;
            }

            cContext.tStatInfo.nCash = tProtoGetCash.nUserCash + tProtoGetCash.nUserBonus;
            
            var tProtoCashRet = new MM_PK.PROTO_CASH_RESULT();
            tProtoCashRet.nUserCash = cContext.tStatInfo.nCash;
            
            cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_CASH_RESULT);
            cPacket.CopyToUserDataArea(tProtoCashRet);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnProtocol_PayletterBuyItem(CPacket cPacket)
        {
            PROTO_BILLING_BUYITEM tProtoBuyItem = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoBuyItem) );
            
#if !USE_US_BILLING
            if (tProtoBuyItem.tBillingBase.nReturn != 0)
            {
                CServerLog.PrintBillingLog(
                    "packet : PROTOCOL_PAYLETTER_BUY_ITEM_RESP : usn[{0}], ret_code[{1}], msg[{2}]",
                    tProtoBuyItem.lUSN, tProtoBuyItem.tBillingBase.nReturn, tProtoBuyItem.tBillingBase.szMsg);
            }
#else

            var cItemInfo = CItemSystem.GetInstance().GetByItemIndex(tProtoBuyItem.nItemIndex);
            var cContext = CMainServer.GetSocketContext(tProtoBuyItem.nClientKey);

            var bSuccess = false;
            
            var tProtoBuyItemRet = new MM_PK.PROTO_BUY_ITEM_RESULT();
            tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_SUCCESS;
            tProtoBuyItemRet.nCount = 0;
            tProtoBuyItemRet.nItemIndex = new int[MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.aItemID = new PROTO_ITEM_ID_DATA[MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.nInvenSrl = new long[MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.nItemIndex = new int[MAX_BUY_ITEM_COUNT];
            tProtoBuyItemRet.nDefaultDressInvenSrl = new long[MAX_DRESS_PART];
            tProtoBuyItemRet.nDefaultFuncInvenSrl = new long[MAX_PERIOD_CHAR_FUNC];
            
            if (tProtoBuyItem.tBillingBase.nReturn == 0)
            {
                if (cContext != null)
                {
                    if (cItemInfo.eItemType == ITEM_TYPE.IT_PACKAGE)
                    {
                        var nPrice = CBaseGameNetworkHandler.ProcessBuyPackage(cContext,
                            tProtoBuyItem.szItemId, tProtoBuyItem.nItemIndex,
                            false, tProtoBuyItem.nInvenSRL, -1, null, tProtoBuyItem.nLogType, false);
                        if (nPrice > 0)
                            return;
                    }
                    else
                    {
                        var nCharIndex = -1;
                        
                        bSuccess = CBaseGameNetworkHandler.ProcessBuyCashItem(cContext, 
                            ref tProtoBuyItemRet, 
                            ref tProtoBuyItem, 
                            tProtoBuyItem.bItemPeriodContinue,
                            tProtoBuyItem.nLogType,
                            ref nCharIndex);
                        
                        if (bSuccess)
                        {
                            var nAddItemPrice = cContext.cInven.BuyItem(
                                tProtoBuyItemRet.aItemID[0].szItemID,
                                tProtoBuyItemRet.nInvenSrl[0],
                                tProtoBuyItemRet.nDefaultDressInvenSrl,
                                tProtoBuyItemRet.nDefaultFuncInvenSrl,
                                tProtoBuyItemRet.nItemIndex[0],
                                tProtoBuyItem.bItemPeriodContinue);

                            cContext.tStatInfo.nCash -= nAddItemPrice;

                            tProtoBuyItemRet.nCount++;
                            CBaseGameNetworkHandler.ProcessBuyBonusPoint(cContext, ref tProtoBuyItemRet, 0, nAddItemPrice);
                            CBaseGameNetworkHandler.BuyItemAutoEquip(cContext, ref tProtoBuyItemRet, 0,
                                tProtoBuyItem.bItemPeriodContinue, nCharIndex);
                        }
                    }
                }

                if (!bSuccess)
                {
                    CPayLetter.GetInstance().OnRollbackCash_PayLetter(
                        tProtoBuyItem.lUSN, tProtoBuyItem.nClientKey, tProtoBuyItem.szUserID, tProtoBuyItem.szChargeNo,
                        tProtoBuyItem.szItemId, tProtoBuyItem.nPrice, tProtoBuyItem.nNowCash);
                    //if (tProtoBuyItem.dwBuyTime > 0)
                    //    cContext.tStatInfo.bCouponEvents[tProtoBuyItem.dwBuyTime] = true;
                }
            }

            if (tProtoBuyItem.tBillingBase.nReturn != 0 || !bSuccess)
            {
                tProtoBuyItemRet.nBonusFP = 0;
                tProtoBuyItemRet.nBonusGP = 0;
                tProtoBuyItemRet.nItemIndex[0] = tProtoBuyItem.nItemIndex;
                tProtoBuyItemRet.aItemID[0].szItemID = tProtoBuyItem.szItemId;
                if (tProtoBuyItem.tBillingBase.nReturn != 0)
                {
                    tProtoBuyItemRet.eResult = BUYITEM.BUYITEM_FAIL;
                    CServerLog.PrintBillingLog(
                        "packet : PROTOCOL_PAYLETTER_BUY_ITEM_RESP : usn[{0}], ret_code[{1}], msg[{2}]",
                        tProtoBuyItem.lUSN, tProtoBuyItem.tBillingBase.nReturn, tProtoBuyItem.tBillingBase.szMsg);
                }
            }

            if ( (tProtoBuyItem.tBillingBase.nReturn != 0 || cItemInfo.eItemType != ITEM_TYPE.IT_PACKAGE) && cContext != null )
            {
                tProtoBuyItemRet.nUserCash = cContext.tStatInfo.nCash;
                tProtoBuyItemRet.nUserGP = cContext.tStatInfo.nGamePoint;
                
                cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(MM_PK.PROTOCOL_BUY_ITEM_RESULT);
                cPacket.CopyToUserDataArea(tProtoBuyItemRet);
                CServer.SendMessage(cContext, cPacket);

                if (tProtoBuyItemRet.eResult != BUYITEM.BUYITEM_SUCCESS)
                {
                    CServerLog.PrintBillingLog(
                        "PROTOCOL_PAYLETTER_BUY_ITEM_RESP fail : usn[{0}], ret_code[{1}], msg[{2}]",
                        tProtoBuyItem.lUSN, tProtoBuyItem.tBillingBase.nReturn, tProtoBuyItem.tBillingBase.szMsg);
                }
            }

            if (cContext != null)
            {
                CBaseGameNetworkHandler.ProcessAutoBuy(cContext, tProtoBuyItemRet.nCount, tProtoBuyItemRet.aItemID,
                    BUYITEM_SERVER_RESULT.BUYITEM_SERVER_RESULT_NORMAL);
            }
#endif
        }
        
        private static void OnProtocol_PayletterBuyItem_LeagueReward(CPacket cPacket)
        {
            
        }
        
        private static void OnProtocol_PayletterRollback(CPacket cPacket)
        {
            PROTO_BILLING_ROLLBACK_CASH tProtoRollback = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoRollback) );
            
            if (tProtoRollback.tBillingBase.nReturn != 0)
            {
                CServerLog.PrintBillingLog(
                    "LOGIC | ROLLBACK | Fail | " +
                    "key, usn, id, chargeno, ret, amount, bal, exbal, msg | " +
                    "{0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | ",
                    tProtoRollback.tBillingBase.dwSeq, tProtoRollback.lUSN, 
                    tProtoRollback.szUserID, tProtoRollback.szChargeNo,
                    tProtoRollback.nAmount, tProtoRollback.tBillingBase.nReturn,
                    tProtoRollback.nUserCash, tProtoRollback.nUserBonus,
                    tProtoRollback.tBillingBase.szMsg);
                return;
            }
            
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(tProtoRollback.nClientKey);
            if (cContext == null)
            {
                CServerLog.PrintBillingLog("ROLLBACK_RESP WARN : Notfound User | usn[{0}]", tProtoRollback.lUSN);
                return;
            }

            cContext.tStatInfo.nCash = tProtoRollback.nUserCash + tProtoRollback.nUserBonus;
            
            var tProtoCashRet = new MM_PK.PROTO_CASH_RESULT();
            tProtoCashRet.nUserCash = cContext.tStatInfo.nCash;
            
            cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_CASH_RESULT);
            cPacket.CopyToUserDataArea(tProtoCashRet);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnProtocol_PayletterHealth(CPacket cPacket)
        {
            PROTO_BILLING_HEALTH tProtoHealth = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoHealth) );

            if (tProtoHealth.result >= 0 && tProtoHealth.result <= 4)
            {
                CServerLog.PrintBillingLog(
                    "LOGIC | HEALTH | [recv] | result({0}) - 0:conn_err, 1:drop, 2:conn_ok, 3:io_terminated, 4: health_err",
                    tProtoHealth.result);
            }
        }
        
        private static void AsyncPayLetterHandleMsg(CPacket cPacket)
        {
            var iStartTick = NativeUtil.GetTickCount();
            
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_PAYLETTER_GETMONEY:
                    OnProtocol_PayletterGetMoney(cPacket);
                    break;
                case PROTOCOL_PAYLETTER_BUYITEM:
                    OnProtocol_PayletterBuyItem(cPacket);
                    break;
                case PROTOCOL_PAYLETTER_ROLLBACK:
                    OnProtocol_PayletterRollback(cPacket);
                    break;
                case PROTOCOL_PAYLETTER_BUYITEM_LEAGUEREWARD:
                    OnProtocol_PayletterBuyItem_LeagueReward(cPacket);
                    break;
                case PROTOCOL_PAYLETTER_HEALTH:
                    OnProtocol_PayletterHealth(cPacket);
                    break;
                default:
                    CServerLog.PrintBillingLog(
                        "AsyncPayLetterHandleMsg() ERR : Unknown Signature[{0}]", 
                        cPacket.GetSecondClass());
                    break;
            }
            
            var iElapsedTicks = NativeUtil.GetTickCount() - iStartTick;
            if (iElapsedTicks > 2000)
            {
                CServerLog.PrintBillingLog(
                    "AsyncPayLetterHandleMsg() WARN : Delay | Signature[{0}], tick [{1}]ms",
                    cPacket.GetSecondClass(), iElapsedTicks);
            }
        }
        
        #region Base Methods
        
        public static void OnNetworkMsg(byte[] buff, double recv_time)
        {
            var cPacket = new CPacket(buff);

            if (cPacket.GetFirstClass() != PROTOCOL_BILLING)
            {
                CServerLog.PrintBillingLog(
                    "[CPayLetterNetworkHandler::OnNetworkMsg] Invalid First Class {0}",
                    cPacket.GetFirstClass());
                return;
            }

            try
            {
                AsyncPayLetterHandleMsg(cPacket);
            }
            catch (Exception e)
            {
                CServerLog.PrintBillingLog(
                    "process packet error - {0}\r\n{1}",
                    e.Message, e.StackTrace);
                return;
            }
        }
        
        #endregion
    }
}