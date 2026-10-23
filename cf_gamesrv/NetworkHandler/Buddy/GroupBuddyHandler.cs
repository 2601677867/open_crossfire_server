using System.Reflection;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.P_SZ;
using static Network.Assert.ProtocolAssert;

namespace cf_gamesrv.NetworkHandler.Buddy
{
    public static class CGroupBuddyHandler
    {
        public static bool OnClientGroupPacket(CMMUserContext cContext, CPacket cPacket)
        {
            if (cContext.tStatInfo.nUserID == -1)
            {
                CServerLog.GetLogger().info("INVALID USN! cannot procceed group buddy handler - {0}", cContext.tStatInfo.nUserID);
                return true;
            }

            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling("-OnClientGroupPacket", 
                cPacket.GetFirstClass(), cPacket.GetBuddySecondClass());

            switch (cPacket.GetBuddySecondClass())
            {
                case PROTOCOL_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_REQUEST:
                    OnChangeFriendMemoNameRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CREATE_GROUP_REQUEST:
                    OnCreateGroupRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CHANGE_GROUP_NAME_REQUEST:
                    OnChangeGroupNameRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_DELETE_GROUP_REQUEST:
                    OnDeleteGroupRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_GROUP_REORDER_REQUEST:
                    OnGroupReorderRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_REQUEST:
                    OnChangeGroupMemberNotifyRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_DESIGNATE_GROUP_REQUEST:
                    OnDesignateGroupRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CHANGE_SHOW_OFFINE_REQUEST:
                    OnChangeShowOfflineRequest(cContext, cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_CHANGE_AWAY_STATUS:
                    OnChangeAwayStatus(cContext, cPacket);
                    break;
                default:
                    CServerLog.GetLogger().info("invalid client group packet new second class! {0}", cPacket.GetBuddySecondClass());
                    return false;
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
            return true;
        }
        
        private static void OnChangeAwayStatus(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_CHANGE_AWAY_STATUS tAwayStatus = default;
            if (!cPacket.CopyFromUserDataArea(ref tAwayStatus))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            CServerLog.GetLogger().info("OnChangeAwayStatus - usn: {0}, away: {1}",
                cContext.tStatInfo.nUserID, tAwayStatus.bAway);

            cContext.tStatInfo.bAway = tAwayStatus.bAway;
            CBuddyUtil.OnLocalUserLocationChanged(cContext);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnChangeFriendMemoNameRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tRet = new PROTO_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT();
            tRet.eResult = PROTO_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT.RESULT.SUCCESS;
            
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT.RESULT.CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT, tRet);
                CServerLog.GetLogger().error("ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var ciReferee = ci.aMyBuddies.Find(x => x.lUSN == tReq.lFriendUSN);
            if (ciReferee == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT.RESULT.REFEREE_CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT, tRet);
                CServerLog.GetLogger().error("referee ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var szMemoName = NativeUtil.BArrToStr(tReq.aszMemoName);

            if (!string.IsNullOrEmpty(szMemoName))
            {
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    E_GDBGW_DEFS.STORE_CHANGE_USER_FRIEND_MEMO_NAME, out var cParser,
                    cContext.tStatInfo.nUserID,
                    tReq.lFriendUSN,
                    CBase64.Encode(szMemoName));

                if (!bSuccess || cParser.Result != 0)
                {
                    tRet.eResult = PROTO_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT.RESULT.DBFAIL;
                }
                else
                {
                    // success, update local memo name
                    ciReferee.szMemoName = szMemoName;
                    tRet.tReqData = tReq;
                }
                
                CServerLog.GetLogger().trace("user {0} change friend usn {1} name -> {2}",
                    cContext.tStatInfo.nUserID, tReq.lFriendUSN, szMemoName);
            }
            else
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT.RESULT.NAME_IS_EMPTY;
            }

            CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_FRIEND_MEMO_NAME_RESULT, tRet);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnGroupReorderRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_GROUP_REORDER_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tRet = new PROTO_NEW_BUDDY_GROUP_REORDER_RESULT();
            tRet.eResult = PROTO_NEW_BUDDY_GROUP_REORDER_RESULT.RESULT.SUCCESS;
            
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_GROUP_REORDER_RESULT.RESULT.CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_GROUP_REORDER_RESULT, tRet);
                CServerLog.GetLogger().error("ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            if (tReq.iGroupIndex >= 0 && tReq.iGroupIndex <= MAX_BUDDY_GROUP_COUNT &&
                ci.aGroupSrls.Count > tReq.iGroupIndex)
            {
                int iNewGroupIndex;
                long lNewGroupSrl;
                if (tReq.eAction == PROTO_NEW_BUDDY_GROUP_REORDER_REQUEST.ACTION.MOVE_UP && 
                    tReq.iGroupIndex - 1 > 0)
                {
                    iNewGroupIndex = tReq.iGroupIndex - 1;
                    lNewGroupSrl = ci.aGroupSrls[iNewGroupIndex];
                }
                else if (tReq.eAction == PROTO_NEW_BUDDY_GROUP_REORDER_REQUEST.ACTION.MOVE_DOWN &&
                         tReq.iGroupIndex + 1 < ci.aGroupSrls.Count)
                {
                    iNewGroupIndex = tReq.iGroupIndex + 1;
                    lNewGroupSrl = ci.aGroupSrls[iNewGroupIndex];
                }
                else
                {
                    tRet.eResult = PROTO_NEW_BUDDY_GROUP_REORDER_RESULT.RESULT.FAIL;
                    CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_GROUP_REORDER_RESULT, tRet);
                    CServerLog.GetLogger().error("reorder fail!");
                    CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                    return;
                }
                
                var lGroupSrl = ci.aGroupSrls[tReq.iGroupIndex];
                
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    E_GDBGW_DEFS.STORE_REORDER_USER_FRIEND_GROUP, out var cParser,
                    cContext.tStatInfo.nUserID,
                    lGroupSrl,
                    lNewGroupSrl);

                if (!bSuccess || cParser.Result != 0)
                {
                    tRet.eResult = PROTO_NEW_BUDDY_GROUP_REORDER_RESULT.RESULT.DBFAIL;
                }
                else // success
                {
                    // Swap Srls...
                    var iTempSrl = ci.aGroupSrls[iNewGroupIndex];
                    ci.aGroupSrls[iNewGroupIndex] = ci.aGroupSrls[tReq.iGroupIndex];
                    ci.aGroupSrls[tReq.iGroupIndex] = iTempSrl;
                    
                    tRet.tReqData.eAction = tReq.eAction;
                    tRet.tReqData.iGroupIndex = iNewGroupIndex;
                }
                
                CServerLog.GetLogger().trace(
                    "user {0} reorder group action {1}, srl {2} -> {3}, index {4} -> {5}, dbresult {6}",
                    cContext.tStatInfo.nUserID, tReq.eAction, 
                    lGroupSrl, lNewGroupSrl, tReq.iGroupIndex, iNewGroupIndex, cParser.Result);
            }
            else
            {
                tRet.eResult = PROTO_NEW_BUDDY_GROUP_REORDER_RESULT.RESULT.GROUP_NOT_FOUND;
            }
            
            CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_GROUP_REORDER_RESULT, tRet);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnDeleteGroupRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_DELETE_GROUP_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tRet = new PROTO_NEW_BUDDY_DELETE_GROUP_RESULT();
            tRet.eResult = PROTO_NEW_BUDDY_DELETE_GROUP_RESULT.RESULT.SUCCESS;
            
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_DELETE_GROUP_RESULT.RESULT.CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_DELETE_GROUP_RESULT, tRet);
                CServerLog.GetLogger().error("ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            if (tReq.iGroupIndex >= 0 && tReq.iGroupIndex <= MAX_BUDDY_GROUP_COUNT &&
                ci.aGroupSrls.Count > tReq.iGroupIndex)
            {
                var lGroupSrl = ci.aGroupSrls[tReq.iGroupIndex];
                
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    E_GDBGW_DEFS.STORE_DELETE_USER_FRIEND_GROUP, out var cParser,
                    cContext.tStatInfo.nUserID,
                    lGroupSrl);

                if (!bSuccess || cParser.Result != 0)
                {
                    tRet.eResult = PROTO_NEW_BUDDY_DELETE_GROUP_RESULT.RESULT.DBFAIL;
                }
                else // success
                {
                    ci.aGroupSrls.RemoveAt(tReq.iGroupIndex);
                    tRet.tReqData = tReq;
                }
                
                CServerLog.GetLogger().trace("user {0} delete group srl {1}, dbresult {2}",
                    cContext.tStatInfo.nUserID, lGroupSrl, cParser.Result);
            }
            else
            {
                tRet.eResult = PROTO_NEW_BUDDY_DELETE_GROUP_RESULT.RESULT.GROUP_NOT_FOUND;
            }
            
            CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_DELETE_GROUP_RESULT, tRet);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnChangeShowOfflineRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_CHANGE_SHOW_OFFLINE_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_CHANGE_USER_FRIEND_SHOW_OFFLINE_SETTING, out var cParser,
                cContext.tStatInfo.nUserID,
                tReq.byShowOffline != 0 ? 'Y' : 'N');

            if (bSuccess)
            {
                CServerLog.GetLogger().trace(
                    "user {0} change show offline setting -> {1}, dbresult {2}",
                    cContext.tStatInfo.nUserID, tReq.byShowOffline, cParser.Result);
            }
            else
            {
                CServerLog.GetLogger().trace(
                    "user {0} change show offline setting -> {1}, bSuccess == FALSE!!!",
                    cContext.tStatInfo.nUserID, tReq.byShowOffline);
            }

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnChangeGroupNameRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tRet = new PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT();
            tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT.RESULT.SUCCESS;
            
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT.RESULT.CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT, tRet);
                CServerLog.GetLogger().error("ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var szGroupName = NativeUtil.BArrToStr(tReq.aszGroupName);
            if (string.IsNullOrEmpty(szGroupName) || szGroupName.Length < SZ_MIN_GROUP_NAME_LENGTH)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT.RESULT.NAME_LENGTH_WRONG;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT, tRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            if (tReq.iGroupIndex >= 0 && tReq.iGroupIndex <= MAX_BUDDY_GROUP_COUNT &&
                ci.aGroupSrls.Count > tReq.iGroupIndex)
            {
                var lGroupSrl = ci.aGroupSrls[tReq.iGroupIndex];
                
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    E_GDBGW_DEFS.STORE_CHANGE_USER_FRIEND_GROUP_NAME, out var cParser,
                    cContext.tStatInfo.nUserID,
                    lGroupSrl, CBase64.Encode(szGroupName));
                
                if (!bSuccess || cParser.Result < 0)
                {
                    if (cParser.Result == -2)
                        tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT.RESULT.NAME_EXISTS;
                    else
                        tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT.RESULT.DBFAIL;
                }
                
                CServerLog.GetLogger().trace("user {0} change group srl {1} name -> {2}, dbresult {3}",
                    cContext.tStatInfo.nUserID, lGroupSrl,
                    szGroupName, cParser.Result);

                if (tRet.eResult == PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT.RESULT.SUCCESS)
                {
                    tRet.tReqData = tReq;
                }
            }
            else
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT.RESULT.GROUP_NOT_FOUND;
            }

            CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_GROUP_NAME_RESULT, tRet);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnChangeGroupMemberNotifyRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tRet = new PROTO_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_RESULT();
            tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_RESULT.RESULT.SUCCESS;
            
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_RESULT.RESULT.CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_RESULT, tRet);
                CServerLog.GetLogger().error("ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            if (tReq.iGroupIndex >= 0 && tReq.iGroupIndex <= MAX_BUDDY_GROUP_COUNT &&
                ci.aGroupSrls.Count > tReq.iGroupIndex)
            {
                var lGroupSrl = ci.aGroupSrls[tReq.iGroupIndex];
                
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    E_GDBGW_DEFS.STORE_CHANGE_USER_FRIEND_GROUP_MEMBER_NOTIFY, out var cParser,
                    lGroupSrl, tReq.byGroupMemberNotify != 0 ? 'Y' : 'N');

                if (!bSuccess || cParser.Result != 0)
                {
                    tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_RESULT.RESULT.DBFAIL;
                }
                else // success
                {
                    tRet.byGroupMemberNotify = tReq.byGroupMemberNotify;
                }
                
                CServerLog.GetLogger().trace("user {0} change group member notify setting -> {1}, dbresult {2}",
                    cContext.tStatInfo.nUserID, tReq.byGroupMemberNotify, cParser.Result);
            }
            else
            {
                tRet.eResult = PROTO_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_RESULT.RESULT.GROUP_NOT_FOUND;
            }
            
            CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CHANGE_GROUP_MEMBER_NOTIFY_RESULT, tRet);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnCreateGroupRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_CREATE_GROUP_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tRet = new PROTO_NEW_BUDDY_CREATE_GROUP_RESULT();
            tRet.eResult = PROTO_NEW_BUDDY_CREATE_GROUP_RESULT.RESULT.SUCCESS;
            
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CREATE_GROUP_RESULT.RESULT.CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CREATE_GROUP_RESULT, tRet);
                CServerLog.GetLogger().error("ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            var szGroupName = NativeUtil.BArrToStr(tReq.aszGroupName);
            if (string.IsNullOrEmpty(szGroupName) || szGroupName.Length < SZ_MIN_GROUP_NAME_LENGTH)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CREATE_GROUP_RESULT.RESULT.NAME_LENGTH_WRONG;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CREATE_GROUP_RESULT, tRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            if (ci.aGroupSrls.Count > MAX_BUDDY_GROUP_COUNT)
            {
                tRet.eResult = PROTO_NEW_BUDDY_CREATE_GROUP_RESULT.RESULT.GROUP_FULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CREATE_GROUP_RESULT, tRet);
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_CREATE_USER_FRIEND_GROUP, out var cParser,
                cContext.tStatInfo.nUserID, CBase64.Encode(szGroupName));

            if (!bSuccess || cParser.Result < 0)
            {
                if (cParser.Result == -2)
                    tRet.eResult = PROTO_NEW_BUDDY_CREATE_GROUP_RESULT.RESULT.NAME_EXISTS;
                else
                    tRet.eResult = PROTO_NEW_BUDDY_CREATE_GROUP_RESULT.RESULT.DBFAIL;
            }
                
            CServerLog.GetLogger().trace("user {0} create group {1}, dbresult {2}",
                cContext.tStatInfo.nUserID, szGroupName,
                cParser.Result);

            if (tRet.eResult == PROTO_NEW_BUDDY_CREATE_GROUP_RESULT.RESULT.SUCCESS && cParser.Result > 0)
            {
                tRet.tReqData = tReq;
                ci.aGroupSrls.Add(cParser.Result);
            }
            
            CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_CREATE_GROUP_RESULT, tRet);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnDesignateGroupRequest(CMMUserContext cContext, CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            PROTO_NEW_BUDDY_DESIGNATE_GROUP_REQUEST tReq = default;
            if (!cPacket.CopyFromUserDataArea(ref tReq))
            {
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }
            
            var tRet = new PROTO_NEW_BUDDY_DESIGNATE_GROUP_RESULT();
            tRet.eResult = PROTO_NEW_BUDDY_DESIGNATE_GROUP_RESULT.RESULT.SUCCESS;

            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.nUserID);
            if (ci == null)
            {
                tRet.eResult = PROTO_NEW_BUDDY_DESIGNATE_GROUP_RESULT.RESULT.CI_IS_NULL;
                CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_DESIGNATE_GROUP_RESULT, tRet);
                CServerLog.GetLogger().error("ci is NULL!");
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            if (tReq.iGroupIndex >= 0 && tReq.iGroupIndex <= MAX_BUDDY_GROUP_COUNT &&
                ci.aGroupSrls.Count > tReq.iGroupIndex)
            {
                var lGroupSrl = ci.aGroupSrls[tReq.iGroupIndex];
                
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    E_GDBGW_DEFS.STORE_UPDATE_USER_FRIEND_GROUP_SRL, out var cParser,
                    cContext.tStatInfo.nUserID, tReq.lFriendUSN, lGroupSrl);

                if (!bSuccess || cParser.Result != 0)
                {
                    tRet.eResult = PROTO_NEW_BUDDY_DESIGNATE_GROUP_RESULT.RESULT.DBFAIL;
                }
                else // success
                {
                    tRet.tReqData = tReq;
                }
                
                CServerLog.GetLogger().trace("user {0} designate group usn {1} -> groupsrl {2}, dbresult {3}",
                    cContext.tStatInfo.nUserID, tReq.lFriendUSN, lGroupSrl,
                    cParser.Result);
            }
            else
            {
                tRet.eResult = PROTO_NEW_BUDDY_DESIGNATE_GROUP_RESULT.RESULT.UNKNOWNERROR;
            }

            CBuddyUtil.SendGroupPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_DESIGNATE_GROUP_RESULT, tRet);

            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
    }
}