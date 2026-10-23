using System;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;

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
using static Network.Assert.ProtocolAssert;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public class CGiftHandler
    {
        private static void OnGiftCheck(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GIFT_CHECK tGiftCheck = default;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGiftCheck) );
            
            var tGiftCheckAck = new PROTO_GIFT_CHECK_ACK();
            var szTargetNick = NativeUtil.BArrToStr(tGiftCheck.strTargetNick);

            tGiftCheckAck.cResult = PROTO_GIFT_CHECK_ACK.E_ACK.SUCCESS;
            tGiftCheckAck.nnTargetUSN = cContext.tStatInfo.nUserID;
            tGiftCheckAck.strTargetNick = tGiftCheck.strTargetNick;
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_CHECK_ACK);
            cPacket.CopyToUserDataArea(tGiftCheckAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnGiftPost(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GIFT_POST tGiftPost = default;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGiftPost) );
            
            var tGiftPostAck = new PROTO_GIFT_POST_ACK();
            var szTargetNick = NativeUtil.BArrToStr(tGiftPost.strTargetNick);

            if (!CPayLetter.GetInstance().IsConnected())
            {
                tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.BILLING_DOWN;
                goto SEND_RESULT;
            }

            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tGiftPost.szItemID);
            if (cItemInfo == null)
            {
                tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.CRITICAL;
                goto SEND_RESULT;
            }
            var cSaleInfo = cItemInfo.GetSaleInfo(tGiftPost.szItemID);
            if (cSaleInfo == null)
            {
                tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.CRITICAL;
                goto SEND_RESULT;
            }

            if (!cItemInfo.bGiftYN)
            {
                tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.CRITICAL;
                goto SEND_RESULT;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_SEND_GIFT, out var cParser, 
                CBase64.Encode(szTargetNick), cContext.tStatInfo.nUserID, tGiftPost.szItemID, MAX_GIFT_KEEP_DAY);
            
            if (!bSuccess)
            {
                tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.DB_DOWN;
                goto SEND_RESULT;
            }

            if (cParser.RowCount == 0)
            {
                tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.NULL_DATA;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                tGiftPostAck.cResult = cParser.Result switch
                {
                    -1 => PROTO_GIFT_POST_ACK.E_ACK.NO_USER,
                    -2 => PROTO_GIFT_POST_ACK.E_ACK.NO_ITEM,
                    -3 => PROTO_GIFT_POST_ACK.E_ACK.NO_MONEY,
                    -4 => PROTO_GIFT_POST_ACK.E_ACK.QUERY_ERROR,
                    -5 => PROTO_GIFT_POST_ACK.E_ACK.INVALID_FRIEND,
                    _ => PROTO_GIFT_POST_ACK.E_ACK.CRITICAL
                };
                goto SEND_RESULT;
            }

            if (!CPayLetter.GetInstance().RequestDeductGift(cContext, tGiftPost.szItemID, cSaleInfo.nPrice))
            {
                tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.CRITICAL;
                goto SEND_RESULT;
            }

            cContext.tStatInfo.nCash -= cSaleInfo.nPrice;

            tGiftPostAck.cResult = PROTO_GIFT_POST_ACK.E_ACK.SUCCESS;
            tGiftPostAck.nnSRL = cParser.Result;

            SEND_RESULT:
            tGiftPostAck.strTargetNick = tGiftPost.strTargetNick;
            tGiftPostAck.dwUserCash = cContext.tStatInfo.nCash;
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_POST_ACK);
            cPacket.CopyToUserDataArea(tGiftPostAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnGiftConfirm(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GIFT_CONFIRM tGiftConfirm = default;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGiftConfirm) );

            var tGiftConfirmAck = new PROTO_GIFT_CONFIRM_ACK();

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_CONFIRM_GIFT, out var cParser, 
                tGiftConfirm.nnSRL, cContext.tStatInfo.nUserID, MAX_GIFT_KEEP_DAY);

            if (!bSuccess)
            {
                tGiftConfirmAck.cResult = PROTO_GIFT_CONFIRM_ACK.E_ACK.DB_DOWN;
                goto SEND_RESULT;
            }

            if (cParser.RowCount == 0)
            {
                tGiftConfirmAck.cResult = PROTO_GIFT_CONFIRM_ACK.E_ACK.NULL_DATA;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                tGiftConfirmAck.cResult = cParser.Result switch
                {
                    -1 => PROTO_GIFT_CONFIRM_ACK.E_ACK.NO_SRL_USER,
                    -2 => PROTO_GIFT_CONFIRM_ACK.E_ACK.FAIL_CONFIRM,
                    -3 => PROTO_GIFT_CONFIRM_ACK.E_ACK.INVALID_STATE,
                    -4 => PROTO_GIFT_CONFIRM_ACK.E_ACK.FAIL_INSERT_ITEM,
                    -5 => PROTO_GIFT_CONFIRM_ACK.E_ACK.EXPIRE,
                    _ => PROTO_GIFT_CONFIRM_ACK.E_ACK.QUERY_ERROR
                };
                goto SEND_RESULT;
            }

            tGiftConfirmAck.cResult = PROTO_GIFT_CONFIRM_ACK.E_ACK.SUCCESS;
            tGiftConfirmAck.nnSRL = tGiftConfirm.nnSRL;
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_CONFIRM_ACK);
            cPacket.CopyToUserDataArea(tGiftConfirmAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);

            if (tGiftConfirmAck.cResult == PROTO_GIFT_CONFIRM_ACK.E_ACK.SUCCESS)
            {
                var szItemType = cParser.GetString(1);
                var szItemID = cParser.GetString(2);
                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemID);
                var cSaleInfo = cItemInfo.GetSaleInfo(szItemID);
                
                var tGiftItemInfoNoti = new PROTO_GIFT_ITEMINFO_NOTI();
                tGiftItemInfoNoti.szItemID = szItemID;
                tGiftItemInfoNoti.nnInvenSRL = cParser.Result;
                tGiftItemInfoNoti.nBonusGP = cSaleInfo.nAdditionalGP;

                if (szItemType == "C")
                {
                    var b1 = CItemSystem.CopyDefaultDressInvenSrl(szItemID, cContext, ref tGiftItemInfoNoti.nnDefaultDressInvenSRL);
                    var b2 = CItemSystem.CopyDefaultFuncInvenSrl(szItemID, cContext, ref tGiftItemInfoNoti.nnDefaultFuncInvenSRL);
                    if (!b1 || !b2)
                    {
                        CServerLog.GetLogger().error(
                            "[PROTOCOL_GIFT_ITEMINFO_NOTI::GetDefaultDressInvenSrl] {0} Critical!!!!!",
                            cContext.tStatInfo.szCallName);
                    }
                }
                
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
                cPacket.SetThirdClass(PROTOCOL_GIFT_ITEMINFO_NOTI);
                cPacket.CopyToUserDataArea(tGiftItemInfoNoti);
                g_pNetworkMgr.SendPacket(cContext, cPacket);
                
                cContext.cInven.BuyItem(
                    tGiftItemInfoNoti.szItemID,
                    tGiftItemInfoNoti.nnInvenSRL,
                    tGiftItemInfoNoti.nnDefaultDressInvenSRL,
                    tGiftItemInfoNoti.nnDefaultFuncInvenSRL,
                    -1,
                    0,
                    false);
            }
        }
        
        private static void OnGiftReturn(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GIFT_RETURN tGiftReturn = default;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGiftReturn) );
            
            var tGiftReturnAck = new PROTO_GIFT_RETURN_ACK();

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_RETURN_GIFT, out var cParser, 
                tGiftReturn.nnSRL, cContext.tStatInfo.nUserID);
            
            if (!bSuccess)
            {
                tGiftReturnAck.cResult = PROTO_GIFT_RETURN_ACK.E_ACK.DB_DOWN;
                goto SEND_RESULT;
            }

            if (cParser.RowCount == 0)
            {
                tGiftReturnAck.cResult = PROTO_GIFT_RETURN_ACK.E_ACK.NULL_DATA;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                tGiftReturnAck.cResult = cParser.Result switch
                {
                    -1 => PROTO_GIFT_RETURN_ACK.E_ACK.FAIL_RETURN,
                    -2 => PROTO_GIFT_RETURN_ACK.E_ACK.NO_SRL_USER,
                    -3 => PROTO_GIFT_RETURN_ACK.E_ACK.INVALID_STATE, 
                    -4 => PROTO_GIFT_RETURN_ACK.E_ACK.FAIL_INSERT_ITEM,
                    -5 => PROTO_GIFT_RETURN_ACK.E_ACK.EXPIRE,
                    _ => PROTO_GIFT_RETURN_ACK.E_ACK.QUERY_ERROR
                };
                goto SEND_RESULT;
            }

            tGiftReturnAck.cResult = PROTO_GIFT_RETURN_ACK.E_ACK.SUCCESS;
            tGiftReturnAck.nnSRL = tGiftReturn.nnSRL;
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_RETURN_ACK);
            cPacket.CopyToUserDataArea(tGiftReturnAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnGiftReconfirm(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GIFT_RECONFIRM tGiftReconfirm = default;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGiftReconfirm) );
            
            var tGiftReconfirmAck = new PROTO_GIFT_RECONFIRM_ACK();

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_RECONFIRM_GIFT, out var cParser, 
                tGiftReconfirm.nnSRL, cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                tGiftReconfirmAck.cResult = PROTO_GIFT_RECONFIRM_ACK.E_ACK.DB_DOWN;
                goto SEND_RESULT;
            }

            if (cParser.RowCount == 0)
            {
                tGiftReconfirmAck.cResult = PROTO_GIFT_RECONFIRM_ACK.E_ACK.NULL_DATA;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                tGiftReconfirmAck.cResult = cParser.Result switch
                {
                    -1 => PROTO_GIFT_RECONFIRM_ACK.E_ACK.NO_SRL,
                    -2 => PROTO_GIFT_RECONFIRM_ACK.E_ACK.INVALID_STATE_X,
                    -3 => PROTO_GIFT_RECONFIRM_ACK.E_ACK.INVALID_STATE_N,
                    -4 => PROTO_GIFT_RECONFIRM_ACK.E_ACK.QUERY_ERROR,
                    _ => PROTO_GIFT_RECONFIRM_ACK.E_ACK.CRITICAL
                };
                goto SEND_RESULT;
            }
            
            tGiftReconfirmAck.cResult = PROTO_GIFT_RECONFIRM_ACK.E_ACK.SUCCESS;
            tGiftReconfirmAck.nnSRL = tGiftReconfirm.nnSRL;

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_RECONFIRM_ACK);
            cPacket.CopyToUserDataArea(tGiftReconfirmAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnGiftPostList(CMMUserContext cContext, CPacket cPacket)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_GIFT_POSTLIST, out var cParser, 
                cContext.tStatInfo.nUserID);
            
            if (!bSuccess)
            {
                goto SEND_RESULT;
            }

            while (cParser.Peek())
            {
                var tGiftPost = new PROTO_GIFT_INFO_ACK();
                tGiftPost.nnSRL = cParser.GetLong(1);
                tGiftPost.szType = cParser.GetString(2);
                tGiftPost.szNick = CBase64.Decode(cParser.GetString(3));
                tGiftPost.szGiveNick = CBase64.Decode(cParser.GetString(4));
                tGiftPost.szItemID = cParser.GetString(5);
                tGiftPost.szConfirmYN = cParser.GetString(6);
                CSharedMethod.ConvertToDateTime(cParser.GetString(7), out var dtRegDate);
                tGiftPost.tRegDate = (int) ((DateTimeOffset)dtRegDate).ToUnixTimeSeconds();
                CSharedMethod.ConvertToDateTime(cParser.GetString(8), out var dtExpDate);
                tGiftPost.tExpDate = (int) ((DateTimeOffset)dtExpDate).ToUnixTimeSeconds();
                
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
                cPacket.SetThirdClass(PROTOCOL_GIFT_POSTLIST_ACK);
                cPacket.CopyToUserDataArea(tGiftPost);
                g_pNetworkMgr.SendPacket(cContext, cPacket);
            }
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_POSTLIST_END);
            cPacket.CopyToUserDataArea(null);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnGiftRecvList(CMMUserContext cContext, CPacket cPacket)
        {
            var tGiftRecvList = new PROTO_GIFT_RECVLIST();
            tGiftRecvList.nGiftCount = 0;
            tGiftRecvList.aGiftInfo = new PROTO_GIFT_INFO_ACK[MAX_GIFT_RECVLIST];
            
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_GIFT_RECVLIST, out var cParser, 
                cContext.tStatInfo.nUserID);
            
            if (!bSuccess)
            {
                goto SEND_RESULT;
            }

            while (cParser.Peek())
            {
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].nnSRL = cParser.GetLong(1);
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].szType = cParser.GetString(2);
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].szNick = CBase64.Decode(cParser.GetString(3));
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].szGiveNick = CBase64.Decode(cParser.GetString(4));
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].szItemID = cParser.GetString(5);
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].szConfirmYN = cParser.GetString(6);
                CSharedMethod.ConvertToDateTime(cParser.GetString(7), out var dtRegDate);
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].tRegDate = (int) ((DateTimeOffset)dtRegDate).ToUnixTimeSeconds();
                CSharedMethod.ConvertToDateTime(cParser.GetString(8), out var dtExpDate);
                tGiftRecvList.aGiftInfo[tGiftRecvList.nGiftCount].tExpDate = (int) ((DateTimeOffset)dtExpDate).ToUnixTimeSeconds();
                
                tGiftRecvList.nGiftCount++;

                if (tGiftRecvList.nGiftCount == MAX_GIFT_RECVLIST)
                {
                    cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
                    cPacket.SetThirdClass(PROTOCOL_GIFT_RECVLIST_ACK);
                    cPacket.CopyToUserDataArea(tGiftRecvList);
                    g_pNetworkMgr.SendPacket(cContext, cPacket);
                }
            }

            if (tGiftRecvList.nGiftCount > 0)
            {
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
                cPacket.SetThirdClass(PROTOCOL_GIFT_RECVLIST_ACK);
                cPacket.CopyToUserDataArea(tGiftRecvList);
                g_pNetworkMgr.SendPacket(cContext, cPacket);
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_RECVLIST_END);
            cPacket.CopyToUserDataArea(null);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnGiftCount(CMMUserContext cContext, CPacket cPacket)
        {
            var tGiftCountAck = new PROTO_GIFT_COUNT_ACK();
            
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_GIFT_COUNT, out var cParser, 
                cContext.tStatInfo.nUserID);
            
            if (bSuccess && cParser.RowCount > 0)
            {
                tGiftCountAck.nRecv = cParser.GetInt(1);
            }

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_COUNT_ACK);
            cPacket.CopyToUserDataArea(tGiftCountAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }

        private static void OnGiftCountReturned(CMMUserContext cContext, CPacket cPacket)
        {
            var tGiftCountReturnedAck = new PROTO_GIFT_COUNT_RETURNED_ACK();
            tGiftCountReturnedAck.nRecv = 0;

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_GIFT_COUNT_RETURNED, out var cParser, 
                cContext.tStatInfo.nUserID);
            
            if (bSuccess && cParser.RowCount > 0)
            {
                tGiftCountReturnedAck.nRecv = cParser.GetInt(1);
            }

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_COUNT_RETURNED_ACK);
            cPacket.CopyToUserDataArea(tGiftCountReturnedAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnGiftTakeBack(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_GIFT_TAKE_BACK tGiftTakeBack = default;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGiftTakeBack) );
            
            var tGiftTakeBackAck = new PROTO_GIFT_TAKE_BACK_ACK();

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_RETURN_GIFT, out var cParser, 
                tGiftTakeBack.nnSRL, cContext.tStatInfo.nUserID);
            
            if (!bSuccess)
            {
                tGiftTakeBackAck.cResult = PROTO_GIFT_TAKE_BACK_ACK.E_ACK.DB_DOWN;
                goto SEND_RESULT;
            }

            if (cParser.RowCount == 0)
            {
                tGiftTakeBackAck.cResult = PROTO_GIFT_TAKE_BACK_ACK.E_ACK.NULL_DATA;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                tGiftTakeBackAck.cResult = cParser.Result switch
                {
                    -1 => PROTO_GIFT_TAKE_BACK_ACK.E_ACK.FAIL_TAKE_BACK,
                    -2 => PROTO_GIFT_TAKE_BACK_ACK.E_ACK.NO_SRL_USER,
                    -3 => PROTO_GIFT_TAKE_BACK_ACK.E_ACK.INVALID_STATE,
                    -4 => PROTO_GIFT_TAKE_BACK_ACK.E_ACK.FAIL_INSERT_ITEM,
                    -5 => PROTO_GIFT_TAKE_BACK_ACK.E_ACK.NOT_EXPIRED,
                    _ => PROTO_GIFT_TAKE_BACK_ACK.E_ACK.CRITICAL
                };
                goto SEND_RESULT;
            }

            tGiftTakeBackAck.cResult = PROTO_GIFT_TAKE_BACK_ACK.E_ACK.SUCCESS;
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GIFT_SECOND);
            cPacket.SetThirdClass(PROTOCOL_GIFT_TAKE_BACK_ACK);
            cPacket.CopyToUserDataArea(tGiftTakeBackAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }

        public static void OnPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_GIFT_CHECK:
                    using (new cProfile("GIFT_CHECK")) OnGiftCheck(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_POST:
                    using (new cProfile("GIFT_POST")) OnGiftPost(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_CONFIRM:
                    using (new cProfile("GIFT_CONFIRM")) OnGiftConfirm(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_RETURN:
                    using (new cProfile("GIFT_RETURN")) OnGiftReturn(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_RECONFIRM:
                    using (new cProfile("GIFT_CONFIRM")) OnGiftReconfirm(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_POSTLIST:
                    using (new cProfile("GIFT_POSTLIST")) OnGiftPostList(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_RECVLIST:
                    using (new cProfile("GIFT_RECVLIST")) OnGiftRecvList(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_COUNT:
                    using (new cProfile("GIFT_COUNT")) OnGiftCount(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_COUNT_RETURNED:
                    using (new cProfile("GIFT_COUNT_RETURNED")) OnGiftCountReturned(cContext, cPacket);
                    break;
                case PROTOCOL_GIFT_TAKE_BACK:
                    using (new cProfile("GIFT_TAKE_BACK")) OnGiftTakeBack(cContext, cPacket);
                    break;
            }
        }
    }
}