using System.Reflection;
using System.Runtime.InteropServices;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.P_SZ;
using static Network.Assert.ProtocolAssert;

namespace cf_gamesrv.NetworkHandler.Buddy
{
    public static class CInternalBuddyHandler
    {
        private static void OnInternalPulse(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            var iCurrentTime = NativeUtil.GetTickCount();
            if (CBuddyRelayClient.GetInstance().m_iLastRecvHBTime != 0 &&
                iCurrentTime - CBuddyRelayClient.GetInstance().m_iLastRecvHBTime >= 300000)
            {
                CServerLog.GetLogger().info("disconnect relay by hb timeout curtime: {0}, send: {1}, recv: {2}",
                    iCurrentTime,
                    CBuddyRelayClient.GetInstance().m_iLastSendHBTime,
                    CBuddyRelayClient.GetInstance().m_iLastRecvHBTime);
                CBuddyRelayClient.GetInstance().Disconnect();
            }

            if (iCurrentTime - CBuddyRelayClient.GetInstance().m_iLastSendHBTime >= 30000)
            {
                CBuddyRelayClient.GetInstance().HeartBeat();
                CBuddyRelayClient.GetInstance().m_iLastSendHBTime = iCurrentTime;
            }
            
            if (iCurrentTime - CBuddyRelayClient.GetInstance().m_iLastDumpTime >= 60000)
            {
#if USE_BUDDY_PROFILER
                CServerLog.GetLogger().info("dump profiling data regularly");
                CBuddyProfiler.GetInstance().DumpProfileData();
#endif
                CBuddyRelayClient.GetInstance().m_iLastDumpTime = iCurrentTime;
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnInternalLocalUserLogin(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_INTERNAL_SECOND_LOGIN tLocalUserLogin = default;
            if (cPacket.CopyFromUserDataArea(ref tLocalUserLogin))
            {
                //tLocalUserLogin.iCurTime - CNativeUtil.timeGetTime();
                if (!CBuddyRelayClient.GetInstance().IsReady())
                {
                    CBuddyRelayClient.GetInstance().SendBuddyStateToLocalClient(tLocalUserLogin.iClientKey);
                }

                RequestCachedLogin(ref tLocalUserLogin);
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_INTERNAL_SECOND_LOGIN");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void RequestCachedLogin(ref PROTO_NEW_BUDDY_INTERNAL_SECOND_LOGIN tLocalUserLogin)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);
            
            var tReq = new PROTO_NEW_BUDDY_CACHED_USER_LOGIN_REQUEST();
            tReq.tLoginReq = tLocalUserLogin;
            
            var iSent = CBuddyRelayClient.GetInstance().SendMTRPacket(
                PROTOCOL_NEW_BUDDY_CACHED_USER_LOGIN_REQUEST, tReq);
            
            CServerLog.GetLogger().info("request cached login - USN: {0}, sent: {1}",
                tLocalUserLogin.lUSN, iSent);
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnLocalUserLocationChanged(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_USER_LOCATION tUserLocation = default;
            if (cPacket.CopyFromUserDataArea(ref tUserLocation))
            {
                CBuddyUtil.NotifyLocalUserLocationChanged(ref tUserLocation, true, true);
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_USER_LOCATION");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnInternalLocalClientClosed(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_INTERNAL_SECOND_LOCAL_CLIENT_CLOSED tLocalClientClosed = default;
            if (cPacket.CopyFromUserDataArea(ref tLocalClientClosed))
            {
                CServerLog.GetLogger().info("OnInternalLocalClientClosed - USN: {0}, cid: {1}",
                    tLocalClientClosed.lUSN, NativeUtil.BArrToStr(tLocalClientClosed.aszClanID));
                
                var tUserLocation = new PROTO_USER_LOCATION();
                tUserLocation.lUSN = tLocalClientClosed.lUSN;
                tUserLocation.tNewLocation.byServerNo = -1;
                tUserLocation.tNewLocation.byChannelNo = -1;
                tUserLocation.tNewLocation.byRoomNo = -1;
                tUserLocation.eBuddyState = E_BUDDY_STATE.STATE_OFFLINE;
                CBuddyUtil.NotifyLocalUserLocationChanged(ref tUserLocation, false, true);

                var tLogout = new PROTO_NEW_BUDDY_USER_LOGOUT();
                tLogout.lUSN = tLocalClientClosed.lUSN;
                tLogout.byServerNo = (sbyte)CMainServer.GetServerNumber();
                
                var iRet = CBuddyRelayClient.GetInstance().SendMTRPacket(
                    PROTOCOL_NEW_BUDDY_USER_LOGOUT, tLogout);
                CServerLog.GetLogger().info("user logout sent to relay: {0}", iRet);

                //(*(void (__thiscall **)(void *, int, char *))(*(_DWORD *)v3 + 4))(pThis, USN, szClanID);
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_INTERNAL_SECOND_LOCAL_CLIENT_CLOSED");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
        
        private static void OnInternalLocalClientInfoChanged(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling(MethodBase.GetCurrentMethod().Name);

            PROTO_NEW_BUDDY_FRIEND_INFO_CHANGED tClientInfoChanged = default;
            if (cPacket.CopyFromUserDataArea(ref tClientInfoChanged))
            {
                var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tClientInfoChanged.tFriendInfo.lUSN);
                if (ci != null)
                {
                    if (tClientInfoChanged.eReasonFlag.HasFlag(
                        BUDDY_FRIEND_INFO_CHANGE_FLAG.FLAG_LEVEL_CHANGED))
                    {
                        ci.iLevel = tClientInfoChanged.tFriendInfo.byLevel;
                        ci.tUserDetailInfo.wFameGrade = 0;
                    }
                    if (tClientInfoChanged.eReasonFlag.HasFlag(
                        BUDDY_FRIEND_INFO_CHANGE_FLAG.FLAG_NAMECARD_CHANGED))
                    {
                        ci.tUserDetailInfo.aszNameCardItemCode = tClientInfoChanged.tFriendInfo.tUserDetailInfo.aszNameCardItemCode;
                    }
                    if (tClientInfoChanged.eReasonFlag.HasFlag(
                        BUDDY_FRIEND_INFO_CHANGE_FLAG.FLAG_BADGE_CHANGED))
                    {
                        ci.tUserDetailInfo.byMainBadgeType = tClientInfoChanged.tFriendInfo.tUserDetailInfo.byMainBadgeType;
                        ci.tUserDetailInfo.byMainBadgeLevel = tClientInfoChanged.tFriendInfo.tUserDetailInfo.byMainBadgeLevel;
                    }
                    if (tClientInfoChanged.eReasonFlag.HasFlag(
                        BUDDY_FRIEND_INFO_CHANGE_FLAG.FLAG_CALLNAME_COLOR_INDEX_CHANGED))
                    {
                        ci.tUserDetailInfo.byCallNameColorIndex = tClientInfoChanged.tFriendInfo.tUserDetailInfo.byCallNameColorIndex;
                    }
                    if (tClientInfoChanged.eReasonFlag.HasFlag(
                        BUDDY_FRIEND_INFO_CHANGE_FLAG.FLAG_ACHIEVE_CHANGED))
                    {
                        ci.tUserDetailInfo.tAchieveDisplayInfo = tClientInfoChanged.tFriendInfo.tUserDetailInfo.tAchieveDisplayInfo;
                    }
                    if (tClientInfoChanged.eReasonFlag.HasFlag(
                        BUDDY_FRIEND_INFO_CHANGE_FLAG.FLAG_CLAN_CHANGED))
                    {
                        ci.szClanID = NativeUtil.BArrToStr(tClientInfoChanged.aszClanID);
                    }
                }
                else
                {
                    CServerLog.GetLogger().info("cannot found ci! {0}", tClientInfoChanged.tFriendInfo.lUSN);
                }
                
                cPacket.SetSecondClass(PROTOCOL_NEW_BUDDY_FRIEND_INFO_CHANGED);
                OnLocalUserInfoChanged(ref tClientInfoChanged, cPacket);
            }
            else
            {
                CServerLog.GetLogger().error("cannot copy to PROTO_NEW_BUDDY_FRIEND_INFO_CHANGED");
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }

        private static void OnLocalUserInfoChanged(
            ref PROTO_NEW_BUDDY_FRIEND_INFO_CHANGED tClientInfoChanged, 
            CPacket cPacket)
        {
            var ci = CLocalBuddySystem.GetInstance().GetClientInfo(tClientInfoChanged.tFriendInfo.lUSN);
            if (ci == null)
            {
                CServerLog.GetLogger().error("no CI exists! USN: {0}", tClientInfoChanged.tFriendInfo.lUSN);
                return;
            }
            
            if (!CBuddyRelayClient.GetInstance().IsReady())
            {
                CServerLog.GetLogger().info(
                    "local user {0} info changed but buddy is NOT ready! stopping notifying",
                    tClientInfoChanged.tFriendInfo.lUSN);
                return;
            }
            
            CBuddyRelayClient.GetInstance().SendMTRPacket(PROTOCOL_NEW_BUDDY_FRIEND_INFO_CHANGED,
                tClientInfoChanged);

            CBuddyUtil.MCastToLocalBuddies(ci.lUSN,
                PROTOCOL_NEW_BUDDY_FRIEND_INFO_CHANGED,
                tClientInfoChanged);

            if (ci.IsClanMember())
            {
                CBuddyUtil.MCastToLocalClanMembers(ci.lUSN, ci.szClanID,
                    PROTOCOL_NEW_BUDDY_FRIEND_INFO_CHANGED, tClientInfoChanged);
            }
        }

        public static void OnInternalPacket(CPacket cPacket)
        {
            var pcProfiling = CBuddyProfiler.GetInstance().StartProfiling("-OnInternalPacket", 
                cPacket.GetFirstClass(), cPacket.GetSecondClass(), cPacket.GetThirdClass());
            
            if (!CBuddyRelayClient.GetInstance().IsConnected() &&
                cPacket.GetSecondClass() != PROTOCOL_NEW_BUDDY_INTERNAL_SECOND_LOGIN &&
                cPacket.GetSecondClass() != PROTOCOL_NEW_BUDDY_INTERNAL_LOCAL_USER_LOCATION_CHANGED)
            {
                CBuddyRelayClient.GetInstance().IncreaseSkipPacketCount();
                CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
                return;
            }

            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_NEW_BUDDY_INTERNAL_PULSE:
                    OnInternalPulse(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_INTERNAL_SECOND_LOGIN:
                    OnInternalLocalUserLogin(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_INTERNAL_LOCAL_USER_LOCATION_CHANGED:
                    OnLocalUserLocationChanged(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_INTERNAL_SECOND_LOCAL_CLIENT_CLOSED:
                    OnInternalLocalClientClosed(cPacket);
                    break;
                case PROTOCOL_NEW_BUDDY_INTERNAL_LOCAL_CLIENT_INFO_CHANGED:
                    OnInternalLocalClientInfoChanged(cPacket);
                    break;
                default:
                    CServerLog.GetLogger().info("invalid relay packet new second class! {0}", cPacket.GetSecondClass());
                    // Do not log profile packet
                    return;
            }
            
            CBuddyProfiler.GetInstance().EndProfiling(pcProfiling);
        }
    }
}