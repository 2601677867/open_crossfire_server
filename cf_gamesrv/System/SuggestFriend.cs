using System.Collections.Generic;
using System.Diagnostics;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Server;

using static Network.Protocol.P_SZ;
using static Network.Protocol.MM_PK;
using static Network.Assert.ProtocolAssert;
using static cf_gamesrv.Util.GlobalVariable;
using static Network.Protocol.MM_PK.FRIEND_REWARD_RESULT;
using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.System
{
    public class CSuggestFriend : CSingleton<CSuggestFriend>
    {
        private class GIVE_LEVELUP
        {
            public int nToLev;
            public int nRewardType;
            public long nnRewardItemId;
        }
        
        private int[] aLevelFPointReward;
        private List<GIVE_LEVELUP> m_lstLevelupReward;
        private int nRewardR;
        private int m_nNewSuggestReward;
        private int m_nNewSuggestToLev;

        public CSuggestFriend()
        {
            aLevelFPointReward = new int[MAX_LEVEL];
            m_lstLevelupReward = new List<GIVE_LEVELUP>();
        }
        
        public string OnPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_FPOINT_CHECK_REQ:
                    OnFPointCheckRequest(cContext);
                    return "FPOINT_CHECK_REQ";
                case PROTOCOL_FPOINT_FIND_REQ:
                    return "FPOINT_FIND_REQ";
                case PROTOCOL_FPOINT_NEW_REQ:
                    return "FPOINT_NEW_REQ";
                case PROTOCOL_FPOINT_LIST_REQ:
                    return "FPOINT_LIST_REQ";
                case PROTOCOL_FPOINT_DELETE_REQ:
                    return "FPOINT_DELETE_REQ";
                case PROTOCOL_FPOINT_REWARD_REQ:
                    doFriendRewardReq(cContext, cPacket);
                    return "FPOINT_REWARD_REQ";
                default:
                    CServerLog.LogFPoint(
                        "[CSuggestFriend::OnPacket] invalid client packet, third class = {0}",
                        cPacket.GetThirdClass());
                    return "";
            }
        }
        
        public string OnPacket(CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_NEW_BUDDY_FPOINT_POINT_SELF:
                    return "FPOINT_POINT_SELF";
                case PROTOCOL_NEW_BUDDY_FPOINT_NEW_SELF:
                    return "FPOINT_NEW_SELF";
                case PROTOCOL_NEW_BUDDY_FPOINT_DELETE_SELF:
                    return "FPOINT_DELETE_SELF";
                case PROTOCOL_NEW_BUDDY_FPOINT_GRADUATE_SELF:
                    return "FPOINT_GRADUATE_SELF";
                case PROTOCOL_NEW_BUDDY_FPOINT_STATE_SELF:
                    return "FPOINT_STATE_SELF";
                default:
                    CServerLog.LogFPoint(
                        "[CSuggestFriend::OnPacket] invalid buddy packet, third class = {0}",
                        cPacket.GetThirdClass());
                    return "";
            }
        }

        private void OnFPointCheckRequest(CMMUserContext cContext)
        {
            if (cContext.tStatInfo.nUserID == -1) return;
            
            doFriendCheckReq(cContext);
        }

        private void doFriendCheckReq(CMMUserContext cContext)
        {
            CServerLog.LogFPoint("[CSuggestFriend::doFriendCheckReq] usn={0} : from={1}, to={2}",
                cContext.tStatInfo.nUserID, 2, 0);

            var tFriendCheck = new PROTO_FPOINT_CHECK_ACK();
            tFriendCheck.mySuggestStatus = MY_SUGGEST_STATUS.MY_SUGGEST_STATUS_CAN;
            tFriendCheck.suggestMeStatus = SUGGEST_ME_STATUS.SUGGEST_ME_STATUS_NONE;
            tFriendCheck.fpoint = cContext.tStatInfo.nFriendPoint;

            var szSleepNickName = "";
            //processRestNotice(cContext.tStatInfo.lUSN, ref szSleepNickName, 
            //    ref tFriendCheck.sleepCount, ref tFriendCheck.bSleep);

            NativeUtil.strncpy(ref tFriendCheck.sleepNickName, szSleepNickName, SF_MAX_CHARACTER_NAME_LENGTH);
            //var ci = CLocalBuddySystem.GetInstance().GetClientInfo(cContext.tStatInfo.lUSN);
            //if (ci == null)

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_FPOINT_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_FPOINT_CHECK_ACK);
            cPacket.CopyToUserDataArea(tFriendCheck);
            CServer.SendMessage(cContext, cPacket);
        }

        private bool dbUpdateNotice(long lUSN, long lFriendUSN, int iFlag, int iNotice)
        {
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_FP_RELATIONSHIP_NOTICE, out var cParser,
                lUSN, lFriendUSN, iFlag, iNotice);

            if (!bSuccess)
            {
                CServerLog.LogFPoint("[CSuggestFriend::dbUpdateNotice] InternalExecuteQuery Failed");
                return false;
            }

            if (cParser.Result != 0)
            {
                CServerLog.GetLogger().info("[CSuggestFriend::dbUpdateNotice] dbqueryfailed Failed");
                return false;
            }

            return true;
        }

        private struct Rest_tag
        {
            public long lUSN;
            public int iFriendNotice;
        }

        private void processRestNotice(long lMyUSN, ref string szSleepNickName, ref int iSleepCount, ref int bSleep)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_SUGGEST_FRIEND_REST_NOTICE, out var cParser,
                lMyUSN, lMyUSN);

            if (!bSuccess)
            {
                CServerLog.LogFPoint("[CSuggestFriend::processRestNotice] InternalExecuteQuery Failed");
                return;
            }

            iSleepCount = 0;
            bSleep = 0;

            var toSleepNotice = 0;
            long toSleepUsn = -1;
            var lstFromSleepUsers = new List<Rest_tag>();

            if (cParser.RowCount > 0)
            {
                while (cParser.Peek())
                {
                    var lUSN = cParser.GetLong(1);
                    var lFriendUSN = cParser.GetLong(2);
                    var chFriendKind = cParser.GetString(3)[0];
                    var iFriendNotice = cParser.GetInt(4);
                    var szNick = CBase64.Decode(cParser.GetString(5));
                    var szFriendNick = CBase64.Decode(cParser.GetString(6));

                    if (lUSN != 0 && lFriendUSN != 0)
                    {
                        if (lUSN != lMyUSN || (iFriendNotice & 1) != 0)
                        {
                            if (lFriendUSN == lMyUSN && (iFriendNotice & 2) == 0)
                            {
                                lstFromSleepUsers.Add(new Rest_tag()
                                {
                                    lUSN = lUSN,
                                    iFriendNotice = iFriendNotice | 2
                                });
                                if (chFriendKind == 'R')
                                {
                                    if (iSleepCount == 0) szSleepNickName = szNick;
                                    iSleepCount++;
                                }
                                else if (chFriendKind == 'Q')
                                {
                                    bSleep = 1;
                                }
                            }
                        }
                        else
                        {
                            toSleepUsn = lFriendUSN;
                            toSleepNotice = iFriendNotice | 1;
                            if (chFriendKind == 'R')
                            {
                                bSleep = 1;
                            }
                            else if (chFriendKind == 'Q')
                            {
                                if (iSleepCount == 0) szSleepNickName = szFriendNick;
                                iSleepCount++;
                            }
                        }
                    }
                }
            }

            if (toSleepUsn != -1)
            {
                dbUpdateNotice(lMyUSN, toSleepUsn, 0, toSleepNotice);
                CServerLog.LogFPoint("[CSuggestFriend::processRestNotice] toSleepUsn noticed from={0}", lMyUSN);
            }

            foreach (var tRest in lstFromSleepUsers)
            {
                dbUpdateNotice(tRest.lUSN, lMyUSN, 0, tRest.iFriendNotice);
                CServerLog.LogFPoint("[CSuggestFriend::processRestNotice] fromSleepUsn noticed to={0}", lMyUSN);
            }

            if (iSleepCount > 0) iSleepCount--;
        }

        private void doFriendRewardReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_FPOINT_REWARD_REQ tProtoFPointRewardReq;
            PROTO_FPOINT_REWARD_ACK tProtoFPointRewardAck;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoFPointRewardReq) );
            
            var nFromUserID = cContext.tStatInfo.nUserID;
            if (!CheckFromUserID(nFromUserID)) return;

            tProtoFPointRewardAck.eResult = FRIEND_REWARD_RESULT_SUCCESS;
            tProtoFPointRewardAck.rewardItem_Levels = new long[MAX_FPOINT_LEVELUP_REWARD];
            tProtoFPointRewardAck.rewardItem_Types = new long[MAX_FPOINT_LEVELUP_REWARD];
            tProtoFPointRewardAck.rewardItem_Ids = new long[MAX_FPOINT_LEVELUP_REWARD];

            var nRewardCnt = 0;

            foreach (var giveLevelup in m_lstLevelupReward)
            {
                tProtoFPointRewardAck.rewardItem_Levels[nRewardCnt] = giveLevelup.nToLev;
                tProtoFPointRewardAck.rewardItem_Types[nRewardCnt] = giveLevelup.nRewardType;
                tProtoFPointRewardAck.rewardItem_Ids[nRewardCnt] = giveLevelup.nnRewardItemId;
                
                nRewardCnt++;
                if (nRewardCnt >= MAX_FPOINT_LEVELUP_REWARD)
                    break;

                tProtoFPointRewardAck.rewardItem_Levels[MAX_FPOINT_LEVELUP_REWARD - 1] = m_nNewSuggestToLev;
                CServerLog.LogFPoint(
                    "[CSuggestFriend::doFriendRewardReq] from {0} ( {1}-{2}-{3}, {4}-{5}-{6}, {7}-{8}-{9} )",
                    nFromUserID,
                    tProtoFPointRewardAck.rewardItem_Levels[0],
                    tProtoFPointRewardAck.rewardItem_Types[0],
                    tProtoFPointRewardAck.rewardItem_Ids[0],
                    tProtoFPointRewardAck.rewardItem_Levels[1],
                    tProtoFPointRewardAck.rewardItem_Types[1],
                    tProtoFPointRewardAck.rewardItem_Ids[1],
                    tProtoFPointRewardAck.rewardItem_Levels[2],
                    tProtoFPointRewardAck.rewardItem_Types[2],
                    tProtoFPointRewardAck.rewardItem_Ids[2]);
            }

            if (nRewardCnt < MAX_FPOINT_LEVELUP_REWARD)
                tProtoFPointRewardAck.eResult = FRIEND_REWARD_RESULT_ERROR;
            
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_FPOINT_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_FPOINT_REWARD_ACK);
            cPacket.CopyToUserDataArea(tProtoFPointRewardAck);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private bool CheckFromUserID(long nUserID)
        {
            return true;
        }

        public bool Init()
        {
            return dbLoadFPoints();
        }

        private bool dbLoadFPoints()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_SUGGEST_FRIEND_RECOMMEND_REWARD, out var cParser);
            if (!bSuccess)
            {
                CServerLog.LogFPoint("[CSuggestFriend::dbLoadFPoints] InternalExecuteQuery Failed");
                return false;
            }

            var nCount = 0;
            var nFromLev = 0;
            while (cParser.Peek())
            {
                nCount++;
                var nToLev = cParser.GetInt(1);
                var cGiveType = cParser.GetString(2)[0];
                var cRewardType = cParser.GetString(3)[0];
                var nnRewardValue = cParser.GetLong(4);
                
                CServerLog.LogFPoint(
                    "[CSuggestFriend::dbLoadFPRatios] ({0}) = {1},{2},{3},{4}",
                    nCount, cGiveType, nToLev, cRewardType, nnRewardValue);

                switch (cGiveType)
                {
                    case 'B':
                    {
                        var giveLevelup = new GIVE_LEVELUP();
                        giveLevelup.nToLev = nToLev;
                        giveLevelup.nRewardType = cRewardType;
                        giveLevelup.nnRewardItemId = nnRewardValue;
                        m_lstLevelupReward.Add(giveLevelup);

                        if (m_lstLevelupReward.Count > MAX_FPOINT_LEVELUP_REWARD)
                        {
                            CServerLog.LogFPoint(
                                "[CSuggestFriend::dbLoadConfig] GIVE_LEVELUP count > MAX_FPOINT_LEVELUP_REWARD({0})",
                                MAX_FPOINT_LEVELUP_REWARD);
                        }
                        break;
                    }
                    case 'N':
                    {
                        m_nNewSuggestToLev = nToLev;
                        m_nNewSuggestReward = (int) nnRewardValue;
                        break;
                    }
                    case 'F':
                    {
                        for (var i = nFromLev; i < nToLev; i++)
                        {
                            aLevelFPointReward[i] = (int) (nnRewardValue / 1000);
                        }
                        nFromLev = nToLev;
                        break;
                    }
                }
            }
            
            for (var i = nFromLev; i < MAX_LEVEL; i++)
            {
                aLevelFPointReward[i] = 0;
            }

            return true;
        }
    }
}