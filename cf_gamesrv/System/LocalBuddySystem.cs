using System;
using System.Collections.Generic;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.P_SZ;
using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.System
{
    public class CBaseBuddyClientInfo
    {
        public long lUSN;
        public int iClientKey;
        public string szClanID = null;
        public string szCallName = null;
        public PROTO_USER_LOCATION tLocation;
        public int iLevel;

        public PROTO_NEW_BUDDY_USER_DETAIL_INFO tUserDetailInfo;
    }
    
    public class CMyBuddyClientInfo
    {
        public long lUSN;
        public bool bAccepted;

        public int iOfflineTime;
        public int iGroupSrl;
        public string szMemoName;
    }
    
    public class CBuddyClientInfo : CBaseBuddyClientInfo
    {
        public List<CMyBuddyClientInfo> aMyBuddies = new List<CMyBuddyClientInfo>();
        public List<long> aGroupSrls = new List<long>();

        public bool IsClanMember()
        {
            return !string.IsNullOrEmpty(szClanID);
        }
    }
    
    public class LOCAL_BUDDY_INFO
    {
        public long lUSN;
        public bool bAccepted;
        
        public string szClanID;
        public string szClanName;
        public string szCallName;
        public string szNameCardItemCode;
        
        public byte byColorCallNameIndex;

        public int iLevel;
        
        public byte byMainBadgeType;
        public byte byMainBadgeLevel;
            
        public int iLastLoginTime;
        public int iGroupSrl;
        public string szMemoName;
    }
    
    public class CLocalBuddySystem : CSingleton<CLocalBuddySystem>
    {
        private readonly Dictionary<long, CBuddyClientInfo> m_dCIs = new Dictionary<long, CBuddyClientInfo>();
        
        public CBuddyClientInfo GetClientInfo(long lUSN)
        {
            return !m_dCIs.ContainsKey(lUSN) ? null : m_dCIs[lUSN];
        }
        
        public PROTO_USER_LOCATION? GetClientLocationInfo(long lUSN)
        {
            var ci = GetClientInfo(lUSN);

            return ci?.tLocation;
        }

        public CBuddyClientInfo AddClientInfo(long lUSN)
        {
            if (lUSN == -1) return null;

            var ci = GetClientInfo(lUSN);
            if (ci != null)
            {
                CServerLog.GetLogger().error(
                    "CLocalBuddySystem::AddClientInfo - USN: {0} already exists!",
                    lUSN);
                return ci;
            }

            ci = new CBuddyClientInfo();
            m_dCIs.Add(lUSN, ci);
            return ci;
        }
        
        public void RemoveClientInfo(long lUSN)
        {
            m_dCIs.Remove(lUSN);
        }

        public Dictionary<long, CBuddyClientInfo>.Enumerator GetEnumerator()
        {
            return m_dCIs.GetEnumerator();
        }

        public int GetCICount()
        {
            return m_dCIs.Count;
        }

        private bool GetItemInUseFromDB(string szType, long lUSN, ref string szItemCode, ref string szCharItemId)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_GET_ITEM_IN_USE, out var cParser,
                lUSN, lUSN);
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("cannot get item in use from db! QUERY FAILED - USN: {0}", lUSN);
                return false;
            }

            if (cParser.RowCount == 0)
            {
                szItemCode = "";
                szCharItemId = "";
            }
            else
            {
                szItemCode = cParser.GetString(1);
                szCharItemId = cParser.GetString(2);
            }

            return true;
        }

        private string GetInUseNameCardItemCode(long lUSN)
        {
            string szItemCode = null, szCharItemId = null;
            GetItemInUseFromDB("19", lUSN, ref szItemCode, ref szCharItemId);
            return szItemCode;
        }
        
        private byte GetInUseCallNameColorIndex(long lUSN)
        {
            string szItemCode = null, szCharItemId = null;
            GetItemInUseFromDB("13", lUSN, ref szItemCode, ref szCharItemId);
            return string.IsNullOrEmpty(szCharItemId) ? (byte)0 : Convert.ToByte(szCharItemId);
        }
        
        public bool GetUserInfoFromDB(long lUSN, ref LOCAL_BUDDY_INFO tMyBuddy)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_GET_USER_FRIEND_INFO, out var cParser,
                lUSN, lUSN);
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("cannot get user info from db! QUERY FAILED - USN: {0}", lUSN);
                return false;
            }

            if (cParser.RowCount == 0)
            {
                CServerLog.GetLogger().error("no user info from db - {0}", lUSN);
                return false;
            }

            tMyBuddy.lUSN = cParser.GetLong(1);
            tMyBuddy.szCallName = CBase64.Decode(cParser.GetString(2));
            tMyBuddy.iLevel = cParser.GetInt(3);
            tMyBuddy.byMainBadgeType = cParser.GetByte(4);
            tMyBuddy.byMainBadgeLevel = cParser.GetByte(5);
            tMyBuddy.szClanName = CBase64.Decode(cParser.GetString(6));
            
            bSuccess = CServerDataManager.ExecuteGuildQuery(
                QUERY_GET_USER_FRIEND_CLAN_KEY, out cParser,
                lUSN);
            
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("cannot get user info from db! QUERY FAILED - USN: {0}", lUSN);
                return false;
            }

            if (cParser.RowCount != 0)
            {
                tMyBuddy.szClanID = cParser.GetString(1);
                tMyBuddy.szNameCardItemCode = GetInUseNameCardItemCode(lUSN);
                tMyBuddy.byColorCallNameIndex = GetInUseCallNameColorIndex(lUSN);
            }
            else
            {
                CServerLog.GetLogger().error("no user info from db - {0}", lUSN);
            }

            return true;
        }

        private void SendBuddyGroupInfo(CMMUserContext cContext)
        {
            var ci = GetClientInfo(cContext.tStatInfo.nUserID);

            if (ci == null)
            {
                CServerLog.GetLogger().error("ci is NULL!");
                return;
            }
            
            var tGroupInfoMsg = new PROTO_NEW_BUDDY_GROUP_INFO();
            
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_BUDDY_SETTING, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                CServerLog.GetLogger().error("cannot load buddy setting! usn {0}", cContext.tStatInfo.nUserID);
                return;
            }

            if (cParser.RowCount > 0)
            {
                tGroupInfoMsg.byShowOffline = cParser.GetString(1) == "Y" ? (byte)1 : (byte)0;
            }
            else
            {
                tGroupInfoMsg.byShowOffline = 1; // default, user setting has not created/not modified
            }
            
            bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_BUDDY_GROUP_INFO, out cParser,
                cContext.tStatInfo.nUserID);
            
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("cannot load buddy group info! usn {0}", cContext.tStatInfo.nUserID);
                return;
            }
            
            tGroupInfoMsg.aGroups = new PROTO_NEW_BUDDY_GROUP[MAX_BUDDY_GROUP_COUNT];
            // Default grouping
            ci.aGroupSrls.Add(-1);
            NativeUtil.strncpy(ref tGroupInfoMsg.aszDefaultGroupName, 
                "VE1Q\0JOIN_CF", MAX_BUDDY_GROUP_NAME_LENGTH);
            tGroupInfoMsg.byDefaultGroupOnlineNotify = 0;

            var iGroupCount = 0;
            while (cParser.Peek() && iGroupCount < MAX_BUDDY_GROUP_COUNT)
            {
                ci.aGroupSrls.Add(cParser.GetLong(1));
                NativeUtil.strncpy(ref tGroupInfoMsg.aGroups[iGroupCount].aszGroupName, 
                    CBase64.Decode(cParser.GetString(2)), MAX_BUDDY_GROUP_NAME_LENGTH);
                tGroupInfoMsg.aGroups[iGroupCount].byGroupOnlineNotify = cParser.GetString(3) == "Y" ? (byte)1 : (byte)0;
                iGroupCount++;
            }

            CBuddyUtil.SendGroupPacketToLocalClient(
                cContext,
                PROTOCOL_NEW_BUDDY_GROUP_INFO,
                tGroupInfoMsg);
        }

        private int LoadBuddyList(CMMUserContext cContext, ref LOCAL_BUDDY_INFO[] aMyBuddies, ref bool[] aAccepted)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_BUDDY_LIST, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                CServerLog.GetLogger().info("cannot load buddy list - USN: {0}", cContext.tStatInfo.nUserID);
                return 0;
            }

            var iMyBuddyCount = 0;
            while (cParser.Peek() && iMyBuddyCount < MAX_BUDDY_COUNT)
            {
                var cMyBuddy = new LOCAL_BUDDY_INFO();
                cMyBuddy.lUSN = cParser.GetLong(1);
                cMyBuddy.szCallName = CBase64.Decode(cParser.GetString(3));
                cMyBuddy.iLevel = cParser.GetInt(4);
                cMyBuddy.byMainBadgeType = cParser.GetByte(5);
                cMyBuddy.byMainBadgeLevel = cParser.GetByte(6);
                //szClanId = tQuery.GetValueString(7);
                cMyBuddy.iLastLoginTime = cParser.GetInt(8);
                cMyBuddy.szMemoName = CBase64.Decode(cParser.GetString(9));
                cMyBuddy.iGroupSrl = cParser.GetInt(10);

                aMyBuddies[iMyBuddyCount] = cMyBuddy;
                aAccepted[iMyBuddyCount] = cParser.GetString(2) == "Y";
                    
                iMyBuddyCount++;
            }

            if (iMyBuddyCount == 0) return 0;
            
            var aArgs = new object[MAX_BUDDY_COUNT];
            
            for (var i = 0; i < iMyBuddyCount; i ++)
            {
                aArgs[i] = aMyBuddies[i].lUSN;
            }
            
            for (var i = iMyBuddyCount; i < MAX_BUDDY_COUNT; i ++)
            {
                aArgs[i] = 0;
            }
            
            bSuccess = CServerDataManager.ExecuteGuildQuery(
                QUERY_LOAD_BUDDY_CLANID_LIST, out cParser,
                aArgs);

            if (!bSuccess)
            {
                CServerLog.GetLogger().info("cannot get cid of buddies. query failed.");
                return 0;
            }

            if (cParser.RowCount != 0)
            {
                while (cParser.Peek())
                {
                    var lUSN = cParser.GetLong(1);
                    var szClanID = cParser.GetString(2);

                    var cMyBuddy = Array.Find(aMyBuddies, x => x.lUSN == lUSN);
                    if (cMyBuddy != null)
                    {
                        cMyBuddy.szClanID = szClanID;
                    }
                    else
                    {
                        CServerLog.GetLogger().info("cannot find usn {0} in loaded buddy list!");
                    }
                }
            }

            return iMyBuddyCount;
        }

        public void ProcessFriendInfoChanged(ref PROTO_NEW_BUDDY_FRIEND_INFO_CHANGED tFriendInfo)
        {
            var ci = GetClientInfo(tFriendInfo.tFriendInfo.lUSN);

            if (ci != null) return;

            var lUSN = tFriendInfo.tFriendInfo.lUSN;
            var szClanID = NativeUtil.BArrToStr(tFriendInfo.aszClanID);
            
            foreach (var ciReferer in m_dCIs)
            {
                var cMyBuddyClientInfo = ciReferer.Value.aMyBuddies.Find(x => x.lUSN == lUSN);
                if (cMyBuddyClientInfo == null) continue;

                CBuddyUtil.SendMTCPacketToLocalClient(ciReferer.Value.iClientKey,
                    PROTOCOL_NEW_BUDDY_FRIEND_INFO_CHANGED,
                    tFriendInfo);
            }
            
            if (NativeUtil.strlen(tFriendInfo.aszClanID) != 0) // broadcast to clan members
            {
                CBuddyUtil.MCastToLocalClanMembers(lUSN, szClanID,
                    PROTOCOL_NEW_BUDDY_FRIEND_INFO_CHANGED,
                    tFriendInfo);
            }
        }
        
        public void ProcessUserLocationChanged(ref PROTO_USER_LOCATION tUserLocation)
        {
            var lUSN = tUserLocation.lUSN;
            
            CServerLog.GetLogger().info(
                "ProcessUserLocationChanged - USN: {0}, loc: {1}/{2}/{3}",
                lUSN, 
                tUserLocation.tNewLocation.byServerNo,
                tUserLocation.tNewLocation.byChannelNo,
                tUserLocation.tNewLocation.byRoomNo);

            var ci = GetClientInfo(tUserLocation.lUSN);
            if (ci != null) return; // already sent in local user location change function

            var bFound = false;
            foreach (var ciReferer in m_dCIs)
            {
                var cMyBuddyClientInfo = ciReferer.Value.aMyBuddies.Find(x => x.lUSN == lUSN);
                if (cMyBuddyClientInfo == null) continue;

                if (tUserLocation.eBuddyState == E_BUDDY_STATE.STATE_OFFLINE)
                    tUserLocation.iOfflineTime = cMyBuddyClientInfo.iOfflineTime;
                bFound = true;
                CBuddyUtil.SendMTCPacketToLocalClient(ciReferer.Value.iClientKey,
                    PROTOCOL_NEW_BUDDY_USER_LOCATION_CHANGED,
                    tUserLocation);
            }

            if (!bFound)
            {
                CServerLog.GetLogger().info(
                    "cannot found referers of USN: {0}! location {1}/{2}/{3} ignored!",
                    lUSN, 
                    tUserLocation.tNewLocation.byServerNo,
                    tUserLocation.tNewLocation.byChannelNo,
                    tUserLocation.tNewLocation.byRoomNo);
            }
        }
        
        public void ProcessUserLogin(ref PROTO_NEW_BUDDY_CACHED_USER_LOGIN_RESULT tClientInfo)
        {
            var ci = AddClientInfo(tClientInfo.tMyInfo.lUSN);

            if (ci == null)
            {
                CServerLog.GetLogger().info("cannot add client info! USN: {0}", tClientInfo.tMyInfo.lUSN);
                return;
            }

            var cContext = CMainServer.GetNetworkManager().GetSocketContext(tClientInfo.tMyInfo.iClientKey);

            ci.lUSN = tClientInfo.tMyInfo.lUSN;
            ci.szClanID = NativeUtil.BArrToStr(tClientInfo.tMyInfo.aszClanID);
            ci.tLocation = new PROTO_USER_LOCATION
            {
                tNewLocation = new BUDDY_LOCATION_INFO
                {
                    byServerNo = (sbyte) CMainServer.GetServerNumber(),
                    byChannelNo = -1,
                    byRoomNo = -1
                },
                eBuddyState = E_BUDDY_STATE.STATE_ONLINE
            };
            ci.iClientKey = tClientInfo.tMyInfo.iClientKey;
            ci.szCallName = NativeUtil.BArrToStr(tClientInfo.tMyInfo.aszCallName);
            ci.iLevel = tClientInfo.tMyInfo.byLevel;
            ci.tUserDetailInfo = tClientInfo.tMyInfo.tUserDetailInfo;

            SendBuddyGroupInfo(cContext);

            var cMyBuddyClientInfos = new LOCAL_BUDDY_INFO[MAX_BUDDY_COUNT];
            var aAccepted = new bool[MAX_BUDDY_COUNT];
            var iBuddyCount = LoadBuddyList(cContext, ref cMyBuddyClientInfos, ref aAccepted);
            
            var tClientMsg = new PROTO_NEW_BUDDY_CLIENT_LOGIN_RESULT();
            tClientMsg.lMyUSN = tClientInfo.tMyInfo.lUSN;
            tClientMsg.aMyBuddies = new PROTO_NEW_BUDDY_USER_INFO[MAX_BUDDY_COUNT];
            
            var tRestoreInfo = new PROTO_NEW_BUDDY_RESTORE_USER_INFO();
            tRestoreInfo.nMyBuddyCount = (short)iBuddyCount;
            tRestoreInfo.aMyBuddies = new BUDDY_MY_BUDDY[MAX_BUDDY_COUNT];

            var iSentPacketCount = 0;
            for (var i = 0; i < iBuddyCount; i++)
            {
                if (cMyBuddyClientInfos[i].lUSN == -1)
                {
                    CServerLog.GetLogger().error("invalid friend usn! {0}, seq: {1}, user: {2}",
                        cMyBuddyClientInfos[i].lUSN, i, tClientInfo.tMyInfo.lUSN);
                    continue;
                }

                ci.aMyBuddies.Add(new CMyBuddyClientInfo()
                {
                    lUSN = cMyBuddyClientInfos[i].lUSN,
                    bAccepted = aAccepted[i],
                    iOfflineTime = NativeUtil.GetTimestamp() - cMyBuddyClientInfos[i].iLastLoginTime
                });
                
                if (aAccepted[i])
                {
                    var ciReferee = GetClientInfo(cMyBuddyClientInfos[i].lUSN);
                    if (ciReferee != null)
                    {
                        tClientMsg.aMyBuddies[i].tLocation.byServerNo = ciReferee.tLocation.tNewLocation.byServerNo;
                        tClientMsg.aMyBuddies[i].tLocation.byChannelNo = ciReferee.tLocation.tNewLocation.byChannelNo;
                        tClientMsg.aMyBuddies[i].tLocation.byRoomNo = ciReferee.tLocation.tNewLocation.byRoomNo;

                        if (ciReferee.tLocation.tNewLocation.byRoomNo != -1)
                            tClientMsg.aMyBuddies[i].tGroupInfo.eBuddyState = E_BUDDY_STATE.STATE_INGAME;
                        else
                            tClientMsg.aMyBuddies[i].tGroupInfo.eBuddyState = ciReferee.tLocation.eBuddyState;
                        tClientMsg.aMyBuddies[i].tUserDetailInfo = ciReferee.tUserDetailInfo;
                    }
                    else // Not In This Server, Wait to req BuddyRelay
                    {
                        tClientMsg.aMyBuddies[i].tLocation.byServerNo = -2;
                        tClientMsg.aMyBuddies[i].tLocation.byChannelNo = -2;
                        tClientMsg.aMyBuddies[i].tLocation.byRoomNo = -2;

                        tClientMsg.aMyBuddies[i].tGroupInfo.eBuddyState = E_BUDDY_STATE.STATE_OFFLINE;
                        tClientMsg.aMyBuddies[i].tGroupInfo.iOfflineTime =
                            NativeUtil.GetTimestamp() - cMyBuddyClientInfos[i].iLastLoginTime;
                    }
                }
                else // Not Accepted
                {
                    tClientMsg.aMyBuddies[i].tLocation.byServerNo = -10;
                    tClientMsg.aMyBuddies[i].tLocation.byChannelNo = -10;
                    tClientMsg.aMyBuddies[i].tLocation.byRoomNo = -10;
                    
                    tClientMsg.aMyBuddies[i].tGroupInfo.eBuddyState = E_BUDDY_STATE.STATE_OFFLINE;
                    tClientMsg.aMyBuddies[i].tGroupInfo.iOfflineTime = NativeUtil.GetTimestamp();
                }

                tClientMsg.aMyBuddies[i].lUSN = cMyBuddyClientInfos[i].lUSN;
                tClientMsg.aMyBuddies[i].byLevel = (byte)cMyBuddyClientInfos[i].iLevel;
                NativeUtil.strncpy(ref tClientMsg.aMyBuddies[i].aszCallName, cMyBuddyClientInfos[i].szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                tClientMsg.aMyBuddies[i].lClanKey = Convert.ToInt64(cMyBuddyClientInfos[i].szClanID);
                tClientMsg.aMyBuddies[i].byAccepted = aAccepted[i] ? (byte)1 : (byte)0;
                NativeUtil.strncpy(ref tClientMsg.aMyBuddies[i].tGroupInfo.aszMemoName, cMyBuddyClientInfos[i].szMemoName, MAX_MEMO_NAME_LENGTH);

                tRestoreInfo.aMyBuddies[i].lUSN = cMyBuddyClientInfos[i].lUSN;
                tRestoreInfo.aMyBuddies[i].bAccepted = aAccepted[i];

                var iGroupIndex = ci.aGroupSrls.FindIndex(lSrl => lSrl == cMyBuddyClientInfos[i].iGroupSrl);

                if (iGroupIndex == -1)
                {
                    CServerLog.GetLogger().info("cannot find group! usn {0} groupsrl {1}",
                        ci.lUSN, cMyBuddyClientInfos[i].iGroupSrl);
                }
                else
                {
                    tClientMsg.aMyBuddies[i].tGroupInfo.iGroupNumber = iGroupIndex;
                }

                tClientMsg.iBuddyCount++;
                if (tClientMsg.iBuddyCount >= MAX_BUDDY_COUNT)
                {
                    CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_USER_LOGIN_REQUEST,
                        tClientMsg, tClientMsg.GetSize());
                    tClientMsg.iBuddyCount = 0;
                    iSentPacketCount++;
                }
            }

            if (tClientMsg.iBuddyCount > 0 || iSentPacketCount == 0)
            {
                CBuddyUtil.SendMTCPacketToLocalClient(cContext, PROTOCOL_NEW_BUDDY_USER_LOGIN_REQUEST,
                    tClientMsg, tClientMsg.GetSize());
            }
            
            tRestoreInfo.lUSN = ci.lUSN;
            tRestoreInfo.byLevel = (byte)ci.iLevel;
            tRestoreInfo.tLocation = ci.tLocation;
            NativeUtil.strncpy(ref tRestoreInfo.aszCallName, ci.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            NativeUtil.strncpy(ref tRestoreInfo.aszClanID, ci.szClanID, MAX_CLANID_LENGTH);
            
            tRestoreInfo.tUserDetailInfo = ci.tUserDetailInfo;

            CBuddyRelayClient.GetInstance().SendMTRPacket(
                PROTOCOL_NEW_BUDDY_USER_LOGIN_REQUEST,
                tRestoreInfo);

            var tNewLocationNty = new PROTO_USER_LOCATION
            {
                lUSN = tClientInfo.tMyInfo.lUSN,
                tNewLocation = {byServerNo = (sbyte) CMainServer.GetServerNumber(), byChannelNo = -1, byRoomNo = -1}
            };
            CBuddyUtil.NotifyLocalUserLocationChanged(ref tNewLocationNty, false, false);
            
            if (ci.IsClanMember())
            {
                var tClanMemberLogin = new PROTO_NEW_BUDDY_CLAN_MEMBER();
                tClanMemberLogin.lUSN = ci.lUSN;
                tClanMemberLogin.byLevel = (byte)ci.iLevel;
                NativeUtil.strncpy(ref tClanMemberLogin.aszCallName, ci.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                NativeUtil.strncpy(ref tClanMemberLogin.aszClanID, ci.szClanID, MAX_CLANID_LENGTH);
                tClanMemberLogin.tUserDetailInfo = ci.tUserDetailInfo;
                tClanMemberLogin.eBuddyState = E_BUDDY_STATE.STATE_ONLINE;
                tClanMemberLogin.tLocation = ci.tLocation.tNewLocation;
                    
                CBuddyUtil.MCastToLocalClanMembers(ci.lUSN, ci.szClanID,
                    PROTOCOL_NEW_BUDDY_CLAN_MEMBER_LOGIN, tClanMemberLogin);
            }

            CServerDataManager.LoadBuddyBlockList(cContext);
        }

        public void OnLocalUserInfoChanged()
        {
            // TODO
        }

        public void OnLocalUserLogin(CMMUserContext cContext)
        {
            var tLocalLogin = new PROTO_NEW_BUDDY_INTERNAL_SECOND_LOGIN();

            tLocalLogin.iCurTime = NativeUtil.GetTickCount();
            tLocalLogin.iClientKey = cContext.nClientKey;
            tLocalLogin.lUSN = cContext.tStatInfo.nUserID;
            tLocalLogin.byLevel = (byte) cContext.tStatInfo.nLevel;
            NativeUtil.strncpy(ref tLocalLogin.aszCallName, cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            NativeUtil.strncpy(ref tLocalLogin.aszClanID, cContext.tStatInfo.szClanID, MAX_CLANID_LENGTH);
            NativeUtil.strncpy(ref tLocalLogin.tUserDetailInfo.aszNameCardItemCode, 
                cContext.tStatInfo.szNameCardItemCode, MAX_ITEM_CODE);
            tLocalLogin.tUserDetailInfo.byMainBadgeType = (sbyte)cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind;
            tLocalLogin.tUserDetailInfo.byMainBadgeLevel = (sbyte)cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel;
            tLocalLogin.tUserDetailInfo.byCallNameColorIndex = (byte) cContext.tStatInfo.m_eNameColor;
            tLocalLogin.tUserDetailInfo.tAchieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
#if USE_CFVIP_SYSTEM
            tLocalLogin.tUserDetailInfo.bPayUser = cContext.tStatInfo.bSpecialUser;
            tLocalLogin.tUserDetailInfo.byPayUserLevel = cContext.tStatInfo.byVIPLevel;
            tLocalLogin.tUserDetailInfo.bGreenCommunityUser = cContext.tStatInfo.bGreenCommunityUser;

#endif
            tLocalLogin.tUserDetailInfo.wFameGrade =
                FameSystem.GetInstance().GetFameGrade(cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel);

            CServerLog.GetLogger().info("OnLocalUserLogin - USN: {0}", cContext.tStatInfo.nUserID); 
            CBuddyRelayClient.GetInstance().InternalPushPacket(PROTOCOL_NEW_BUDDY_INTERNAL_SECOND_LOGIN, tLocalLogin);
        }
    }
}
