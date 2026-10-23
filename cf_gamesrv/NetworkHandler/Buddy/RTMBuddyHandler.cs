using System;
using System.Reflection;
using System.Runtime.InteropServices;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.P_SZ;
using static Network.Assert.ProtocolAssert;

namespace cf_gamesrv.NetworkHandler.Buddy
{
    public static class CRTMBuddyHandler
    {
        private static void OnHeartBeat(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            CBuddyRelayClient.GetInstance().m_iLastRecvHBTime = NativeUtil.GetTickCount();
#if USE_BUDDY_PROFILER
            CServerLog.GetLogger().info("OnRTMHeartBeat");
#endif
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnRTMRelayReady(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_RELAY_READY tRelayReady = default;
            if (cPacket.CopyFromUserDataArea(ref tRelayReady))
            {
                CServerLog.GetLogger().info("BuddyCheck:::OnRTMRelayReady - state: {0}", tRelayReady.eState.ToInt());
                switch (tRelayReady.eState)
                {
                    case BUDDY_RELAY_READY_STATE.NOT_READY:
                    case BUDDY_RELAY_READY_STATE.RESTORING:
                        CServerLog.GetLogger().info(
                            "BuddyCheck:::OnRTMRelayReady - buddy relay is NOT ready yet. {0}",
                            tRelayReady.eState.ToInt());
                        CBuddyRelayClient.GetInstance().SetUnready();
                        break;
                    case BUDDY_RELAY_READY_STATE.READY:
                    case BUDDY_RELAY_READY_STATE.READY2:
                        CServerLog.GetLogger().info(
                            "BuddyCheck:::OnRTMRelayReady - BUDDY RELAY READY NOW. {0}",
                            tRelayReady.eState.ToInt());
                        CBuddyRelayClient.GetInstance().SetReady();

                        var iCount = 0;
                        foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                        {
                            var cContext = (CMMUserContext) userTokenBase;

                            if (cContext.tStatInfo.nUserID == -1) continue;

                            CBuddyUtil.SendMTCPacketToLocalClient(
                                cContext, PROTOCOL_NEW_BUDDY_RELAY_STARTED, tRelayReady);
                            iCount++;
                        }
                        CServerLog.GetLogger().info(
                            "BuddyCheck:::RELAY READY - bcast completed - count: {0}",
                            iCount);
                        
                        break;
                }
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_RELAY_READY in OnRTMRelayReady");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnRTMRestoreRequest(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            CServerLog.GetLogger().info("OnRTMRestoreRequest - servernum: {0}, numofcis: {1}",
                CMainServer.GetServerNumber(), CLocalBuddySystem.GetInstance().GetCICount());

            var tBuddyList = new PROTO_NEW_BUDDY_RESTORE_BUDDY_LIST
            {
                byServerID = (byte) CMainServer.GetServerNumber(),
                aUserInfos = new PROTO_NEW_BUDDY_RESTORE_USER_INFO[MAX_BUDDY_RESTORE_LIST]
            };

            short nList = 0;

            var enumerator = CLocalBuddySystem.GetInstance().GetEnumerator();
            while (enumerator.MoveNext())
            {
                var ci = enumerator.Current.Value;
                if (ci == null)
                {
                    CServerLog.GetLogger().error("ci is NULL");
                    continue;
                }

                tBuddyList.aUserInfos[nList].lUSN = ci.lUSN;
                tBuddyList.aUserInfos[nList].byLevel = (byte)ci.iLevel;
                NativeUtil.strncpy(ref tBuddyList.aUserInfos[nList].aszClanID, ci.szClanID, MAX_CLANID_LENGTH);
                NativeUtil.strncpy(ref tBuddyList.aUserInfos[nList].aszCallName, ci.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                tBuddyList.aUserInfos[nList].tLocation = ci.tLocation;
                tBuddyList.aUserInfos[nList].tUserDetailInfo = ci.tUserDetailInfo;

                tBuddyList.aUserInfos[nList].nMyBuddyCount = (short)ci.aMyBuddies.Count;
                tBuddyList.aUserInfos[nList].aMyBuddies = new BUDDY_MY_BUDDY[MAX_BUDDY_COUNT];
                for (var i = 0; i < ci.aMyBuddies.Count; i++)
                {
                    tBuddyList.aUserInfos[nList].aMyBuddies[i].lUSN = ci.aMyBuddies[i].lUSN;
                    tBuddyList.aUserInfos[nList].aMyBuddies[i].bAccepted = ci.aMyBuddies[i].bAccepted;
                }
                
                nList++;
                
                if (nList >= MAX_BUDDY_RESTORE_LIST)
                {
                    tBuddyList.nList = nList;
                    CBuddyRelayClient.GetInstance().SendMTRPacket(
                        PROTOCOL_NEW_BUDDY_RESTORE_BUDDY_LIST, tBuddyList,
                        tBuddyList.GetSize());
                    nList = 0;
                }
            }
            enumerator.Dispose();

            tBuddyList.nList = nList;

            CBuddyRelayClient.GetInstance().SendMTRPacket(PROTOCOL_NEW_BUDDY_RESTORE_BUDDY_LIST,
                tBuddyList, tBuddyList.GetSize());
            CBuddyRelayClient.GetInstance().SendMTRPacket(PROTOCOL_NEW_BUDDY_RESTORE_BUDDY_LIST_END);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMCachedUserLoginResult(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_CACHED_USER_LOGIN_RESULT tCachedLoginRet = default;
            if (cPacket.CopyFromUserDataArea(ref tCachedLoginRet))
            {
                CServerLog.GetLogger().info("OnRTMCachedUserLoginResult - USN: {0}, cached: {1}",
                    tCachedLoginRet.tMyInfo.lUSN, (int)tCachedLoginRet.eResult);
                
                if (tCachedLoginRet.eResult == PROTO_NEW_BUDDY_CACHED_USER_LOGIN_RESULT.CACHED_STATE.CACHED_STATE_1 ||
                    tCachedLoginRet.eResult == PROTO_NEW_BUDDY_CACHED_USER_LOGIN_RESULT.CACHED_STATE.CACHED)
                {
                    CLocalBuddySystem.GetInstance().ProcessUserLogin(ref tCachedLoginRet);
                }
                else
                {
                    CServerLog.GetLogger().info("invalid cached login - USN: {0}, result: {1}",
                        tCachedLoginRet.tMyInfo.lUSN, (int)tCachedLoginRet.eResult);
                }
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_CACHED_USER_LOGIN_RESULT");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMLargeVarUserLocation(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            var tUserLocation = new PROTO_NEW_BUDDY_LARGE_VAR_USER_LOCATION();
            if (cPacket.CopyFromUserDataAreaRanged(ref tUserLocation) > 0)
            {
                CServerLog.GetLogger().info("OnRTMLargeVarUserLocation - nums: {0}", tUserLocation.nCount);
                for (var i = 0; i < tUserLocation.nCount; i++)
                {
                    CLocalBuddySystem.GetInstance().ProcessUserLocationChanged(ref tUserLocation.tLocations[i]);
                }
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_LARGE_VAR_USER_LOCATION");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnRTMLargeVarFriendInfoChanged(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            var tFriendInfos = new PROTO_NEW_BUDDY_LARGE_VAR_FRIEND_INFO_CHANGED();
            if (cPacket.CopyFromUserDataAreaRanged(ref tFriendInfos) > 0)
            {
                CServerLog.GetLogger().info("OnRTMLargeVarFriendInfoChanged - nums: {0}", tFriendInfos.nCount);
                for (var i = 0; i < tFriendInfos.nCount; i++)
                {
                    CLocalBuddySystem.GetInstance().ProcessFriendInfoChanged(ref tFriendInfos.tInfos[i]);
                }
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_LARGE_VAR_FRIEND_INFO_CHANGED");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMFriendInfoChanged(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_FRIEND_INFO_CHANGED tFriendInfo = default;
            if (cPacket.CopyFromUserDataArea(ref tFriendInfo))
            {
                CServerLog.GetLogger().info("OnRTMFriendInfoChanged - reason : {0}, USN {1}, ", 
                    tFriendInfo.eReasonFlag, tFriendInfo.tFriendInfo.lUSN);
                CLocalBuddySystem.GetInstance().ProcessFriendInfoChanged(ref tFriendInfo);
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_FRIEND_INFO_CHANGED");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMUserLocation(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_USER_LOCATION tLocation = default;
            if (cPacket.CopyFromUserDataArea(ref tLocation))
            {
                CServerLog.GetLogger().info("OnRTMUserLocation - USN {0}, loc {1}/{2}/{3}",
                    tLocation.lUSN, 
                    tLocation.tNewLocation.byServerNo,
                    tLocation.tNewLocation.byChannelNo,
                    tLocation.tNewLocation.byRoomNo);
                
                CLocalBuddySystem.GetInstance().ProcessUserLocationChanged(ref tLocation);
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_USER_LOCATION");
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMUserLocationRequestResult(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_USER_LOCATION_REQUEST_RESULT tLocationRet = default;
            if (cPacket.CopyFromUserDataArea(ref tLocationRet))
            {
                CServerLog.GetLogger().info(
                    "OnRTMUserLocationRequestResult - requester: {0}, reason: {1}, USN: {2}, loc: {3}/{4}/{5}",
                    tLocationRet.lRequesterUSN, 
                    tLocationRet.eReason, 
                    tLocationRet.lTargetUSN, 
                    tLocationRet.tLocation.byServerNo, 
                    tLocationRet.tLocation.byChannelNo,
                    tLocationRet.tLocation.byRoomNo);

                var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tLocationRet.lRequesterUSN);
                if (ci == null)
                {
                    CServerLog.GetLogger().error("cannot found requester ci {0}", tLocationRet.lRequesterUSN);
                    CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                    return;
                }

                var iSentRet = 0;

                if (tLocationRet.eReason == 2)
                {
                    var tSearchUserRet = new PROTO_NEW_BUDDY_SEARCH_USER_RESULT();
                    var cMyBuddyClientInfo = new LOCAL_BUDDY_INFO();
                    
                    if (CLocalBuddySystem.GetInstance().GetUserInfoFromDB(tLocationRet.lTargetUSN, 
                        ref cMyBuddyClientInfo))
                    {
                        tSearchUserRet.eResult = PROTO_NEW_BUDDY_SEARCH_USER_RESULT.RESULT.USER_FOUND;
                        tSearchUserRet.lUSN = cMyBuddyClientInfo.lUSN;
                        tSearchUserRet.byLevel = (byte)cMyBuddyClientInfo.iLevel;
                        tSearchUserRet.wHonor = 0;
                        NativeUtil.strncpy(ref tSearchUserRet.aszCallName, cMyBuddyClientInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                        NativeUtil.strncpy(ref tSearchUserRet.aszClanID, cMyBuddyClientInfo.szClanID, MAX_CLANID_LENGTH);
                        
                        tSearchUserRet.byOnline = tLocationRet.tLocation.byServerNo >= 0 ? (byte)1 : (byte)0;
                    }
                    else
                    {
                        tSearchUserRet.eResult = PROTO_NEW_BUDDY_SEARCH_USER_RESULT.RESULT.USER_NOT_EXIST;
                    }
                    
                    iSentRet = CBuddyUtil.SendMTCPacketToLocalClient(ci.iClientKey,
                        PROTOCOL_NEW_BUDDY_SEARCH_USER_RESULT,
                        tSearchUserRet);
                    
                }
                else if (tLocationRet.eReason > 2 && tLocationRet.eReason <= 4)
                {
                    iSentRet = CBuddyUtil.SendMTCPacketToLocalClient(ci.iClientKey,
                        PROTOCOL_NEW_BUDDY_REQUEST_LOCATION_RESULT,
                        tLocationRet);
                }
                else
                {
                    CServerLog.GetLogger().warn(
                        "invalid PROTO_NEW_BUDDY_USER_LOCATION_REQUEST_RESULT reason: {0}",
                        tLocationRet.eReason);
                }
                
                CServerLog.GetLogger().info("send loc result to client: {0}", iSentRet);
            }
            else
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_USER_LOCATION_REQUEST_RESULT in OnRTMUserLocationRequestResult");
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMBuddyAddResult(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_ADD_RESULT tBuddyAddRet = default;
            if (!cPacket.CopyFromUserDataArea(ref tBuddyAddRet))
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_ADD_RESULT!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            CServerLog.GetLogger().info("OnRTMBuddyAddResult - addeeUSN: {0}, result: {1}",
                tBuddyAddRet.tAdderInfo.lUSN, tBuddyAddRet.m_eResult);

            var ciAddee = CLocalBuddySystem.GetInstance().GetClientInfo(tBuddyAddRet.tAdderInfo.lUSN);
            
            if (tBuddyAddRet.m_eResult == PROTO_NEW_BUDDY_ADD_RESULT.RESULT.ADD_DIRECTLY)
            {
                
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static unsafe void OnRTMChatWhisper(CBuddyClientInfo ci, CPacket cPacket)
        {
            if (ci == null) return;
            
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            if (CMainServer.GetNetworkManager() == null)
            {
                CServerLog.GetLogger().error(
                    "cannot usn PROTOCOL_NEW_BUDDY_CHAT_WHISPER! USN: {0}", ci.lUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            if (ci.lUSN == -1)
            {
                CServerLog.GetLogger().error(
                    "cannot usn PROTOCOL_NEW_BUDDY_CHAT_WHISPER! USN: {0}", ci.lUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(ci.iClientKey);
            if (cContext == null)
            {
                CServerLog.GetLogger().error(
                    "cannot client key PROTOCOL_NEW_BUDDY_CHAT_WHISPER! USN: {0}", ci.lUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tChatWhisper = new PROTO_NEW_BUDDY_CHAT_WHISPER();
            if (cPacket.CopyFromUserDataAreaRanged(ref tChatWhisper) <= 0)
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_CHAT_WHISPER! USN: {0}", ci.lUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tWhisperRet = new PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT();
            tWhisperRet.eResult = PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT.RESULT.SUCCESS;
            tWhisperRet.aszRecverCallName = tChatWhisper.aszRecverCallName;
            tWhisperRet.bySeq = tChatWhisper.bySeq;

            var bBlocked = cContext.tStatInfo.tUserSetting.bRejectWhisper &&
                           ci.aMyBuddies.FindIndex(x => x.lUSN == tChatWhisper.lSenderUSN && x.bAccepted) == -1;

            if (bBlocked)
            {
                tWhisperRet.eResult = PROTO_NEW_BUDDY_CHAT_WHISPER_RESULT.RESULT.FAILED;
                
                CBuddyRelayClient.GetInstance().SendOrRoutePacket(
                    tChatWhisper.lSenderUSN,
                    PROTOCOL_NEW_BUDDY_CHAT_WHISPER_RESULT, tWhisperRet);
                
                CServerLog.GetLogger().error(
                    "cannot disable whisper! USN: {0}", ci.lUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            if (!CBuddyUtil.SendPacketToLocalClient(ci.iClientKey, cPacket))
            {
                CServerLog.GetLogger().error(
                    "routing mtc packet {0}/{1} to USN: {2}, key: {3}, FAILED!!! - cannot find socketkey",
                    cPacket.GetFirstClass(), cPacket.GetBuddySecondClass(), ci.lUSN, ci.iClientKey);
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMBuddyAddAgreeResult(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_ADD_AGREE_RESULT tAddAgreeRet = default;
            if (!cPacket.CopyFromUserDataArea(ref tAddAgreeRet))
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_ADD_AGREE_RESULT");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            CServerLog.GetLogger().info("OnRTMBuddyAddAgreeResult - adder: {0}, result: {1}",
                tAddAgreeRet.tTargetInfo.lUSN, tAddAgreeRet.eResult);

            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tAddAgreeRet.tTargetInfo.lUSN);
            if (ci == null)
            {
                CServerLog.GetLogger().error("no BUDDY_FRIENDS exists! - USN: {0}", tAddAgreeRet.tTargetInfo.lUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var iIndex = ci.aMyBuddies.FindIndex(x => x.lUSN == tAddAgreeRet.tMyInfo.lUSN);
            if (iIndex == -1)
            {
                CServerLog.GetLogger().error("addee agreed, but adder removed addee! - adder: {0}, addee: {1}",
                    tAddAgreeRet.tTargetInfo.lUSN, tAddAgreeRet.tMyInfo.lUSN);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            ci.aMyBuddies[iIndex].bAccepted = true;
            
            var tAddAgreeNty = new PROTO_NEW_BUDDY_ADD_AGREE_RESULT_NTY();
            tAddAgreeNty.tUserInfo = tAddAgreeRet.tMyInfo;

            var iSentRet = CBuddyRelayClient.GetInstance().SendOrRoutePacket(
                ci.lUSN,
                PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT_NTY,
                tAddAgreeNty);
            
            CServerLog.GetLogger().info(
                "OnRTMBuddyAddAgreeResult - notify to adder: {0}",
                iSentRet);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMRemoveBuddyResult(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_REMOVE_RESULT_RELAY tRemoveRet = default;
            if (!cPacket.CopyFromUserDataArea(ref tRemoveRet))
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_REMOVE_RESULT_RELAY!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            CServerLog.GetLogger().info("OnRTMRemoveBuddyResult - USN: {0}, result: {1}",
                tRemoveRet.lRemovedUSN, tRemoveRet.eResult);

            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tRemoveRet.lRemovedUSN);
            if (ci != null)
            {
                var iIndex = ci.aMyBuddies.FindIndex(x => x.lUSN == tRemoveRet.lRemoverUSN);
                if (iIndex != -1)
                {
                    //ci.aMyBuddies.RemoveAt(iIndex);
                    ci.aMyBuddies[iIndex].bAccepted = false;
                }
                else
                {
                    CServerLog.GetLogger().info("cannot get remover {0} in removed {1}'s friends!",
                        tRemoveRet.lRemoverUSN, tRemoveRet.lRemovedUSN);
                }
            }
            else
            {
                CServerLog.GetLogger().error("cannot get removed {0}'s buddies", tRemoveRet.lRemovedUSN);
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMFriendChat(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            var tFriendChat = new PROTO_NEW_BUDDY_FRIEND_CHAT();
            if (cPacket.CopyFromUserDataAreaRanged(ref tFriendChat) <= 0)
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_FRIEND_CHAT!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            CServerLog.GetLogger().info("OnRTMFriendChat - sender: {0}, len: {1}, chat: {2}",
                NativeUtil.BArrToStr(tFriendChat.aszSenderCallName),
                tFriendChat.iMessageLength,
                NativeUtil.BArrToStr(tFriendChat.aszMessage));

            CBuddyUtil.MCastToLocalReferers(tFriendChat.lUSN, PROTOCOL_NEW_BUDDY_FRIEND_CHAT, tFriendChat);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnRTMClanMemberLogin(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_CLAN_MEMBER tClanLogin = default;
            if (!cPacket.CopyFromUserDataArea(ref tClanLogin))
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_CLAN_MEMBER!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var szCallName = NativeUtil.BArrToStr(tClanLogin.aszCallName);
            var szClanID = NativeUtil.BArrToStr(tClanLogin.aszClanID);

            CServerLog.GetLogger().info(
                "OnRTMClanMemberLogin - USN: {0}, callname: {1}, lev: {2}, loc: {3}/{4}/{5}",
                tClanLogin.lUSN, szCallName, 
                tClanLogin.byLevel,
                tClanLogin.tLocation.byServerNo,
                tClanLogin.tLocation.byChannelNo,
                tClanLogin.tLocation.byRoomNo);

            CBuddyUtil.MCastToLocalClanMembers(tClanLogin.lUSN, szClanID,
                PROTOCOL_NEW_BUDDY_CLAN_MEMBER_LOGIN, tClanLogin);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRTMClanMemberLocationChanged(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_CLAN_MEMBER_LOCATION tClanLoc = default;
            if (!cPacket.CopyFromUserDataArea(ref tClanLoc))
            {
                CServerLog.GetLogger().error(
                    "cannot copy to PROTO_NEW_BUDDY_CLAN_MEMBER_LOCATION!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var szClanID = NativeUtil.BArrToStr(tClanLoc.aszClanID);

            CServerLog.GetLogger().info(
                "OnRTMClanMemberLocationChanged - USN: {0}, cid: {1}, loc: {2}/{3}/{4}",
                tClanLoc.tUserLocation.lUSN, szClanID, 
                tClanLoc.tUserLocation.tNewLocation.byServerNo,
                tClanLoc.tUserLocation.tNewLocation.byChannelNo,
                tClanLoc.tUserLocation.tNewLocation.byRoomNo);

            CBuddyUtil.MCastToLocalClanMembers(tClanLoc.tUserLocation.lUSN, szClanID,
                PROTOCOL_NEW_BUDDY_CLAN_MEMBER_LOCATION_CHANGED, tClanLoc);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnRelayPacket(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling("-OnRelayPacket", 
                cPacket.GetFirstClass(), cPacket.GetBuddySecondClass());

            switch (cPacket.GetBuddySecondClass())
            {
                // Connection Basics...
                case PROTOCOL_NEW_BUDDY_HEARTBEAT:
                    OnHeartBeat(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_RESTORE_REQUEST:
                    OnRTMRestoreRequest(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_RELAY_STARTED:
                    OnRTMRelayReady(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CACHED_USER_LOGIN_RESULT:
                    OnRTMCachedUserLoginResult(cPacket);
                    break;
                // Location/Infos...
                case PROTOCOL_NEW_BUDDY_USER_LOCATION_CHANGED:
                    OnRTMUserLocation(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_LARGE_VAR_USER_LOCATION:
                    OnRTMLargeVarUserLocation(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_REQUEST_LOCATION_RESULT:
                    OnRTMUserLocationRequestResult(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_FRIEND_INFO_CHANGED:
                    OnRTMFriendInfoChanged(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_LARGE_VAR_FRIEND_INFO_CHANGED:
                    OnRTMLargeVarFriendInfoChanged(cPacket);
                    break;
                // Buddy Basics...
                case PROTOCOL_NEW_BUDDY_ADD_BUDDY_RESULT:
                    OnRTMBuddyAddResult(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_BUDDY_ADD_AGREE_RESULT:
                    OnRTMBuddyAddAgreeResult(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_BUDDY_REMOVE_RESULT:
                    OnRTMRemoveBuddyResult(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_FRIEND_CHAT:
                    OnRTMFriendChat(cPacket);
                    break;
                // Clan...
                case PROTOCOL_NEW_BUDDY_CLAN_MEMBER_LOGIN:
                    OnRTMClanMemberLogin(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CLAN_MEMBER_LOCATION_CHANGED:
                    OnRTMClanMemberLocationChanged(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CLAN_CHAT:
                    //OnRTMClanChat(cPacket);
                    break;
                default:
                    CServerLog.GetLogger().info("invalid relay packet new second class! {0}", cPacket.GetBuddySecondClass());
                    // Do not log profile packet
                    return;
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnRoutingMTCPacket(CSirPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling("-OnRoutingMTCPacket", 
                cPacket.GetFirstClass(), cPacket.GetBuddySecondClass());
            
            var wSize = cPacket.GetRoutingSize();
            var pBuffer = Marshal.AllocHGlobal(LENGTH_SOCKET_BUFFER);
            if (pBuffer == IntPtr.Zero)
            {
                CServerLog.GetLogger().error("cannot route - failed to allocate memory");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            if (wSize == 0 || !cPacket.CopyFromUserDataAreaWithRoutingParam(pBuffer, wSize, out var lUSN))
            {
                CServerLog.GetLogger().error("cannot route - cannot copy from packet");
                Marshal.FreeHGlobal(pBuffer);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(lUSN);
            if (ci == null)
            {
                CServerLog.GetLogger().error(
                    "routing mtc packet {0}/{1} to USN: {2}, FAILED!!! - cannot find CI",
                    cPacket.GetFirstClass(), cPacket.GetBuddySecondClass(), lUSN);
                Marshal.FreeHGlobal(pBuffer);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var cNewPacket = new CPacket();
            cNewPacket.SetFirstClass(cPacket.GetFirstClass());
            cNewPacket.SetSecondClass(cPacket.GetBuddySecondClass());
            cNewPacket.CopyToUserDataArea(pBuffer, wSize);
            
            Marshal.FreeHGlobal(pBuffer);

            switch (cPacket.GetBuddySecondClass())
            {
                case PROTOCOL_NEW_BUDDY_CHAT_WHISPER:
                    OnRTMChatWhisper(ci, cNewPacket);
                    break;
                default:
                {
                    /*if (cPacket.GetBuddySecondClass() == PROTOCOL_NEW_BUDDY_BUDDY_REMOVED)
                    {
                        var tRemoved = cNewPacket.CopyFromUserDataArea<PROTO_NEW_BUDDY_REMOVED>();
                        
                        // do not notify if user has already been deleted from friend list
                        if (ci.aMyBuddies.FindIndex(x => x.bAccepted && x.lUSN == lUSN) == -1)
                            break;
                    }*/
                    
                    if (!CBuddyUtil.SendPacketToLocalClient(ci.iClientKey, cNewPacket))
                    {
                        CServerLog.GetLogger().error(
                            "routing mtc packet {0}/{1} to USN: {2}, key: {3}, FAILED!!! - cannot find socketkey",
                            cPacket.GetFirstClass(), cPacket.GetBuddySecondClass(), lUSN, ci.iClientKey);
                    }
                    break;
                }
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        public static void OnRelayNetworkMsg(byte[] buff, double recv_time)
        {
            var cPacket = new CSirPacket(buff);

            try
            {
                switch (cPacket.GetFirstClass())
                {
                    case PROTOCOL_NEW_BUDDY_MTC:
                        OnRoutingMTCPacket(cPacket);
                        break;
                    case PROTOCOL_NEW_BUDDY_RTM:
                        OnRelayPacket(cPacket);
                        break;
                    default:
                        CServerLog.GetLogger().warn("OnRelayNetworkMsg first class invalid! {0}",
                            cPacket.GetFirstClass());
                        break;
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error("OnRelayNetworkMsg ProcessPacket Exception - {0}\r\n{1}",
                    e.Message, e.StackTrace);
            }
        }
    }
}