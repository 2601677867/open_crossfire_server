using System;
using System.Reflection;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Server;

using static Network.Protocol.P_SZ;
using static Network.Protocol.BUDDY_PK;

namespace cf_gamesrv.Manager.ManagerUtil
{
    public static class CBuddyUtil
    {
        private static long? ConvertToLong(string str)
        {
            try
            {
                var value = Convert.ToInt64(str);
                return value;
            }
            catch
            {
                return null;
            }
        }
        
        #region Protocol_Relay
        
        public static int RequestPosToRelay(long lMyUSN, long lTargetUSN, int nReqType)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTR);
            cPacket.SetSecondClass(PROTOCOL_NEW_BUDDY_REQUEST_LOCATION);
            
            var tReq = new PROTO_NEW_BUDDY_USER_LOCATION_REQUEST();
            tReq.lMyUSN = lMyUSN;
            tReq.lTargetUSN = lTargetUSN;
            tReq.eReason = nReqType;

            return CBuddyRelayClient.GetInstance().SendMTRPacket(
                PROTOCOL_NEW_BUDDY_REQUEST_LOCATION,
                tReq);
        }
        
        public static bool SendPacketToLocalClient(int iClientKey, CPacket cPacket)
        {
            if (cPacket.GetFirstClass() != PROTOCOL_NEW_BUDDY_MTC
                && cPacket.GetFirstClass() != PROTOCOL_NEW_BUDDY_GROUP)
            {
                CServerLog.GetLogger().error("SendPacketToLocalClient - first class not set to MTC or GROUP!");
                return false;
            }
            
            return CServer.SendMessage(CMainServer.GetNetworkManager().GetSocketContext(iClientKey), cPacket);
        }
        
        public static int SendMTCPacketToLocalClient<TObject>(int iClientKey, short wSecondClass, TObject tData, int iSize = -1)
        {
            return SendMTCPacketToLocalClient(
                CMainServer.GetNetworkManager().GetSocketContext(iClientKey),
                wSecondClass, 
                tData,
                iSize);
        }
        
        public static int SendMTCPacketToLocalClient<TObject>(CMMUserContext cContext, 
            short wSecondClass, TObject tData, int iSize = -1)
        {
            if (cContext == null)
            {
                CServerLog.GetLogger().error("[CBuddyUtil::SendMTCPacketToLocalClient] cContext == NULL!!!");
                return 0;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTC);
            cPacket.SetSecondClass(wSecondClass);
                
            if (iSize == -1)
                cPacket.CopyToUserDataArea(tData);
            else 
                cPacket.CopyToUserDataArea(tData, (ushort) iSize);
            
            CServer.SendMessage(cContext, cPacket);

            return 1;
        }
        
        public static int SendGroupPacketToLocalClient<TStruct>(CMMUserContext cContext,
            short wSecondClass, TStruct tData, int iSize = -1) where TStruct : struct
        {
            if (cContext == null)
            {
                CServerLog.GetLogger().error("[CBuddyUtil::SendGroupPacketToLocalClient] cContext == NULL!!!");
                return 0;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_GROUP);
            cPacket.SetSecondClass(wSecondClass);
                
            if (iSize == -1)
                cPacket.CopyToUserDataArea(tData);
            else 
                cPacket.CopyToUserDataArea(tData, (ushort) iSize);
            
            CServer.SendMessage(cContext, cPacket);

            return 1;
        }
        
        #endregion
        
        /*public static BUDDY_PK.BUDDY_LOCATION_INFO GetUserPosInfo(CMMUserContext tContext)
        {
            var tPosInfo = new BUDDY_PK.BUDDY_LOCATION_INFO();
            if (tContext != null)
            {
                tPosInfo.byServerNo = (sbyte) CMainServer.GetServerNumber();
                tPosInfo.byChannelNo = (sbyte) tContext.tStatInfo.nChannelID;
                tPosInfo.byRoomNo = (sbyte) tContext.tStatInfo.nRoomID;
            }
            else
            {
                tPosInfo.byServerNo = -1;
                tPosInfo.byChannelNo = -1;
                tPosInfo.byRoomNo = -1;
            }
            return tPosInfo;
        }*/
        
        public static CMMUserContext GetUserContextByUSN(long lUSN)
        {
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var cContext = (CMMUserContext) userTokenBase;
                if (cContext.tStatInfo.nUserID == lUSN)
                {
                    return cContext;
                }
            }
            return null;
        }
        
        public static long FindUSNByCallName(string szCallName)
        {
            if (string.IsNullOrEmpty(szCallName))
            {
                CServerLog.GetLogger().warn("invalid callname!");
                return -1;
            }

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_NEWBUDDY_FIND_USN_BY_CALLNAME, out var cParser,
                CBase64.Encode(szCallName));

            if (!bSuccess || cParser.RowCount <= 0)
            {
                CServerLog.GetLogger().info($"usn NOT found from db - callname: {szCallName}");
                return -1;
            }

            return cParser.GetLong(1);
        }

        public static void AddBuddy(CMMUserContext cContext, string szTargetCallName, bool bSendPost)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            var tAddBuddyRet = new PROTO_NEW_BUDDY_ADD_RESULT();
            
            long lTargetUSN = -1;
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                CServerLog.GetLogger().error("no client info exists! - USN: {0}", -1);
                tAddBuddyRet.m_eResult = PROTO_NEW_BUDDY_ADD_RESULT.RESULT.CANNOT_GET_ADDEE_INFO_FROM_DB;
                goto SEND_RESULT;
            }

            if (string.IsNullOrEmpty(szTargetCallName))
            {
                CServerLog.GetLogger().error("add buddy failed! invalid callname! USN: {0}",
                    cContext.tStatInfo.nUserID);
                tAddBuddyRet.m_eResult = PROTO_NEW_BUDDY_ADD_RESULT.RESULT.INVALID_CALLNAME;
                goto SEND_RESULT;
            }

            lTargetUSN = FindUSNByCallName(szTargetCallName);
            if (lTargetUSN == -1)
            {
                CServerLog.GetLogger().info("add buddy failed! unknown callname! USN: {0}, callname: {1}",
                    cContext.tStatInfo.nUserID, szTargetCallName);
                tAddBuddyRet.m_eResult = PROTO_NEW_BUDDY_ADD_RESULT.RESULT.CALLNAME_NOT_EXISTS;
                goto SEND_RESULT;
            }

            if (lTargetUSN == cContext.tStatInfo.nUserID)
            {
                CServerLog.GetLogger().info("add buddy failed! cannot add yourself! USN: {0}, callname: {1}",
                    cContext.tStatInfo.nUserID, szTargetCallName);
                tAddBuddyRet.m_eResult = PROTO_NEW_BUDDY_ADD_RESULT.RESULT.SELF;
                goto SEND_RESULT;
            }

            var cTargetContext = GetUserContextByUSN(lTargetUSN);
            if (cTargetContext != null && cTargetContext.tStatInfo.tUserSetting.bRejectFriendInvitation)
            {
                tAddBuddyRet.m_eResult = PROTO_NEW_BUDDY_ADD_RESULT.RESULT.BLOCKED_ALL_INVITATIONS;
                NativeUtil.strncpy(ref tAddBuddyRet.tAddeeInfo.aszCallName,
                    cTargetContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                goto SEND_RESULT;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_ADD_BUDDY, out var cParser,
                cContext.tStatInfo.nUserID, lTargetUSN);

            if (!bSuccess)
            {
                CServerLog.GetLogger().error("add buddy failed! db error! USN: {0}, callname: {1}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName);
                tAddBuddyRet.m_eResult = PROTO_NEW_BUDDY_ADD_RESULT.RESULT.DB_ERROR;
                goto SEND_RESULT;
            }

            switch (cParser.Result)
            {
                case 1:
                    tAddBuddyRet.m_eResult =
                        PROTO_NEW_BUDDY_ADD_RESULT.RESULT.INVITATION_SENT;
                    break;
                case 2:
                    tAddBuddyRet.m_eResult =
                        PROTO_NEW_BUDDY_ADD_RESULT.RESULT.ADD_DIRECTLY;
                    break;
                case 3:
                    tAddBuddyRet.m_eResult =
                        PROTO_NEW_BUDDY_ADD_RESULT.RESULT.ALREADY_ADDED;
                    break;
                case 6:
                    tAddBuddyRet.m_eResult =
                        PROTO_NEW_BUDDY_ADD_RESULT.RESULT.ALREADY_SENT;
                    break;
                case 100:
                    tAddBuddyRet.m_eResult =
                        PROTO_NEW_BUDDY_ADD_RESULT.RESULT.LIST_FULL;
                    break;
                default:
                    tAddBuddyRet.m_eResult =
                        PROTO_NEW_BUDDY_ADD_RESULT.RESULT.CANNOT_GET_ADDEE_INFO_FROM_DB;
                    break;
            }

            CServerLog.GetLogger().info(
                "add buddy query executed - adder: {0}, addee: {1}, result: {2}",
                cContext.tStatInfo.nUserID, lTargetUSN, tAddBuddyRet.m_eResult);

            if (tAddBuddyRet.m_eResult == PROTO_NEW_BUDDY_ADD_RESULT.RESULT.INVITATION_SENT)
            {
                if (bSendPost)
                {
                    var iSendPostResult = SendPost(cContext,
                        cContext.tStatInfo.nUserID,
                        szTargetCallName,
                        cContext.tStatInfo.szCallName, 'F', "add_friend", false);

                    if (iSendPostResult > 0
                        && iSendPostResult != PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.RESULT_4)
                    {
                        CServerLog.GetLogger().info(
                            "send add friend post failed - USN: {0}, addee: {1}, ret: {2}",
                            cContext.tStatInfo.nUserID, szTargetCallName, iSendPostResult);
                    }
                }

                ci.aMyBuddies.Add(new CMyBuddyClientInfo()
                {
                    lUSN = lTargetUSN,
                    bAccepted = false
                });
            }
            else if (tAddBuddyRet.m_eResult == PROTO_NEW_BUDDY_ADD_RESULT.RESULT.ADD_DIRECTLY)
            {
                var bAccepted = tAddBuddyRet.m_eResult ==
                                PROTO_NEW_BUDDY_ADD_RESULT.RESULT.ADD_DIRECTLY;

                var cMyBuddyClientInfo = new LOCAL_BUDDY_INFO();

                if (!CLocalBuddySystem.GetInstance().GetUserInfoFromDB(
                    lTargetUSN,
                    ref cMyBuddyClientInfo))
                {
                    CServerLog.GetLogger().info(
                        "cannot get addee info from db! - callname: {0}",
                        szTargetCallName);

                    tAddBuddyRet.m_eResult =
                        PROTO_NEW_BUDDY_ADD_RESULT.RESULT.CANNOT_GET_ADDEE_INFO_FROM_DB;

                    SendMTCPacketToLocalClient(cContext,
                        PROTOCOL_NEW_BUDDY_ADD_BUDDY_RESULT,
                        tAddBuddyRet);
                    CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                    return;
                }

                tAddBuddyRet.tAddeeInfo.byAccepted = bAccepted ? (byte) 1 : (byte) 0;

                tAddBuddyRet.tAddeeInfo.lUSN = cMyBuddyClientInfo.lUSN;
                tAddBuddyRet.tAddeeInfo.byLevel = (byte) cMyBuddyClientInfo.iLevel;
                NativeUtil.strncpy(ref tAddBuddyRet.tAddeeInfo.aszCallName,
                    cMyBuddyClientInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                if (!string.IsNullOrEmpty(cMyBuddyClientInfo.szClanID))
                    tAddBuddyRet.tAddeeInfo.lClanKey = Convert.ToInt64(cMyBuddyClientInfo.szClanID);
                tAddBuddyRet.tAddeeInfo.tUserDetailInfo.wFameGrade = 0;
                //tAddBuddyRet.tMyInfo.tUserDetailInfo = ci.tUserDetailInfo;

                tAddBuddyRet.tAdderInfo.lUSN = cContext.tStatInfo.nUserID;
                tAddBuddyRet.tAdderInfo.byLevel = (byte) cContext.tStatInfo.nLevel;
                NativeUtil.strncpy(ref tAddBuddyRet.tAdderInfo.aszCallName,
                    cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                tAddBuddyRet.tAdderInfo.byAccepted = bAccepted ? (byte) 1 : (byte) 0;
                if (!string.IsNullOrEmpty(cContext.tStatInfo.szClanID))
                    tAddBuddyRet.tAdderInfo.lClanKey = Convert.ToInt64(cContext.tStatInfo.szClanID);
                tAddBuddyRet.tAdderInfo.tUserDetailInfo = ci.tUserDetailInfo;
                tAddBuddyRet.tAdderInfo.tUserDetailInfo = ci.tUserDetailInfo;

                if (bAccepted)
                {
                    var ciMyFriend = CLocalBuddySystem.GetInstance().GetClientInfo(lTargetUSN);
                    if (ciMyFriend != null)
                    {
                        CServerLog.GetLogger().info(
                            "buddy add both agreed, location info exists. USN: {0}, friend: {1}, loc: {2}/{3}/{4}",
                            cContext.tStatInfo.nUserID, lTargetUSN,
                            ciMyFriend.tLocation.tNewLocation.byServerNo,
                            ciMyFriend.tLocation.tNewLocation.byChannelNo,
                            ciMyFriend.tLocation.tNewLocation.byRoomNo);
                        tAddBuddyRet.tAddeeInfo.tLocation = ciMyFriend.tLocation.tNewLocation;
                    }
                    else
                    {
                        CServerLog.GetLogger().info(
                            "buddy add both agreed, NO location info exists. request to relay - USN: {0}, friend: {1}");
                        tAddBuddyRet.tAddeeInfo.tLocation.byServerNo = -2;
                        tAddBuddyRet.tAddeeInfo.tLocation.byChannelNo = -2;
                        tAddBuddyRet.tAddeeInfo.tLocation.byRoomNo = -2;
                        RequestPosToRelay(cContext.tStatInfo.nUserID, lTargetUSN, 1);
                    }
                }
                else
                {
                    tAddBuddyRet.tAddeeInfo.tLocation.byServerNo = -11;
                    tAddBuddyRet.tAddeeInfo.tLocation.byChannelNo = -11;
                    tAddBuddyRet.tAddeeInfo.tLocation.byRoomNo = -11;
                }

                var iSucceedSentToRelay = CBuddyRelayClient.GetInstance().SendMTRPacket(
                    PROTOCOL_NEW_BUDDY_ADD_BUDDY_RESULT, tAddBuddyRet);

                CServerLog.GetLogger().info(
                    "send add result to relay, adder: {0}, succeed: {1}",
                    cContext.tStatInfo.nUserID, iSucceedSentToRelay);

                if (!bSendPost) CServerLog.GetLogger().info("cannot add by search - no post handler");
            }

            SEND_RESULT:
            SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_ADD_BUDDY_RESULT, tAddBuddyRet);
            CServerLog.GetLogger().info("send add result to local client {0} - {1}",
                cContext.tStatInfo.nUserID, tAddBuddyRet.m_eResult);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        public static PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT SendPost(CMMUserContext cContext, long lFromUSN, 
            string szToNick, string szFromNick, char chType, string szContent, bool bSendResult)
        {
            var tSendPostRet = new PROTO_NEW_BUDDY_POST_SEND_RESULT();
            
            if (!string.IsNullOrEmpty(szToNick) && !string.IsNullOrEmpty(szFromNick) && !string.IsNullOrEmpty(szContent))
            {
                var lTargetUSN = FindUSNByCallName(szToNick);
                if (lTargetUSN == -1)
                {
                    tSendPostRet.eResult = PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.NO_SUCH_USER;
                }
                else
                {
                    var bSuccess = CServerDataManager.ExecuteGameSP(
                        E_GDBGW_DEFS.STORE_SEND_USER_POST, out var cParser,
                        lFromUSN, szFromNick, szToNick, szContent, chType);
                    if (!bSuccess)
                    {
                        tSendPostRet.eResult = PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.UNKNOWN_ERROR;
                        goto SEND_RESULT;
                    }

                    if (cParser.Result == 0)
                    {
                        if (ConvertToLong(cParser.GetString(3)) != null)
                        {
                            tSendPostRet.eResult = PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.SUCCESS;
                            tSendPostRet.bySendCnt = cParser.GetByte(1);
                            tSendPostRet.byFriendCnt = cParser.GetByte(2);

                            var tPostNtf = new PROTO_NEW_BUDDY_POST_NOTIFY();
                            tPostNtf.m_lPostSrl = cParser.GetLong(3);
                            tPostNtf.m_lFromUSN = lFromUSN;
                            NativeUtil.strncpy(ref tPostNtf.m_aszFromNick, szFromNick, SF_MAX_CHARACTER_NAME_LENGTH);
                            tPostNtf.m_byType = (byte)chType;
                            tPostNtf.m_byReadYN = (byte)'N';
                            tPostNtf.m_nTimeStamp = NativeUtil.GetTimestamp();
                            NativeUtil.strncpy(ref tPostNtf.m_aszContent, szContent, MAX_POST_CONTENT_LENGTH);

                            CBuddyRelayClient.GetInstance().SendOrRoutePacket(lTargetUSN,
                                PROTOCOL_NEW_BUDDY_POST_SEND_NOTIFY, tPostNtf);
                            
                            CServerLog.GetLogger().info("notify post {0} to {1} - {2}", 
                                tPostNtf.m_lPostSrl, lTargetUSN, (byte)chType);
                        }
                        else
                        {
                            CServerLog.GetLogger().info("cannot send post - from USN: {0}, to USN: {1}, result: {2}",
                                lFromUSN, lTargetUSN, cParser.GetString(3));
                        }
                    }
                    else
                    {
                        CServerLog.GetLogger().info("cannot send post - from USN: {0}, to USN: {1}, ret: {2}", 
                            lFromUSN, lTargetUSN, cParser.Result);
                            
                        switch (cParser.Result)
                        {
                            case 14:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.CONTENT_ABUSE;
                                break;
                            case 13:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.DBFAIL;
                                break;
                            case 12:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.NAME_OR_CONTENT_WRONG;
                                break;
                            case 11:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.NO_SUCH_USER;
                                break;
                            case 10:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.NO_SUCH_USER;
                                break;
                            case 9:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.RESULT_4;
                                break;
                            case 8:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.RESULT_7;
                                break;
                            case 7:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.RESULT_8;
                                break;
                            case 6:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.DAILY_SENT_MAX;
                                break;
                            case 5:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.DAILY_SENT_MAX;
                                break;
                            case 4:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.FRIEND_REQUEST_MAX;
                                break;
                            case 3:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.RECEIVER_MAILBOX_IS_FULL_AND_DAILY_SENT_MAX;
                                break;
                            case 2:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.RECEIVER_MAILBOX_IS_FULL_AND_FRIEND_REQUEST_MAX;
                                break;
                            case 1:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.DBFAIL;
                                break;
                            default:
                                tSendPostRet.eResult =
                                    PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.UNKNOWN_ERROR;
                                break;
                        }
                    }
                }
            }
            else
            {
                tSendPostRet.eResult = PROTO_NEW_BUDDY_POST_SEND_RESULT.RESULT.NAME_OR_CONTENT_WRONG;
            }

            SEND_RESULT:
            if (bSendResult)
            {
                SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_POST_SEND_RESULT, tSendPostRet);
                CServerLog.GetLogger().info("send post result to {0} - {1}", 
                    lFromUSN, tSendPostRet.eResult);
            }
            else
            {
                CServerLog.GetLogger().info("send post result NOT sent to {0}", lFromUSN);
            }

            return tSendPostRet.eResult;
        }

        public static bool NotifyLocalUserLocationChanged(ref PROTO_USER_LOCATION tLocation, 
            bool bSendToRelay, bool bSendToClanMembers)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            CServerLog.GetLogger().info(
                "notifying user location changed - USN: {0}, loc: {1}/{2}/{3}, sendtorelay: {4}, sendtoclanmembers: {5}",
                tLocation.lUSN, 
                tLocation.tNewLocation.byServerNo, tLocation.tNewLocation.byChannelNo, tLocation.tNewLocation.byRoomNo,
                bSendToRelay ? "1" : "0", bSendToClanMembers ? "1" : "0");

            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tLocation.lUSN);
            if (ci == null)
            {
                if (CBuddyRelayClient.GetInstance().IsReady())
                {
                    CServerLog.GetLogger().info("no CI exists! USN: {0}", tLocation.lUSN);
                }
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return false;
            }
            
            // Update local location
            // If the buddy server is disconnected, make sure we have it updated so that
            // during the next restoration, correct player states can be sent
            ci.tLocation = tLocation;

            if (!CBuddyRelayClient.GetInstance().IsReady())
            {
                CServerLog.GetLogger().info(
                    "local user location changed, but buddy is NOT ready. stopping notifying - USN: {0}, loc: {1}/{2}/{3}",
                    tLocation.lUSN,
                    tLocation.tNewLocation.byServerNo, tLocation.tNewLocation.byChannelNo, tLocation.tNewLocation.byRoomNo);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return false;
            }
            
            if (bSendToRelay)
            {
                CBuddyRelayClient.GetInstance().SendMTRPacket(PROTOCOL_NEW_BUDDY_USER_LOCATION_CHANGED, tLocation);
            }

            MCastToLocalBuddies(ci.lUSN,
                PROTOCOL_NEW_BUDDY_USER_LOCATION_CHANGED,
                tLocation);

            if (bSendToClanMembers && ci.IsClanMember())
            {
                var tClanNty = new PROTO_NEW_BUDDY_CLAN_MEMBER_LOCATION();
                tClanNty.tUserLocation = tLocation;
                NativeUtil.strncpy(ref tClanNty.aszClanID, ci.szClanID, MAX_CLANID_LENGTH);

                MCastToLocalClanMembers(ci.lUSN, ci.szClanID, 
                    PROTOCOL_NEW_BUDDY_CLAN_MEMBER_LOCATION_CHANGED, tClanNty);
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
            return true;
        }

        public static int MCastToLocalBuddies<TObject>(long lUSN, short wSecondClass, TObject obj)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTC);
            cPacket.SetSecondClass(wSecondClass);
            cPacket.CopyToUserDataArea(obj);

            if (lUSN == -1)
            {
                CServerLog.GetLogger().error("MCastToLocalBuddies - usn is -1!");
                return 0;
            }

            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(lUSN);
            if (ci == null)
            {
                CServerLog.GetLogger().error("no CI exists! USN: {0}", lUSN);
                return 0;
            }
            
            using var enumerator = CLocalBuddySystem.GetInstance().GetEnumerator();
            while (enumerator.MoveNext())
            {
                var ciReferer = enumerator.Current.Value;
                if (ciReferer.lUSN != ci.lUSN &&
                    ciReferer.tLocation.tNewLocation.byServerNo == (sbyte) CMainServer.GetServerNumber() &&
                    ciReferer.aMyBuddies.FindIndex(x => (x.lUSN == ci.lUSN && x.bAccepted)) != -1)
                {
                    SendPacketToLocalClient(ciReferer.iClientKey, cPacket);
                }
            }

            return 1;
        }
        
        public static int MCastToLocalReferers<TObject>(long lUSN, short wSecondClass, TObject obj)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTC);
            cPacket.SetSecondClass(wSecondClass);
            cPacket.CopyToUserDataArea(obj);

            if (lUSN == -1)
            {
                CServerLog.GetLogger().error("MCastToLocalReferers - usn is -1!");
                return 0;
            }
            
            using var enumerator = CLocalBuddySystem.GetInstance().GetEnumerator();
            while (enumerator.MoveNext())
            {
                var ciReferer = enumerator.Current.Value;
                if (ciReferer.lUSN != lUSN &&
                    ciReferer.tLocation.tNewLocation.byServerNo == (sbyte) CMainServer.GetServerNumber() &&
                    ciReferer.aMyBuddies.FindIndex(x => (x.lUSN == lUSN && x.bAccepted)) != -1)
                {
                    SendPacketToLocalClient(ciReferer.iClientKey, cPacket);
                }
            }

            return 1;
        }

        public static int MCastToAllClanMembers<TObject>(short wSecondClass, TObject obj)
        {
            return MCastToLocalClanMembers(-1, null, wSecondClass, obj, true);
        }

        public static int MCastToLocalClanMembers<TObject>(long lUSN, string szClanID, short wSecondClass, TObject obj,
            bool bBroadcastAllClans = false)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_NEW_BUDDY_MTC);
            cPacket.SetSecondClass(wSecondClass);
            cPacket.CopyToUserDataArea(obj);
            
            using var enumerator = CLocalBuddySystem.GetInstance().GetEnumerator();
            while (enumerator.MoveNext())
            {
                var ciReferer = enumerator.Current.Value;

                if (bBroadcastAllClans && !string.IsNullOrEmpty(ciReferer.szClanID))
                {
                    SendPacketToLocalClient(ciReferer.iClientKey, cPacket);
                }
                else if (!bBroadcastAllClans && ciReferer.lUSN != lUSN &&
                         ciReferer.tLocation.tNewLocation.byServerNo == (sbyte) CMainServer.GetServerNumber() &&
                         ciReferer.szClanID == szClanID)
                {
                    SendPacketToLocalClient(ciReferer.iClientKey, cPacket);
                }
            }

            return 1;
        }

        public static void OnLocalUserLocationChanged(CMMUserContext cContext)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling("OnLocalUserLocationChanged");
            
            var tLocChanged = new PROTO_USER_LOCATION();
            tLocChanged.lUSN = cContext.tStatInfo.nUserID;
            tLocChanged.tNewLocation.byServerNo = (sbyte)CMainServer.GetServerNumber();
            tLocChanged.tNewLocation.byChannelNo = (sbyte)cContext.tStatInfo.nChannelID;
            tLocChanged.tNewLocation.byRoomNo = (sbyte)cContext.tStatInfo.nRoomID;
            if (cContext.tStatInfo.bAway)
                tLocChanged.eBuddyState = E_BUDDY_STATE.STATE_AWAY;
            else if (cContext.tStatInfo.nRoomID != -1)
                tLocChanged.eBuddyState = E_BUDDY_STATE.STATE_INGAME;
            else
                tLocChanged.eBuddyState = E_BUDDY_STATE.STATE_ONLINE;
            
            CBuddyRelayClient.GetInstance().InternalPushPacket(
                PROTOCOL_NEW_BUDDY_INTERNAL_LOCAL_USER_LOCATION_CHANGED,
                tLocChanged);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        public static void OnLocalClientClosed(CMMUserContext cContext)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling("OnLocalClientClosed");
            
            var tLocalClientClosed = new PROTO_NEW_BUDDY_INTERNAL_SECOND_LOCAL_CLIENT_CLOSED();
            tLocalClientClosed.lUSN = cContext.tStatInfo.nUserID;
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tLocalClientClosed.lUSN);
            if (ci != null)
                ci.iClientKey = -1;
            else
                CServerLog.GetLogger().error("cannot get ci USN: {0}", tLocalClientClosed.lUSN);
            NativeUtil.strncpy(ref tLocalClientClosed.aszClanID, cContext.tStatInfo.szClanID, MAX_CLANID_LENGTH);
            
            CBuddyRelayClient.GetInstance().InternalPushPacket(
                PROTOCOL_NEW_BUDDY_INTERNAL_SECOND_LOCAL_CLIENT_CLOSED, tLocalClientClosed);
            CLocalBuddySystem.GetInstance().RemoveClientInfo(cContext.tStatInfo.nUserID);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
    }
}