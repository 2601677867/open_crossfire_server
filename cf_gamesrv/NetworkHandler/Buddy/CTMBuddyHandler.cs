using System;
using System.Globalization;
using System.Reflection;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.SharedFolder;

using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.P_SZ;
using static DBGWMGR.E_GDBGW_DEFS;
using static Network.Assert.ProtocolAssert;

// ReSharper disable UseObjectOrCollectionInitializer
// ReSharper disable UnusedParameter.Local

namespace cf_gamesrv.NetworkHandler.Buddy
{
    public class CCTMBuddyHander : CBaseNetworkHandler
    {
        public static void OnClientPacket(CMMUserContext cContext, CPacket cPacket)
        {
            if (cContext.tStatInfo.nUserID == -1)
            {
                CServerLog.GetLogger().info("INVALID USN! cannot procceed mtc buddy handler - {0}", cContext.tStatInfo.nUserID);
                return;
            }

            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling("-OnClientPacket", 
                cPacket.GetFirstClass(), cPacket.GetBuddySecondClass());

            switch (cPacket.GetBuddySecondClass())
            {
                case PROTOCOL_NEW_BUDDY_SEARCH_USER:
                    OnCTMSearchUser(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_ADD_BUDDY:
                    OnCTMAddBuddy(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_ADD_BY_SEARCH:
                    OnCTMAddBySearch(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE:
                    OnCTMAddAgreeBuddy(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_BUDDY_REMOVE:
                    OnCTMRemoveBuddy(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_INVITE:
                    OnCTMInvite(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_INVITE_RESPONSE:
                    OnCTMInviteResponse(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_REQUEST_LOCATION:
                    OnCTMRequestUserLocation(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_BUDDY_GET_IDCARD:
                    OnCTMGetIDCard(cContext, cPacket);
                    break;
                // Chatting-related
                case PROTOCOL_NEW_BUDDY_CHAT_WHISPER:
                    OnCTMChatWhisper(cContext, cPacket);
                    break;
                // Post System
                case PROTOCOL_NEW_BUDDY_POST_SEND:
                    OnCTMPostSend(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_POST_DELETE:
                    OnCTMNewPostDelete(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_POST_GET_MESSAGE:
                    OnCTMNewPostGetMessage(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_POST_LIST_REQUEST:
                    OnCTMNewPostGetEntireList(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_POST_DELETE_ALL_REQUEST:
                    OnCTMNewPostDeleteAll(cContext, cPacket);
                    break;
                // Block System
                case PROTOCOL_NEW_BUDDY_BLOCK_LIST_REQUEST:
                    OnCTMBlockListRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_BLOCK:
                    OnCTMBlock(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_UNBLOCK:
                    OnCTMUnblock(cContext, cPacket);
                    break;
                // Chatting
                //case PROTOCOL_NEW_BUDDY_CLAN_CHAT:
                //    break;
                case PROTOCOL_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER:
                    OnCTMWhisperSearchUser(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_FRIEND_CHAT:
                    OnCTMFriendChat(cContext, cPacket);
                    break;
                default:
                    CServerLog.GetLogger().info("invalid client packet new second class! {0}", cPacket.GetBuddySecondClass());
                    // Do not log profile packet
                    break;
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnCTMGetIDCard(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_GET_IDCARD tGetIDCard = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGetIDCard) );
            
            var tIDCard = new PROTO_NEW_BUDDY_GET_IDCARD_RESULT();
            tIDCard.lUSN = tGetIDCard.lUSN;
            if (tGetIDCard.lUSN == -1)
            {
                CServerLog.GetLogger().info("get id card - cannot get usn from db - {0}", -1);
                tIDCard.eResult = PROTO_NEW_BUDDY_GET_IDCARD_RESULT.RESULT.CANNOT_GET_IDCARD;
            }
            else
            {
                var bSuccess = CServerDataManager.ExecuteGuildQuery(
                    QUERY_LOAD_BUDDY_IDCARD_CLAN_INFO, out var cParser,
                    tGetIDCard.lUSN);

                if (!bSuccess)
                {
                    CServerLog.GetLogger().error(
                        "get id card - query FAILED - cannot load guild info - {0}",
                        tGetIDCard.lUSN);
                    tIDCard.eResult = PROTO_NEW_BUDDY_GET_IDCARD_RESULT.RESULT.DBERROR;
                }
                else
                {
                    NativeUtil.strncpy(
                        ref tIDCard.tClan.aszClanName,
                        CBase64.Decode(cParser.GetString(1)),
                        SF_MAX_CLAN_NAME_LENGTH);
                    tIDCard.tClan.tClanMarkInfo.wMarkBGLayer = cParser.GetUShort(2);
                    tIDCard.tClan.tClanMarkInfo.wMarkOutLineLayer = cParser.GetUShort(3);
                    tIDCard.tClan.tClanMarkInfo.wMarkEventLayer = 0;
                    tIDCard.tClan.tClanMarkInfo.wMarkSymbolLayer = cParser.GetUShort(4);
                    tIDCard.eResult = PROTO_NEW_BUDDY_GET_IDCARD_RESULT.RESULT.SUCCESS;
                }
                
                bSuccess = CServerDataManager.ExecuteGameQuery(
                    QUERY_LOAD_BUDDY_IDCARD, out cParser,
                    tGetIDCard.lUSN);

                if (!bSuccess)
                {
                    CServerLog.GetLogger().error(
                        "get id card - query FAILED - cannot load id card - {0}",
                        tGetIDCard.lUSN);
                    tIDCard.eResult = PROTO_NEW_BUDDY_GET_IDCARD_RESULT.RESULT.DBERROR;
                }
                else
                {
                    if (cParser.RowCount != 1)
                    {
                        CServerLog.GetLogger().error(
                            "get id card - id card has now rows - {0}",
                            cParser.RowCount);
                        tIDCard.eResult = PROTO_NEW_BUDDY_GET_IDCARD_RESULT.RESULT.DBERROR;
                    }
                    else
                    {
                        NativeUtil.strncpy(
                            ref tIDCard.aszCallName,
                            CBase64.Decode(cParser.GetString(1)),
                            SF_MAX_CHARACTER_NAME_LENGTH);
                        tIDCard.nLevel = cParser.GetShort(2);
                    
                        tIDCard.eResult = PROTO_NEW_BUDDY_GET_IDCARD_RESULT.RESULT.SUCCESS;
                    }
                }
            }

            CServerLog.GetLogger().info("OnCTMGetIDCard - USN: {0}, get id card of: {1}",
                cContext.tStatInfo.nUserID, tGetIDCard.lUSN);
            
            var iSent = CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                PROTOCOL_NEW_BUDDY_BUDDY_GET_IDCARD_RESULT,
                tIDCard);
            
            CServerLog.GetLogger().info("id card of {0} send to {1} - {2}",
                tGetIDCard.lUSN, cContext.tStatInfo.nUserID, iSent);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMInviteResponse(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_INVITE_RESPONSE tInviteResponse = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tInviteResponse) );

            CServerLog.GetLogger().info("OnCTMInviteResponse - USN: {0}, inviter: {1}, invitee: {2}, result: {3}",
                cContext.tStatInfo.nUserID, tInviteResponse.lInviterUsn,
                tInviteResponse.lInviteeUsn, tInviteResponse.eResult);
            
            CBuddyRelayClient.GetInstance().SendOrRoutePacket(tInviteResponse.lInviterUsn,
                PROTOCOL_NEW_BUDDY_INVITE_RESPONSE_RESULT, tInviteResponse);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMFriendChat(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_FRIEND_CHAT tFriendChat = default;
            if (cPacket.CopyFromUserDataAreaRanged(ref tFriendChat) <= 0)
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_FRIEND_CHAT! USN: {0}",
                    cContext.tStatInfo.nUserID);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
            }
            
            tFriendChat.lUSN = cContext.tStatInfo.nUserID;
            NativeUtil.strncpy(ref tFriendChat.aszSenderCallName, cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            
            CServerLog.GetLogger().info("OnCTMFriendChat - sender: {0}, {1}, chat: {2}, len: {3}",
                tFriendChat.lUSN, 
                NativeUtil.BArrToStr(tFriendChat.aszSenderCallName),
                NativeUtil.BArrToStr(tFriendChat.aszMessage), 
                tFriendChat.iMessageLength);

            var tFriendChatRet = new PROTO_NEW_BUDDY_FRIEND_CHAT_RESULT();
            
            if (NativeUtil.strlen(tFriendChat.aszSenderCallName) != 0)
            {
                var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
                if (ci != null)
                {
                    var bRequireRelay = false;
                    foreach (var buddy in ci.aMyBuddies)
                    {
                        var ciTarget = CLocalBuddySystem.GetInstance().GetClientInfo(buddy.lUSN);
                        if (ciTarget != null)
                        {
                            CBuddyUtil.SendMTCPacketToLocalClient(
                                ciTarget.iClientKey,
                                PROTOCOL_NEW_BUDDY_FRIEND_CHAT,
                                tFriendChat);
                        }
                        else
                        {
                            bRequireRelay = true;
                        }
                    }

                    if (bRequireRelay)
                    {
                        CBuddyRelayClient.GetInstance().SendMTRPacket(
                            PROTOCOL_NEW_BUDDY_FRIEND_CHAT,
                            tFriendChat);
                    }
                }
                else
                {
                    CServerLog.GetLogger().error("ci is NULL!");
                    tFriendChatRet.eResult = PROTO_NEW_BUDDY_FRIEND_CHAT_RESULT.RESULT.FAILED;
                }
            }
            else
            {
                tFriendChatRet.eResult = PROTO_NEW_BUDDY_FRIEND_CHAT_RESULT.RESULT.FAILED;
            }

            CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                PROTOCOL_NEW_BUDDY_FRIEND_CHAT_RESULT,
                tFriendChatRet);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnCTMRemoveBuddy(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_REMOVE tRemove = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRemove) );
            
            CServerLog.GetLogger().info("OnCTMRemoveBuddy - remover: {0}, target: {1}",
                cContext.tStatInfo.nUserID, tRemove.lUSN);
            
            var tRemoveRet = new PROTO_NEW_BUDDY_REMOVE_RESULT();
            tRemoveRet.lUSN = tRemove.lUSN;
            
            var ciTarget = CLocalBuddySystem.GetInstance().GetClientInfo(tRemove.lUSN);

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_REMOVE_BUDDY, out _,
                cContext.tStatInfo.nUserID, tRemove.lUSN);
            if (bSuccess)
            {
                var ciRemover = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
                if (ciRemover != null)
                {
                    var iIndex = ciRemover.aMyBuddies.FindIndex(x => x.lUSN == tRemove.lUSN);
                    if (iIndex != -1)
                    {
                        ciRemover.aMyBuddies.RemoveAt(iIndex);
                    }
                    else
                    {
                        tRemoveRet.eResult = PROTO_NEW_BUDDY_REMOVE_RESULT.RESULT.NOT_FOUND_IN_BUDDY_LIST;
                        CServerLog.GetLogger().error("buddy {0} not found from remover {1}'s buddies", 
                            tRemove.lUSN, cContext.tStatInfo.nUserID);
                    }
                }
                else
                {
                    tRemoveRet.eResult = PROTO_NEW_BUDDY_REMOVE_RESULT.RESULT.CANNOT_GET_REMOVER_CI;
                    CServerLog.GetLogger().error("cannot get remover's buddies - USN: {0}", cContext.tStatInfo.nUserID);
                }

                // if is in this server, remove it
                /*if (ciTarget != null)
                {
                    var iIndex = ciTarget.aMyBuddies.FindIndex(x => x.lUSN == cContext.tStatInfo.lUSN);
                    if (iIndex != -1)
                    {
                        ciTarget.aMyBuddies.RemoveAt(iIndex);
                    }
                    else
                    {
                        tRemoveRet.eResult = BUDDY_PK.PROTO_NEW_BUDDY_REMOVE_RESULT.RESULT.NOT_FOUND_IN_BUDDY_LIST;
                        CServerLog.GetLogger().error("remover {0} not found from buddy {1}'s buddies", 
                            tRemove.lUSN, cContext.tStatInfo.lUSN);
                    }
                }*/
            }

            CBuddyUtil.SendMTCPacketToLocalClient(
                cContext, PROTOCOL_NEW_BUDDY_BUDDY_REMOVE_RESULT, tRemoveRet);

            if (tRemoveRet.eResult == PROTO_NEW_BUDDY_REMOVE_RESULT.RESULT.SUCCESS)
            {
                var tRemoveNty = new PROTO_NEW_BUDDY_REMOVED();
                tRemoveNty.lUSN = cContext.tStatInfo.nUserID;
                NativeUtil.strncpy(ref tRemoveNty.aszCallName, cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);

                /*int iSentToClient;
                if (ciTarget != null 
                    && ciTarget.aMyBuddies.FindIndex(x => x.lUSN == cContext.tStatInfo.nUserID && x.bAccepted) != -1
                    )
                {
                    iSentToClient = CBuddyUtil.SendMTCPacketToLocalClient(
                    ciTarget.iClientKey, PROTOCOL_NEW_BUDDY_BUDDY_REMOVED, tRemoveNty);
                }
                else
                {
                    iSentToClient = CBuddyRelayClient.GetInstance().SendOrRoutePacket(
                        tRemove.lUSN, PROTOCOL_NEW_BUDDY_BUDDY_REMOVED, tRemoveNty);
                }*/
                
                var iSentToClient = CBuddyRelayClient.GetInstance().SendOrRoutePacket(
                    tRemove.lUSN, PROTOCOL_NEW_BUDDY_BUDDY_REMOVED, tRemoveNty);
                
                CServerLog.GetLogger().info("notify to removed user - remover: {0}, target: {1}, sent: {2}",
                    cContext.tStatInfo.nUserID, tRemove.lUSN, iSentToClient);
            }

            var tRemoveRetRelay = new PROTO_NEW_BUDDY_REMOVE_RESULT_RELAY();
            tRemoveRetRelay.eResult = tRemoveRet.eResult;
            tRemoveRetRelay.lRemovedUSN = tRemoveRet.lUSN;
            tRemoveRetRelay.lRemoverUSN = cContext.tStatInfo.nUserID;
            var iSentToRelay = CBuddyRelayClient.GetInstance().SendMTRPacket(
                PROTOCOL_NEW_BUDDY_BUDDY_REMOVE_RESULT,
                tRemoveRetRelay);
            
            CServerLog.GetLogger().info("notify to relay - remover: {0}, target: {1}, sent: {2}",
                cContext.tStatInfo.nUserID, tRemove.lUSN, iSentToRelay);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMAddAgreeBuddy(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_ADD_AGREE tAddAgree = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tAddAgree) );
            
            var tAddAgreeRet = new PROTO_NEW_BUDDY_ADD_AGREE_RESULT();

            if (DeletePost(cContext, tAddAgree.lPostSrl, false) !=
                PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT.SUCCESS)
            {
                CServerLog.GetLogger().error("post srl {0} not exists! illegal add agree budy request! usn {1}",
                    tAddAgree.lPostSrl, cContext.tStatInfo.nUserID);
                tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.UNKNOWN_ERROR;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT,
                    tAddAgreeRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                CServerLog.GetLogger().info("no BUDDY_FRIENDS exists! - USN: {0}", cContext.tStatInfo.nUserID);
                tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.UNKNOWN_ERROR;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT,
                    tAddAgreeRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var chAgree = 'N';
            if (tAddAgree.byAccepted != 0) chAgree = 'Y';
            
            CServerLog.GetLogger().info("OnCTMAddAgreeBuddy - adder: {0}, addee: {1}, agree: {2}", 
                cContext.tStatInfo.nUserID, tAddAgree.lUSN, chAgree);
           
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_ACCEPT_BUDDY, out var cParser,
                cContext.tStatInfo.nUserID, tAddAgree.lUSN, chAgree);

            if (!bSuccess)
            {
                CServerLog.GetLogger().info(
                    "PROTO_NEW_BUDDY_ADD_AGREE_RESULT::DB_ERROR - adder: {0}, addee: {1}, agree: {2}",
                    cContext.tStatInfo.nUserID, tAddAgree.lUSN, chAgree);
                tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.DB_ERROR;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT,
                    tAddAgreeRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var cMyBuddyClientInfo = new LOCAL_BUDDY_INFO();

            if (!CLocalBuddySystem.GetInstance().GetUserInfoFromDB(
                tAddAgree.lUSN,
                ref cMyBuddyClientInfo))
            {
                CServerLog.GetLogger().info(
                    "cannot find adder info from db! - USN: {0}",
                    tAddAgree.lUSN);
                tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.UNKNOWN_ERROR;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT,
                    tAddAgreeRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            tAddAgreeRet.tTargetInfo.byAccepted = tAddAgree.byAccepted;
            tAddAgreeRet.tTargetInfo.lUSN = tAddAgree.lUSN;
            tAddAgreeRet.tTargetInfo.byLevel = (byte)cMyBuddyClientInfo.iLevel;
            tAddAgreeRet.tTargetInfo.tUserDetailInfo.wFameGrade = 0;
            NativeUtil.strncpy(ref tAddAgreeRet.tTargetInfo.aszCallName, cMyBuddyClientInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            if (!string.IsNullOrEmpty(cMyBuddyClientInfo.szClanID))
                tAddAgreeRet.tTargetInfo.lClanKey = Convert.ToInt64(cMyBuddyClientInfo.szClanID);
            if (!string.IsNullOrEmpty(cContext.tStatInfo.szClanID))
                tAddAgreeRet.tMyInfo.lClanKey = Convert.ToInt64(cContext.tStatInfo.szClanID);

            switch (cParser.Result)
            {
                case 1:
                    tAddAgreeRet.tMyInfo.byAccepted = tAddAgree.byAccepted;
                    tAddAgreeRet.tMyInfo.lUSN = cContext.tStatInfo.nUserID;
                    tAddAgreeRet.tMyInfo.byLevel = (byte) cContext.tStatInfo.nLevel;
                    NativeUtil.strncpy(ref tAddAgreeRet.tMyInfo.aszCallName, cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                    tAddAgreeRet.tMyInfo.tUserDetailInfo = ci.tUserDetailInfo;
                    tAddAgreeRet.tMyInfo.tUserDetailInfo.wFameGrade = 0;
                    
                    var loc = CLocalBuddySystem.GetInstance().GetClientLocationInfo(cContext.tStatInfo.nUserID);
                    if (loc != null)
                    {
                        tAddAgreeRet.tMyInfo.tLocation.byServerNo = loc.Value.tNewLocation.byServerNo;
                        tAddAgreeRet.tMyInfo.tLocation.byChannelNo = loc.Value.tNewLocation.byChannelNo;
                        tAddAgreeRet.tMyInfo.tLocation.byRoomNo = loc.Value.tNewLocation.byRoomNo;
                    }
                    else
                    {
                        tAddAgreeRet.tMyInfo.tLocation.byServerNo = -11;
                        tAddAgreeRet.tMyInfo.tLocation.byChannelNo = -11;
                        tAddAgreeRet.tMyInfo.tLocation.byRoomNo = -11;
                        CServerLog.GetLogger().error("cannot get addee {0} loc!", cContext.tStatInfo.nUserID);
                    }

                    if (tAddAgree.byAccepted != 0)
                    {
                        var tAddeeLoc = CLocalBuddySystem.GetInstance().GetClientLocationInfo(tAddAgree.lUSN);
                        if (tAddeeLoc != null)
                        {
                            tAddAgreeRet.tTargetInfo.tLocation.byServerNo = tAddeeLoc.Value.tNewLocation.byServerNo;
                            tAddAgreeRet.tTargetInfo.tLocation.byChannelNo = tAddeeLoc.Value.tNewLocation.byChannelNo;
                            tAddAgreeRet.tTargetInfo.tLocation.byRoomNo = tAddeeLoc.Value.tNewLocation.byRoomNo;
                        }
                        else
                        {
                            tAddAgreeRet.tTargetInfo.tLocation.byServerNo = -2;
                            tAddAgreeRet.tTargetInfo.tLocation.byChannelNo = -2;
                            tAddAgreeRet.tTargetInfo.tLocation.byRoomNo = -2;
                            CBuddyUtil.RequestPosToRelay(cContext.tStatInfo.nUserID, tAddAgree.lUSN, 1);
                        }

                        var ciAddee = CLocalBuddySystem.GetInstance().GetClientInfo(tAddAgree.lUSN);
                        
                        var iIndex = ci.aMyBuddies.FindIndex(x => x.lUSN == tAddAgree.lUSN);
                        if (iIndex != -1)
                        {
                            ci.aMyBuddies[iIndex].bAccepted = true;
                        }
                        else
                        {
                            ci.aMyBuddies.Add(new CMyBuddyClientInfo()
                            {
                                bAccepted = true,
                                lUSN = tAddAgree.lUSN
                            });
                        }

                        // user is at this server, add to buddy list
                        if (ciAddee != null)
                        {
                            iIndex = ciAddee.aMyBuddies.FindIndex(x => x.lUSN == cContext.tStatInfo.nUserID);
                            if (iIndex != -1)
                            {
                                ciAddee.aMyBuddies[iIndex].bAccepted = true;
                            }
                            else
                            {
                                ciAddee.aMyBuddies.Add(new CMyBuddyClientInfo()
                                {
                                    bAccepted = true,
                                    lUSN = cContext.tStatInfo.nUserID
                                });
                            }
                        }
                    }
                    else
                    {
                        tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.REFUSED;
                    }

                    var iSucceed = CBuddyRelayClient.GetInstance().SendMTRPacket(
                        PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT, tAddAgreeRet);
                    CServerLog.GetLogger().info("send add agree result to relay, addee: {0}, succeed: {1}",
                        cContext.tStatInfo.nUserID, iSucceed);
                    
                    break;
                case 2:
                    tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.NOT_EXIST;
                    CServerLog.GetLogger().error(
                        "PROTO_NEW_BUDDY_ADD_AGREE_RESULT::NOT_EXIST - adder: {0}, addee: {1}, agree: {2}",
                        cContext.tStatInfo.nUserID, tAddAgree.lUSN, chAgree);
                    break;
                case 3:
                    tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.ALREADY_BUDDY;
                    CServerLog.GetLogger().error(
                        "PROTO_NEW_BUDDY_ADD_AGREE_RESULT::ALREADY_BUDDY - adder: {0}, addee: {1}, agree: {2}",
                        cContext.tStatInfo.nUserID, tAddAgree.lUSN, chAgree);
                    break;
                case 100:
                    tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.TOO_MUCH_BUDDY;
                    CServerLog.GetLogger().error(
                        "PROTO_NEW_BUDDY_ADD_AGREE_RESULT::TOO_MUCH_BUDDY - adder: {0}, addee: {1}, agree: {2}",
                        cContext.tStatInfo.nUserID, tAddAgree.lUSN, chAgree);
                    break;
                default:
                    tAddAgreeRet.eResult = PROTO_NEW_BUDDY_ADD_AGREE_RESULT.RESULT.UNKNOWN_ERROR;
                    CServerLog.GetLogger().error(
                        "PROTO_NEW_BUDDY_ADD_AGREE_RESULT::DB_ERROR - adder: {0}, addee: {1}, agree: {2}",
                        cContext.tStatInfo.nUserID, tAddAgree.lUSN, chAgree);
                    break;
            }
            
            CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT,
                tAddAgreeRet);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMWhisperSearchUser(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER tWhisperSearch = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tWhisperSearch) );
            
            tWhisperSearch.lRequesterUSN = cContext.tStatInfo.nUserID;
            
            var tWhisperSearchRet = new PROTO_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT();
            
            var szSearch = NativeUtil.BArrToStr(tWhisperSearch.aszCallName);
            CServerLog.GetLogger().info(
                "OnCTMWhisperSearchUser USN: {0}, target {1}",
                cContext.tStatInfo.nUserID, szSearch);

            if (string.IsNullOrEmpty(szSearch))
            {
                tWhisperSearchRet.eResult = PROTO_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT.RESULT.USER_NOT_EXIST;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT,
                    tWhisperSearchRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            tWhisperSearchRet.aszCallName = tWhisperSearch.aszCallName;

            var lRecverUSN = CBuddyUtil.FindUSNByCallName(szSearch);
            if (lRecverUSN == -1)
            {
                tWhisperSearchRet.eResult = PROTO_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT.RESULT.USER_NOT_EXIST;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT,
                    tWhisperSearchRet);
                CServerLog.GetLogger().error("cannot usn PROTOCOL_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT! USN: {0}", lRecverUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var ciRecver = CLocalBuddySystem.GetInstance().GetClientInfo(lRecverUSN);
            var bLocked = false;
            if (ciRecver != null)
            {
                var cRecverContext = CMainServer.GetNetworkManager().GetSocketContext(ciRecver.iClientKey);
                if (cRecverContext.tStatInfo.tUserSetting.bRejectWhisper &&
                    ciRecver.aMyBuddies.FindIndex(x => x.lUSN == cContext.tStatInfo.nUserID && x.bAccepted) == -1)
                {
                    bLocked = true;
                }

                tWhisperSearchRet.eResult = bLocked ?
                    PROTO_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT.RESULT.USER_NOT_EXIST : 
                    PROTO_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT.RESULT.SUCCESS;

                // send only if the player is currently at this server
                // or else send to relay request
                CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER_RESULT,
                    tWhisperSearchRet);
            }
            else
            {
                CBuddyRelayClient.GetInstance().SendMTRPacket(
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_SEARCH_USER,
                    tWhisperSearch);
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMRequestUserLocation(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_USER_LOCATION_REQUEST tLocationReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tLocationReq) );
            
            CServerLog.GetLogger().info(
                "OnCTMRequestUserLocation USN: {0}, target {1}",
                cContext.tStatInfo.nUserID, tLocationReq.lTargetUSN);
            
            var iRet = CBuddyUtil.RequestPosToRelay(cContext.tStatInfo.nUserID, tLocationReq.lTargetUSN, tLocationReq.eReason);
            CServerLog.GetLogger().info("loc requested: {0}", iRet);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMChatWhisper(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_CHAT_WHISPER tChatWhisper = default;

            if (cPacket.CopyFromUserDataAreaRanged(ref tChatWhisper) <= 0)
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_CHAT_WHISPER! USN: {0}", cContext.tStatInfo.nUserID);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            tChatWhisper.lSenderUSN = cContext.tStatInfo.nUserID;
            tChatWhisper.tAchieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
            tChatWhisper.byCallNameColorIndex = (byte)cContext.tStatInfo.m_eNameColor;
            tChatWhisper.byChattingColorIndex = (byte)cContext.tStatInfo.m_eChattingColor;

            var szSender = NativeUtil.BArrToStr(tChatWhisper.aszSenderCallName);
            var szRecver = NativeUtil.BArrToStr(tChatWhisper.aszRecverCallName);
            var szContent = NativeUtil.BArrToStr(tChatWhisper.aszContent);
            CServerLog.GetLogger().info(
                "OnCTMChatWhisper - sender: {0}, recver: {1}, whisper: {2}, len: {3}",
                szSender, szRecver, szContent, tChatWhisper.iMessageLength);

            var tChatWhisperRet = new PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT();
            if (string.IsNullOrEmpty(szSender))
            {
                tChatWhisperRet.eResult = PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT.RESULT.FAILED;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_RESULT,
                    tChatWhisperRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            tChatWhisperRet.aszRecverCallName = tChatWhisper.aszRecverCallName;
            tChatWhisperRet.bySeq = tChatWhisper.bySeq;

            var lRecverUSN = CBuddyUtil.FindUSNByCallName(szRecver);
            if (lRecverUSN == -1)
            {
                tChatWhisperRet.eResult = PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT.RESULT.FAILED;
                CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_RESULT,
                    tChatWhisperRet);
                CServerLog.GetLogger().error("cannot usn PROTOCOL_NEW_BUDDY_CHAT_WHISPER! USN: {0}", lRecverUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var ciRecver = CLocalBuddySystem.GetInstance().GetClientInfo(lRecverUSN);
            var bBlocked = false;
            if (ciRecver != null)
            {
                var cRecverContext = CMainServer.GetNetworkManager().GetSocketContext(ciRecver.iClientKey);
                if (cRecverContext.tStatInfo.tUserSetting.bRejectWhisper &&
                    ciRecver.aMyBuddies.FindIndex(x => x.lUSN == cContext.tStatInfo.nUserID && x.bAccepted) == -1)
                {
                    bBlocked = true;
                }

                tChatWhisperRet.eResult = bBlocked ?
                    PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT.RESULT.FAILED : 
                    PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT.RESULT.SUCCESS;

                // send only if the player is currently at this server
                // or else send to relay request
                CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_RESULT,
                    tChatWhisperRet);
            }
            
            CBuddyRelayClient.GetInstance().SendOrRoutePacket(lRecverUSN,
                PROTOCOL_NEW_BUDDY_CHAT_WHISPER, tChatWhisper, tChatWhisper.GetSize());
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMSearchUser(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_SEARCH_USER tSearchUser = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tSearchUser) );
            
            var szTarget = NativeUtil.BArrToStr(tSearchUser.aszTarget);

            CServerLog.GetLogger().info("OnCTMSearchUser - from USN: {0}, target: {1}", 
                cContext.tStatInfo.nUserID, szTarget);
            
            var tSearchUserRet = new PROTO_NEW_BUDDY_SEARCH_USER_RESULT();

            tSearchUserRet.aszCallName = tSearchUser.aszTarget;

            var bRequireRelay = false;
            var lTargetUSN = CBuddyUtil.FindUSNByCallName(szTarget);
            if (lTargetUSN == -1)
            {
                tSearchUserRet.eResult = PROTO_NEW_BUDDY_SEARCH_USER_RESULT.RESULT.DB_NOT_EXIST;
            }
            else
            {
                var ci = CLocalBuddySystem.GetInstance().GetClientInfo(lTargetUSN);
                if (ci != null)
                {
                    tSearchUserRet.eResult = PROTO_NEW_BUDDY_SEARCH_USER_RESULT.RESULT.USER_FOUND;
                    NativeUtil.strncpy(ref tSearchUserRet.aszCallName, ci.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                    tSearchUserRet.lUSN = ci.lUSN;
                    tSearchUserRet.byLevel = (byte)ci.iLevel;
                    NativeUtil.strncpy(ref tSearchUserRet.aszClanID, ci.szClanID, MAX_CLANID_LENGTH);
                    tSearchUserRet.byOnline = ci.tLocation.tNewLocation.byServerNo >= 0 ? (byte)1 : (byte)0;
                }
                else
                {
                    bRequireRelay = true;
                    CBuddyUtil.RequestPosToRelay(cContext.tStatInfo.nUserID, lTargetUSN, 2);
                }
            }

            if (!bRequireRelay)
            {
                CBuddyUtil.SendMTCPacketToLocalClient(cContext, 
                    PROTOCOL_NEW_BUDDY_SEARCH_USER_RESULT, tSearchUserRet);
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMInvite(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_INVITE tInvite = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tInvite) );
            
            var tInviteRet = new PROTO_NEW_BUDDY_INVITE_RESULT();
            var tInvited = new PROTO_NEW_BUDDY_INVITED();

            CServerLog.GetLogger().info("OnCTMInvite - USN: {0}, invitee: {1}",
                cContext.tStatInfo.nUserID, tInvite.lInviteeUSN);
            
            tInviteRet.lInviteeUSN = tInvite.lInviteeUSN;

            var bFail = false;

            if (cContext.tStatInfo.nChannelID >= 0 && cContext.tStatInfo.nRoomID >= 0)
            {
                var cRoom = CRoomManager.GetRoomInfo(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
                if (cRoom.m_nCurrentPlayerCount == cRoom.m_nRoomMaxPlayer)
                {
                    bFail = true;
                    
                }
                else
                {
                    NativeUtil.strncpy(ref tInvited.aszRoomPW, cRoom.m_szPassword, MM_ROOM_PW_MAXLENGTH);
                }
            }

            var bIsClanServer = CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER;
            if (!bFail)
            {
                tInvited.lInviterUSN = cContext.tStatInfo.nUserID;
                NativeUtil.strncpy(ref tInvited.aszCallName, cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                tInvited.lInviteeUSN = tInvite.lInviteeUSN;
                tInvited.byIsClanServer = bIsClanServer ? (byte)1 : (byte)0;
                tInvited.tLocation.byServerNo = (sbyte) cContext.tStatInfo.nServerID;
                tInvited.tLocation.byChannelNo = (sbyte) cContext.tStatInfo.nChannelID;
                tInvited.tLocation.byRoomNo = (sbyte) cContext.tStatInfo.nRoomID;
                
                tInviteRet.eResult = PROTO_NEW_BUDDY_INVITE_RESULT.RESULT.SUCCESS;
                var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tInvite.lInviteeUSN);
                if (ci != null)
                {
                    if (bIsClanServer && !ci.IsClanMember())
                    {
                        tInviteRet.eResult = PROTO_NEW_BUDDY_INVITE_RESULT.RESULT.CLAN_SERVER_LIMIT;
                    }
                    else if (ci.aMyBuddies.FindIndex(x => x.lUSN == cContext.tStatInfo.nUserID) == -1)
                    {
                        tInviteRet.eResult = PROTO_NEW_BUDDY_INVITE_RESULT.RESULT.NOT_YOUR_FRIEND;
                    }
                    
                    if (tInviteRet.eResult == PROTO_NEW_BUDDY_INVITE_RESULT.RESULT.SUCCESS)
                    {
                        CBuddyUtil.SendMTCPacketToLocalClient(
                            ci.iClientKey, PROTOCOL_NEW_BUDDY_INVITED,
                            tInvited);
                    }
                    
                    CBuddyUtil.SendMTCPacketToLocalClient(
                        cContext, PROTOCOL_NEW_BUDDY_INVITE_RESULT,
                        tInviteRet);
                }
                else
                {
                    CBuddyRelayClient.GetInstance().SendMTRPacket(PROTOCOL_NEW_BUDDY_INVITED, tInvited);
                }
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMAddBySearch(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_ADD tAddBuddyReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tAddBuddyReq) );
            
            var szTarget = NativeUtil.BArrToStr(tAddBuddyReq.aszTarget);

            CServerLog.GetLogger().info("OnCTMAddBySearch - from USN: {0}, target: {1}", cContext.tStatInfo.nUserID, szTarget);
            CBuddyUtil.AddBuddy(cContext, szTarget, true);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMAddBuddy(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_ADD tAddBuddyReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tAddBuddyReq) );
            
            var szTarget = NativeUtil.BArrToStr(tAddBuddyReq.aszTarget);

            CServerLog.GetLogger().info("OnCTMAddBuddy - {0}", szTarget);
            CBuddyUtil.AddBuddy(cContext, szTarget, true);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMUnblock(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            if (!cContext.tStatInfo.bBlockListCached && !CServerDataManager.LoadBuddyBlockList(cContext))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            PROTO_NEW_BUDDY_UNBLOCK tUnblock = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tUnblock) );
            
            var tUnblockRet = new PROTO_NEW_BUDDY_UNBLOCK_RESULT();
            var szUnblockUser = NativeUtil.BArrToStr(tUnblock.aszCallName);
            
            CServerLog.GetLogger().info("OnCTMUnblock - usn {0} unblock user: {1}", cContext.tStatInfo.nUserID, szUnblockUser);
            tUnblockRet.aszCallName = tUnblock.aszCallName;
            
            if (cContext.tStatInfo.nUserID == -1)
            {
                tUnblockRet.eResult = PROTO_NEW_BUDDY_UNBLOCK_RESULT.RESULT.CANNOT_GET_CI;
            }
            else
            {
                var lTargetUSN = CBuddyUtil.FindUSNByCallName(szUnblockUser);
                if (lTargetUSN == -1)
                {
                    tUnblockRet.eResult = PROTO_NEW_BUDDY_UNBLOCK_RESULT.RESULT.NO_SUCH_USER;
                }
                else if (lTargetUSN == cContext.tStatInfo.nUserID)
                {
                    tUnblockRet.eResult = PROTO_NEW_BUDDY_UNBLOCK_RESULT.RESULT.CANNOT_BLOCK_SELF;
                }
                else if (!cContext.tStatInfo.dBlockList.ContainsKey(lTargetUSN))
                {
                    tUnblockRet.eResult = PROTO_NEW_BUDDY_UNBLOCK_RESULT.RESULT.NAME_IS_NOT_IN_SERVER;
                }
                else
                {
                    var bSuccess = CServerDataManager.ExecuteGameQuery(
                        QUERY_DELETE_USER_BLOCK, out _,
                        cContext.tStatInfo.nUserID, lTargetUSN);

                    if (bSuccess)
                    {
                        cContext.tStatInfo.dBlockList.Remove(lTargetUSN);
                        
                        tUnblockRet.eResult = PROTO_NEW_BUDDY_UNBLOCK_RESULT.RESULT.SUCCESS;
                        CServerLog.GetLogger().info("usn {0} successfully unblocked callname: {1}, USN: {2}",
                            cContext.tStatInfo.nUserID, szUnblockUser, lTargetUSN);
                    }
                    else
                    {
                        CServerLog.GetLogger().error("cannot unblock - myUSN: {0}, unblock callname: {1}, unblock USN: {2}",
                            cContext.tStatInfo.nUserID, szUnblockUser, lTargetUSN);
                        tUnblockRet.eResult = PROTO_NEW_BUDDY_UNBLOCK_RESULT.RESULT.EXECUTE_QUERY_FAIL;
                    }
                }
            }
            
            var iResult = CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_UNBLOCK_RESULT, tUnblockRet);
            CServerLog.GetLogger().info("unblock result send to {0} - result: {1}", cContext.tStatInfo.nUserID, iResult);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnCTMBlock(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            if (!cContext.tStatInfo.bBlockListCached && !CServerDataManager.LoadBuddyBlockList(cContext))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            PROTO_NEW_BUDDY_BLOCK tBlock = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tBlock) );
            
            var tBlockRet = new PROTO_NEW_BUDDY_BLOCK_RESULT();
            var szBlockUser = NativeUtil.BArrToStr(tBlock.aszCallName);

            CServerLog.GetLogger().info("OnCTMBlock - usn {0} block user: {1}", cContext.tStatInfo.nUserID, szBlockUser);
            tBlockRet.aszCallName = tBlock.aszCallName;
            
            if (cContext.tStatInfo.nUserID == -1)
            {
                tBlockRet.eResult = PROTO_NEW_BUDDY_BLOCK_RESULT.RESULT.CANNOT_GET_CI;
                CServerLog.GetLogger().error("cannot get ci from USN: {0}", cContext.tStatInfo.nUserID);
            }
            else
            {
                var lTargetUSN = CBuddyUtil.FindUSNByCallName(szBlockUser);
                if (lTargetUSN == -1)
                {
                    tBlockRet.eResult = PROTO_NEW_BUDDY_BLOCK_RESULT.RESULT.NO_SUCH_USER;
                }
                else if (lTargetUSN == cContext.tStatInfo.nUserID)
                {
                    tBlockRet.eResult = PROTO_NEW_BUDDY_BLOCK_RESULT.RESULT.CANNOT_BLOCK_SELF;
                }
                else if (cContext.tStatInfo.dBlockList.Count >= 100)
                {
                    tBlockRet.eResult = PROTO_NEW_BUDDY_BLOCK_RESULT.RESULT.BLOCK_LIST_FULL;
                }
                else if (cContext.tStatInfo.dBlockList.ContainsKey(lTargetUSN))
                {
                    tBlockRet.eResult = PROTO_NEW_BUDDY_BLOCK_RESULT.RESULT.ALREADY_EXISTS;
                }
                else
                {
                    var bSuccess = CServerDataManager.ExecuteGameQuery(
                        QUERY_INSERT_USER_BLOCK, out _,
                        cContext.tStatInfo.nUserID, lTargetUSN);

                    if (bSuccess)
                    {
                        cContext.tStatInfo.dBlockList[lTargetUSN] = szBlockUser;
                        
                        tBlockRet.eResult = PROTO_NEW_BUDDY_BLOCK_RESULT.RESULT.SUCCESS;
                        CServerLog.GetLogger().info("usn {0} successfully blocked callname: {1}, USN: {2}",
                            cContext.tStatInfo.nUserID, szBlockUser, lTargetUSN);
                    }
                    else
                    {
                        CServerLog.GetLogger().error("cannot block - myUSN: {0}, block callname: {1}, block USN: {2}",
                            cContext.tStatInfo.nUserID, szBlockUser, lTargetUSN);
                        tBlockRet.eResult = PROTO_NEW_BUDDY_BLOCK_RESULT.RESULT.EXECUTE_QUERY_FAIL;
                    }
                }
            }

            var iResult = CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_BLOCK_RESULT, tBlockRet);
            CServerLog.GetLogger().info("block result send to {0} - result: {1}", cContext.tStatInfo.nUserID, iResult);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnCTMBlockListRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            CServerLog.GetLogger().info("OnCTMBlockListRequest - USN: {0}", cContext.tStatInfo.nUserID);
            if (!cContext.tStatInfo.bBlockListCached && !CServerDataManager.LoadBuddyBlockList(cContext)) return;
            
            var tResult = new PROTO_NEW_BUDDY_BLOCK_LIST_RESULT();
            tResult.aBlockList = new CALLNAME[100];
                
            var nCount = 0;
            foreach (var block in cContext.tStatInfo.dBlockList)
            {
                NativeUtil.strncpy(ref tResult.aBlockList[nCount].aszCallName, block.Value, SF_MAX_CHARACTER_NAME_LENGTH);
                    
                nCount++;
            }

            tResult.iBlockCount = nCount;
            CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_BLOCK_LIST_RESULT, tResult, 
                4 + SF_MAX_CHARACTER_NAME_LENGTH * tResult.iBlockCount);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT DeletePost(CMMUserContext cContext, long lPostSrl, bool bSendResult)
        {
            var tDeleteRet = new PROTO_NEW_BUDDY_POST_DELETE_RESULT();
            tDeleteRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT.SUCCESS;
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USER_POST_UPDATE, out var cParser,
                cContext.tStatInfo.nUserID, lPostSrl, 'D');

            if (bSuccess && cParser.Result == 1)
            {
                if (cParser.Result == 1)
                {
                    tDeleteRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT.SUCCESS;
                }
                else
                {
                    if (cParser.Result == -3)
                        tDeleteRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT.FAIL_3;
                    else if (cParser.Result == -2)
                        tDeleteRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT.FAIL_2;
                    else
                        tDeleteRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT.UNKNOWNERROR;
                    CServerLog.GetLogger().error("cannot delete post - USN: {0}, ret: {1}",
                        cContext.tStatInfo.nUserID, cParser.Result);
                }
            }
            else
            {
                tDeleteRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_RESULT.RESULT.FAIL_2;
            }

            if (bSendResult)
            {
                var iResult = CBuddyUtil.SendMTCPacketToLocalClient(cContext,
                    PROTOCOL_NEW_BUDDY_POST_DELETE_RESULT, tDeleteRet);
                CServerLog.GetLogger().info("send post delete result to {0} - {1}", cContext.tStatInfo.nUserID, iResult);
            }

            return tDeleteRet.eResult;
        }

        private static void OnCTMNewPostDelete(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_POST_DELETE tReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReq) );
            
            CServerLog.GetLogger().info("OnCTMNewPostDelete - USN: {0}, postsrl: {1}", 
                cContext.tStatInfo.nUserID, tReq.lPostSrl);

            DeletePost(cContext, tReq.lPostSrl, true);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnCTMNewPostDeleteAll(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            var tDeleteAllRet = new PROTO_NEW_BUDDY_POST_DELETE_ALL_RESULT();
            tDeleteAllRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_ALL_RESULT.RESULT.SUCCESS;
            
            CServerLog.GetLogger().info("OnCTMNewPostDeleteAll - USN: {0}", cContext.tStatInfo.nUserID);

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_DELETE_ALL_POST, out _,
                cContext.tStatInfo.nUserID);
            if (!bSuccess) tDeleteAllRet.eResult = PROTO_NEW_BUDDY_POST_DELETE_ALL_RESULT.RESULT.FAIL_1;
            
            var iResult = CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_POST_DELETE_ALL_RESULT, tDeleteAllRet);
            CServerLog.GetLogger().info("send post delete all result to {0} - {1}", cContext.tStatInfo.nUserID, iResult);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCTMNewPostGetMessage(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_POST_GET_MESSAGE tReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReq) );
            
            var tRet = new PROTO_NEW_BUDDY_POST_GET_MESSAGE_RESULT();
            CServerLog.GetLogger().info("OnCTMNewPostGetMessage - USN: {0}, postsrl: {1}", 
                cContext.tStatInfo.nUserID, tReq.lPostSrl);

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USER_POST_UPDATE, out var cParser,
                cContext.tStatInfo.nUserID, tReq.lPostSrl, 'R');

            if (bSuccess)
            {
                if (cParser.Result == 1)
                {
                    tRet.eResult = PROTO_NEW_BUDDY_POST_GET_MESSAGE_RESULT.RESULT.SUCCESS;
                    tRet.lPostSrl = tReq.lPostSrl; 
                    NativeUtil.strncpy(ref tRet.aszContent, CBase64.Decode(cParser.GetString(1)), 120);
                    tRet.chReadYN = 'Y';
                }
                else
                {
                    if (cParser.Result == -3)
                        tRet.eResult = PROTO_NEW_BUDDY_POST_GET_MESSAGE_RESULT.RESULT.FAIL_3;
                    else if (cParser.Result == -2)
                        tRet.eResult = PROTO_NEW_BUDDY_POST_GET_MESSAGE_RESULT.RESULT.FAIL_2;
                    else
                        tRet.eResult = PROTO_NEW_BUDDY_POST_GET_MESSAGE_RESULT.RESULT.UNKNOWNERROR;
                    CServerLog.GetLogger().error("cannot get post - USN: {0}, ret: {1}",
                        cContext.tStatInfo.nUserID, cParser.Result);
                }
            }
            else
            {
                CServerLog.GetLogger().error("post get failed: {0}", tReq.lPostSrl);
                tRet.eResult = PROTO_NEW_BUDDY_POST_GET_MESSAGE_RESULT.RESULT.FAIL_2;
            }
            
            var iResult = CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_POST_GET_MESSAGE_RESULT, tRet);
            CServerLog.GetLogger().info("send post get message result to {0} - {1}", cContext.tStatInfo.nUserID, iResult);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnCTMNewPostGetEntireList(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            CServerLog.GetLogger().info("OnCTMNewPostGetEntireList - USN: {0}", cContext.tStatInfo.nUserID);
            
            var tListEnd = new PROTO_NEW_BUDDY_POST_LIST_END();

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_USER_ENTIRE_POST_LIST, out var cParser,
                cContext.tStatInfo.nUserID);
            
            if (bSuccess && cParser.RowCount > 0)
            {
                var nCount = 0;
                while (cParser.Peek())
                {
                    if (nCount >= 100) break;

                    var tList = new PROTO_NEW_BUDDY_POST_LIST();
                    tList.lPostSrl = cParser.GetLong(1);
                    tList.lFromUSN = cParser.GetLong(2);
                    NativeUtil.strncpy(ref tList.aszFromNick, CBase64.Decode(cParser.GetString(3)), SF_MAX_CHARACTER_NAME_LENGTH);
                    tList.chType = cParser.GetString(4)[0];
                    NativeUtil.strncpy(ref tList.aszContent, CBase64.Decode(cParser.GetString(5)), 118);
                    var szTime = cParser.GetString(6);
                    tList.chReadYN = cParser.GetString(7)[0];

                    tList.iUDate = NativeUtil.DTToUnixTimestamp(DateTime.ParseExact(szTime, "yyyyMMddHHmm", CultureInfo.InvariantCulture));

                    if (tList.iUDate + 432000 >= NativeUtil.GetTimestamp())
                    {
                        tList.iUDate -= 86400;
                        CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_POST_LIST, tList);
                        nCount++;
                    }
                }
            }
            
            bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_USER_POST_CNT_INFO, out cParser,
                cContext.tStatInfo.nUserID);
            
            if (bSuccess)
            {
                tListEnd.eResult = PROTO_NEW_BUDDY_POST_LIST_END.RESULT.SUCCESS;
                if (cParser.RowCount > 0)
                {
                    tListEnd.nDailySentPostCount = cParser.GetInt(1);
                    tListEnd.nDailyOfflineFriendMessageCount = cParser.GetInt(2);
                    cParser.GetInt(3);
                }
            }
            else
            {
                tListEnd.eResult = PROTO_NEW_BUDDY_POST_LIST_END.RESULT.EXECUTE_QUERY_FAILED;
            }
            
            var iResult = CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_POST_LIST_END, tListEnd);
            CServerLog.GetLogger().info("send post list end to {0} - {1}", cContext.tStatInfo.nUserID, iResult);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnCTMPostSend(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_POST_SEND tPost = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tPost) );
            
            var szTarget = NativeUtil.BArrToStr(tPost.m_aszCallname);
            var szContent = NativeUtil.BArrToStr(tPost.m_aszContent);
            
            CServerLog.GetLogger().info("OnCTMPostSend - USN: {0}, to: {1}", cContext.tStatInfo.nUserID, szTarget);
            CBuddyUtil.SendPost(cContext, cContext.tStatInfo.nUserID,
                szTarget, cContext.tStatInfo.szCallName, (char)tPost.byPostType, szContent, true);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
    }
}