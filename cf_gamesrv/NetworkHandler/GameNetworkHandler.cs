using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.NetworkHandler.Buddy;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Room;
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
using static Network.Assert.ProtocolAssert;

using static DBGWMGR.E_GDBGW_DEFS;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler : CBaseGameNetworkHandler
    {
        private static void OnMMAction(CMMUserContext cContext, CPacket cPacket)
        {
            if (cContext.tStatInfo.nUserID < 0) return;
            
            PROTO_MM_ACTION tProtoMMAction = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMMAction) );
            
            CServerLog.LogAction(
                "USN : {0} >> {1} (id = {2})", 
                cContext.tStatInfo.nUserID,
                tProtoMMAction.eAction, (short) tProtoMMAction.eAction);
        }

        private static void RoomUserCheck()
        {
            var nTickCount = NativeUtil.GetTickCount();
            for (short nChannelID = 0; nChannelID < P_SZ.MM_CHANNEL_MAX_COUNT; nChannelID++)
            for (short nRoomID = 0; nRoomID < P_SZ.MM_CHANNEL_MAX_ROOM; nRoomID++)
            {
                var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
                if (cRoomInfo.nRoomID == -1) continue;
                if (cRoomInfo.eRoomStatus != ROOMSTATUS.ROOMSTATUS_WAITING) continue;
                if (cRoomInfo.bLeagueGameRoom) continue;

                for (var teamindex = 0; teamindex < P_SZ.TEAM_INDEX_MAX_COUNT; teamindex++)
                for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER; i++)
                {
                    var nClientKeyInRoom = -1;
                    if (teamindex == P_SZ.TEAM_INDEX_BLACK_LIST)
                        nClientKeyInRoom = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                    else if (teamindex == P_SZ.TEAM_INDEX_GLOBAL_RISK)
                        nClientKeyInRoom = cRoomInfo.m_aBlackListPlayers[i].nClientKey;

                    if (nClientKeyInRoom >= 0)
                    {
                        var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);

                        if (cContext != null && cContext.tStatInfo.eRoomLocation != ROOMLOCATION.RL_ROOM)
                        {
                            if (cContext.tStatInfo.nRoomLocationLimitTick +
                                (1 + 0.15) * P_SZ.MAX_ROOM_LOCATION_LIMIT_TIME * 1000 <= nTickCount)
                            {
                                LeaveRoomNSend(cContext, true);
                            }
                        }
                    }
                }
            }
        }
        
        private static void AliveCheckInRoom()
        {
            var nTickCount = NativeUtil.GetTickCount();
            
            for (short nChannelID = 0; nChannelID < P_SZ.MM_CHANNEL_MAX_COUNT; nChannelID++)
            for (short nRoomID = 0; nRoomID < P_SZ.MM_CHANNEL_MAX_ROOM; nRoomID++)
            {
                var nUserCount = g_pChannelMgmt.GetRoomWaitUserClientKeyAndBossState(nChannelID, nRoomID, 
                    out var aClientKeys, out var aBossStates);

                for (var i = 0; i < nUserCount; i++)
                {
                    var cContext = CMainServer.GetNetworkManager().GetSocketContext(aClientKeys[i]);
                    if (cContext != null && cContext.tStatInfo.nUserID != -1 &&
                        cContext.tStatInfo.nChannelID != -1 && cContext.tStatInfo.nRoomID != -1)
                    {
                        if (nTickCount - cContext.tStatInfo.nRoomActionTick >= 120 * 1000)
                        {
                            if (cContext.tStatInfo.eRoomLocation == ROOMLOCATION.RL_ROOM)
                            {
                                var nLeaveRet = g_pChannelMgmt.LeaveRoom(nChannelID, nRoomID, cContext.nClientKey, out _, out _);
                                if (nLeaveRet == -2) continue;
                                if (nLeaveRet == -1 || nLeaveRet == -3)
                                {
                                    SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_REMOVE, aClientKeys[i], -1, -1 ,-1);
                                }
                                
                                var cPacket = new CPacket();
                                var tProtoForceRoomLeaveRet = new PROTO_FORCE_ROOMLEAVE_RESULT();
                                tProtoForceRoomLeaveRet.eResult = FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_TIMEOUT;
                                
                                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                                cPacket.SetSecondClass(PROTOCOL_FORCE_ROOMLEAVE_RESULT);
                                cPacket.CopyToUserDataArea(tProtoForceRoomLeaveRet);
                                CServer.SendMessage(cContext, cPacket);

                                SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_REMOVE, cContext.nClientKey);
                                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
                                if (CheckAIModeHostMove(nChannelID, nRoomID, out var nMoveClientKey))
                                    SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_MOVE, nMoveClientKey);
                                SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_ADD, cContext);
                                if (aBossStates[i]) SendRoomBossChange(nChannelID, nRoomID);

                                cContext.tStatInfo.iUserInChannelLobby = 2;
                                cContext.tStatInfo.nRoomID = -1;
                                CBuddyUtil.OnLocalUserLocationChanged(cContext);
                            }
                            else
                            {
                                cContext.tStatInfo.nRoomActionTick = nTickCount;
                            }
                        }
                    }
                }
            }
        }
        
        private static void SendAcceptResult(ACCEPTRESULT eResult, CMMUserContext token)
        {
            // @ResultCode:
            //   1: Success
            //   2, 3: Server is currently full, please try again later
            //   4: Server is busy
            
            var tAcceptResult = new PROTO_ACCEPT_RESULT();
            tAcceptResult.eResult = eResult;
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_ACCEPT_RESULT);
            cPacket.CopyToUserDataArea(tAcceptResult);
            CServer.SendMessage(token, cPacket);
        }
        
        public void OnAccept(IUserTokenBase tokenBase)
        {
            var cContext = (CMMUserContext) tokenBase;

            cContext.nClientAddr = NativeUtil.inet_addr(cContext.IPAddress.ToString());
            
            CServerLog.GetLogger().info("Accepted from client ({0}, {1})", 
                cContext.IPAddress.ToString(), cContext.RemotePort);
            SendAcceptResult(ACCEPTRESULT.SERVER_SUCCESS, cContext);
        }

        private string OnChattingSupervisorNetworkMsg(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetFirstClass())
            {
                case PROTOCOL_CHATTING:
                    return OnNetworkChattingMsg(cContext, cPacket);
                case PROTOCOL_SUPERVISOR:
                    return OnSupervisorMsg(cContext, cPacket);
                default:
                    return null;
            }
        }

        public string OnNetworkMsg(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetFirstClass())
            {
                case PROTOCOL_MATCHMAKING:
                    cContext.tStatInfo.nLastRecvTick = NativeUtil.GetTickCount();
                    if (cPacket.GetSecondClass() != PROTOCOL_PING &&
                        (cPacket.GetSecondClass() <= PROTOCOL_ONLINE_HOUR ||
                        cPacket.GetSecondClass() > PROTOCOL_ANTIBOT_DYNAMIC))
                        cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
                    return OnDefaultMMConnectMsg(cContext, cPacket);
                case PROTOCOL_MM_FIRST:
                    cContext.tStatInfo.nLastRecvTick = NativeUtil.GetTickCount();
                    cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
                    return OnMMConnectMsg(cContext, cPacket);
                case PROTOCOL_CHATTING:
                case PROTOCOL_SUPERVISOR:
                    cContext.tStatInfo.nLastRecvTick = NativeUtil.GetTickCount();
                    cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();

                    if (cContext.tStatInfo.nUserID <= 0)
                    {
                        CServerLog.GetLogger().info("PROTOCOL_CHATTING, PROTOCOL_SUPERVISOR : CloseClient");
                        CServerLog.GetLogger().etcinfo(
                            "[CloseClient()Ex]usn({0}), (CASE 3) pSockContext->tStatInfo.nUserID <= 0",
                            cContext.tStatInfo.nUserID);
                        return "";
                    }
                    
                    return OnChattingSupervisorNetworkMsg(cContext, cPacket);
                case PROTOCOL_CLANMGMT:
                    return OnClanMgmtMsg(cContext, cPacket);
                case PROTOCOL_SPECTATING:
                    if (cPacket.GetSecondClass() == PROTOCOL_SPECTATING_SECOND)
                        CSpectatingNetworkHandler.OnClientPacket(cContext, cPacket);
                    return "SPECTATING";
                case PROTOCOL_NEW_BUDDY_CTM:
                    CCTMBuddyHander.OnClientPacket(cContext, cPacket);
                    return "";
                case PROTOCOL_NEW_BUDDY_GROUP:
                    CGroupBuddyHandler.OnClientGroupPacket(cContext, cPacket);
                    return "";
                case PROTOCOL_MM_ACTION:
                    OnMMAction(cContext, cPacket);
                    return "";
                case PROTOCOL_GAME_SERVER_PUSH_PACKET:
                    if (cContext != null) return "";
                    switch (cPacket.GetSecondClass())
                    {
                        case PROTOCOL_ALIVE_CHECK_IN_ROOM:
                            AliveCheckInRoom();
                            break;
                        case PROTOCOL_ANTI_ADD_INFO:
                            break;
                        case PROTOCOL_ROOM_USER_CHECK:
                            RoomUserCheck();
                            break;
                    }
                    return "";
                default:
                    return null;
            }
        }
    }
}