using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.MgmtNetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Host;
using Network.Server;
using Network.SharedFolder;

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
    public partial class CGameNetworkHandler
    {
        // 1.0 SETREADY (71) carries a single byte and is answered with one fixed 8-byte
        // frame at class (1, 72): the new ready state at +0x00 and the int result at
        // +0x04.  The request byte itself is never read, the room manager flips the
        // slot's state; a request of another length from a user standing in a room gets
        // no answer at all, and a user outside a room only gets the unknown-error
        // result.
        private const int MM_SETREADY_REQUEST_SIZE_10 = 0x01;
        private const int MM_SETREADY_RESULT_SIZE_10 = 0x08;

        private static void OnSetReady(CMMUserContext cContext, CPacket cPacket)
        {
            var tData = new byte[MM_SETREADY_RESULT_SIZE_10];

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            var bReadyState = false;
            SETREADY_RESULT eResult;

            if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                eResult = SETREADY_RESULT.SETREADY_UNKNOWNERROR;
            }
            else
            {
                var wSize = cPacket.GetReceivedSize();
                if (wSize != MM_SETREADY_REQUEST_SIZE_10)
                {
                    CServerLog.GetLogger().info("[SETREADY] bad request size = {0}", wSize);
                    return;
                }

                switch (g_pChannelMgmt.ChangeReadyState(
                            nChannelID, nRoomID, cContext.nClientKey, ref bReadyState))
                {
                    case -2:
                        eResult = SETREADY_RESULT.SETREADY_WRONGUSER;
                        break;
                    case -1:
                        eResult = SETREADY_RESULT.SETREADY_PLAYINGROOM;
                        break;
                    case 1:
                        eResult = SETREADY_RESULT.SETREADY_SUCCESS;
                        break;
                    default:
                        eResult = SETREADY_RESULT.SETREADY_UNKNOWNERROR;
                        break;
                }
            }

            tData[0x00] = (byte) (bReadyState ? 1 : 0);
            WriteRoom10Int32(tData, 0x04, (int) eResult);

            SendRoom10SetReadyResult(cContext, tData, eResult);

            if (eResult != SETREADY_RESULT.SETREADY_SUCCESS)
            {
                CServerLog.GetLogger().error(
                    "[PROTOCOL_SETREADY] FAIL!!! CHANNEL : {0}, ROOM : {1}, RESULT : {2}",
                    nChannelID, nRoomID, (int) eResult);
                return;
            }

            BroadcastChangeReady(cContext, bReadyState);
            CServerLog.GetLogger().info("[PROTOCOL_SETREADY] {0} READY STATE : {1}!!!",
                cContext.tStatInfo.szCallName, bReadyState);
        }

        private static void SendRoom10SetReadyResult(CMMUserContext cContext, byte[] tData,
            SETREADY_RESULT eResult)
        {
#if DEBUG
            CServerLog.GetLogger().packet("[SETREADY] sent {0} bytes, result = {1}",
                tData.Length, (int) eResult);
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_SETREADY_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }
        
        private static void OnHostReport(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_HOST_REPORT tProtoHostReport = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoHostReport) );
            
            var tProtoHostReportResult = new PROTO_HOST_REPORT_RESULT();

            if (tProtoHostReport.nReportType >= MM_PK.HOST_REPORT.HOST_REPORT_MAX)
            {
                tProtoHostReportResult.eResult = MM_PK.HOST_REPORT_RESULT.HOST_REPORT_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            var szReportMsg = NativeUtil.BArrToStr(tProtoHostReport.strReportMsg);
            var bSuccess = CServerDataManager.ExecuteLogSP(
                STORE_SEND_CRIME, out var cParser,
                cContext.tStatInfo.nUserID, tProtoHostReport.nDestUSN, 
                (int) tProtoHostReport.nReportType, szReportMsg);
            if (!bSuccess)
            {
                tProtoHostReportResult.eResult = MM_PK.HOST_REPORT_RESULT.HOST_REPORT_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result == -2)
                    tProtoHostReportResult.eResult = MM_PK.HOST_REPORT_RESULT.HOST_REPORT_ERROR_LIMIT_COUNT;
                else
                    tProtoHostReportResult.eResult = MM_PK.HOST_REPORT_RESULT.HOST_REPORT_ERROR;
                
                goto SEND_RESULT;
            }

            tProtoHostReportResult.eResult = MM_PK.HOST_REPORT_RESULT.HOST_REPORT_SUCCESS;

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_HOST_REPORT_RESULT);
            cPacket.CopyToUserDataArea(tProtoHostReportResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnHostBanUser(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_HOST_BANUSER tHostBanUser = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tHostBanUser) );
            
            var tHostBanUserResult = new PROTO_HOST_BANUSER_RESULT();

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            var cBanUserContext = CMainServer.GetNetworkManager().GetSocketContextByUSN(tHostBanUser.iBannedUserUSN);

            string szBannedUser;
            if (cBanUserContext != null)
                szBannedUser = cBanUserContext.tStatInfo.szCallName;
            else
                szBannedUser = "not found";
            
            CServerLog.GetLogger().info(
                "[PROTOCOL_HOST_BANUSER] CHANNEL ID: {0}, ROOM ID: {1} BannedUser: {2} USN: {3} / SockCtx: {4}",
                nChannelID, nRoomID, szBannedUser, tHostBanUser.iBannedUserUSN, cContext);
            
            if (nChannelID == -1 || nRoomID == -1)
            {
                tHostBanUserResult.eResult = HOST_BANUSER_RESULT.BANUSER_UNKNOWN_ERROR;
                goto SEND_RESULT;
            }

            var nBossClientKey = g_pChannelMgmt.GetBossClientKey(nChannelID, nRoomID);
            var nHostClientKey = g_pChannelMgmt.GetHostKey(nChannelID, nRoomID);

            if (nBossClientKey < 0 || nBossClientKey != cContext.nClientKey
                                   || cBanUserContext == null)
            {
                CServerLog.GetLogger().info(
                    "[BANUSER_NOTHOST] CHANNEL ID: {0}, ROOM ID: {1} USN: {2} - Not Host: {3}",
                    nChannelID, nRoomID, tHostBanUser.iBannedUserUSN, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }
            
            tHostBanUserResult.eResult = HOST_BANUSER_RESULT.BANUSER_SUCCESS;

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo.eRoomStatus != ROOMSTATUS.ROOMSTATUS_PLAYING &&
                cRoomInfo.eRoomStatus != ROOMSTATUS.ROOMSTATUS_PLAYING_P_ENTER)
            {
                tHostBanUserResult.eResult = HOST_BANUSER_RESULT.BANUSER_NOTPLAYING;
                CServerLog.GetLogger().info(
                    "[BANUSER_NOTPLAYING] CHANNEL ID: {0}, ROOM ID: {1} BannedUser: {2} USN: {3} USN: {4} - Room is not playing",
                    nChannelID, nRoomID, szBannedUser, tHostBanUser.iBannedUserUSN, tHostBanUser.iBannedUserUSN);
                goto SEND_RESULT;
            }

            if (g_pChannelMgmt.AddBanUser(nChannelID, nRoomID, tHostBanUser.iBannedUserUSN) != 0)
            {
                tHostBanUserResult.eResult = HOST_BANUSER_RESULT.BANUSER_UNKNOWN_ERROR;
                CServerLog.GetLogger().info(
                    "[BANUSER_UNKNOWN_ERROR] CHANNEL ID: {0}, ROOM ID: {1} BannedUser: {2} USN: {3}",
                    nChannelID, nRoomID, szBannedUser, tHostBanUser.iBannedUserUSN, tHostBanUser.iBannedUserUSN);
                goto SEND_RESULT;
            }

            tHostBanUserResult.eResult = HOST_BANUSER_RESULT.BANUSER_SUCCESS;
            CServerLog.GetLogger().info(
                "[BANUSER_SUCCESS] CHANNEL ID: {0}, ROOM ID: {1} BannedUser: {2} USN: {3}",
                nChannelID, nRoomID, szBannedUser, tHostBanUser.iBannedUserUSN, tHostBanUser.iBannedUserUSN);

            cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GAME_YOUBANNED);
            CMainServer.GetNetworkManager().SendPacket(cBanUserContext.nClientKey, cPacket);
            
            SEND_RESULT:
            cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_HOST_BANUSER_RESULT);
            cPacket.CopyToUserDataArea(tHostBanUserResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        // 1.0 PROTOCOL_FORCE_ROOMLEAVE (69) carries only the 13-byte name of the player to
        // kick, and both answers - the host's result and the notice sent to the victim - are
        // one 4-byte int at class (1, 70) (original handler 0x451b83). The 3.0 request struct
        // is 14 bytes wide, so every 1.0 kick failed the size check and got no answer at all.
        private const int MM_FORCE_ROOMLEAVE_REQUEST_SIZE_10 = 0x0D;
        private const int MM_FORCE_ROOMLEAVE_RESULT_SIZE_10 = 0x04;

        private static void OnForceRoomLeave(CMMUserContext cContext, CPacket cPacket)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            var nClientKeyInRoom = -1;
            CMMUserContext cContextInRoom = null;

            if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_UNKNOWNERROR);
                return;
            }

            var wSize = cPacket.GetReceivedSize();
            if (wSize != MM_FORCE_ROOMLEAVE_REQUEST_SIZE_10)
            {
                CServerLog.GetLogger().info("[FORCE_ROOMLEAVE] bad request size = {0}", wSize);
                return;
            }

            var szCharacterName = ReadRoom10String(cPacket.GetPacketData(), 0x06,
                MM_FORCE_ROOMLEAVE_REQUEST_SIZE_10);

            if (cContext.tStatInfo.szCallName == szCharacterName)
            {
                SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_WRONGTARGET);
                return;
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo == null)
            {
                SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_UNKNOWNERROR);
                return;
            }

            // The original only refuses a room that is already playing, so a room still
            // accepting late entrants can kick.
            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
            {
                SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_WRONGUSER);
                return;
            }

            var bIsBoss = false;
            var nSelfSlotIndex = 0;
            for (; nSelfSlotIndex < P_SZ.MM_ROOM_TEAM_MAX_USER; nSelfSlotIndex++)
            {
                if (cRoomInfo.m_aBlackListPlayers[nSelfSlotIndex].nClientKey == cContext.nClientKey)
                {
                    bIsBoss = cRoomInfo.m_aBlackListPlayers[nSelfSlotIndex].bIsBoss;
                    break;
                }

                if (cRoomInfo.m_aGlobalRiskPlayers[nSelfSlotIndex].nClientKey == cContext.nClientKey)
                {
                    bIsBoss = cRoomInfo.m_aGlobalRiskPlayers[nSelfSlotIndex].bIsBoss;
                    break;
                }
            }

            if (nSelfSlotIndex == P_SZ.MM_ROOM_TEAM_MAX_USER)
            {
                SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_WRONGUSER);
                return;
            }

            if (!bIsBoss)
            {
                SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_NOTBOSS);
                return;
            }

            var nTargetSlotIndex = 0;
            for (; nTargetSlotIndex < P_SZ.MM_ROOM_TEAM_MAX_USER; nTargetSlotIndex++)
            {
                if (cRoomInfo.m_aBlackListPlayers[nTargetSlotIndex].nClientKey >= 0 && 
                    cRoomInfo.m_aBlackListPlayers[nTargetSlotIndex].nClientKey != 10000)
                {
                    nClientKeyInRoom = cRoomInfo.m_aBlackListPlayers[nTargetSlotIndex].nClientKey;
                    cContextInRoom = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                    if (cContextInRoom != null && cContextInRoom.tStatInfo.szCallName == szCharacterName)
                        break;
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[nTargetSlotIndex].nClientKey >= 0 && 
                    cRoomInfo.m_aGlobalRiskPlayers[nTargetSlotIndex].nClientKey != 10000)
                {
                    nClientKeyInRoom = cRoomInfo.m_aGlobalRiskPlayers[nTargetSlotIndex].nClientKey;
                    cContextInRoom = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                    if (cContextInRoom != null && cContextInRoom.tStatInfo.szCallName == szCharacterName)
                        break;
                }
            }

            if (nTargetSlotIndex == P_SZ.MM_ROOM_TEAM_MAX_USER)
            {
                SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_WRONGTARGET);
                return;
            }

            var nLeaveRoomRet = g_pChannelMgmt.LeaveRoom(nChannelID, nRoomID, nClientKeyInRoom, out _, out _);

            if (nLeaveRoomRet != -2)
            {
                CServerLog.GetLogger().etcinfo(
                    "<<<iUserInChannelLobby>> PROTOCOL_FORCE_ROOMLEAVE : {0} CHANNEL : {1} ROOM ======================== {2}[{3}]",
                    nChannelID,
                    nRoomID,
                    cContextInRoom.tStatInfo.szCallName,
                    cContext.tStatInfo.nUserID);
            }

            SendRoom10ForceRoomLeaveResult(cContext, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_SUCCESS);

            // The original stops right here when the room manager refused the leave.
            if (nLeaveRoomRet == -2)
            {
                return;
            }

            SendRoom10ForceRoomLeaveResult(cContextInRoom, FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_BANNED);

            SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_REMOVE, nClientKeyInRoom);
            if (CheckAIModeHostMove(nChannelID, nRoomID, out var nMoveClientKey))
                SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_MOVE, nMoveClientKey);

            g_pChannelMgmt.AddBanUser(nChannelID, nRoomID, cContextInRoom.tStatInfo.nUserID);

            if (nLeaveRoomRet == 0 &&
                CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                var nClanID = -1;
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_REMOVE_VSCLAN, -1, nChannelID, nRoomID, nClanID);
                // todo...
            }
            else
            {
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
            }
           
            SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_ADD, cContextInRoom);

            cContextInRoom.tStatInfo.iUserInChannelLobby = 2;
            cContextInRoom.tStatInfo.nRoomID = -1;

            CBuddyUtil.OnLocalUserLocationChanged(cContextInRoom);
        }

        private static void SendRoom10ForceRoomLeaveResult(CMMUserContext cContext,
            FORCE_ROOMLEAVE_RESULT eResult)
        {
            var tData = new byte[MM_FORCE_ROOMLEAVE_RESULT_SIZE_10];
            WriteRoom10Int32(tData, 0x00, (int) eResult);

#if DEBUG
            CServerLog.GetLogger().packet("[FORCE_ROOMLEAVE] sent to {0}, result = {1}",
                cContext.tStatInfo.szCallName, (int) eResult);
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_FORCE_ROOMLEAVE_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        private static void OnStartHostResult(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_START_HOST_RESULT tStartHostResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tStartHostResult) );
            
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_START_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} is not in room!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                return;
            }

            if (nChannelID < 0 || nChannelID >= P_SZ.MM_CHANNEL_MAX_COUNT ||
                nRoomID < 0 || nRoomID >= P_SZ.MM_CHANNEL_MAX_ROOM ||
                g_pChannelMgmt.GetHostKey(nChannelID, nRoomID) != cContext.nClientKey)
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_START_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} is not in room or not host!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                return;
            }
            
            ProcessStartHostResult(nChannelID, nRoomID, ref tStartHostResult, cContext.nClientKey);
        }
        
        private static void OnJoinHostResult(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_JOIN_HOST_RESULT tJoinHostResult = default;
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            CServerLog.GetLogger().info(
                "[PROTOCOL_JOIN_HOST_RESULT] recved CHANNEL ID : {0}, ROOM ID : {1} / {2} ",
                nChannelID, nRoomID, cContext.tStatInfo.szCallName);
            
            if (cContext.tStatInfo.iUserInChannelLobby != 3 ||
                nChannelID < 0 || nChannelID >= P_SZ.MM_CHANNEL_MAX_COUNT ||
                nRoomID < 0 || nRoomID >= P_SZ.MM_CHANNEL_MAX_ROOM)
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} was already exited!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                return;
            }

            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tJoinHostResult) );
            
            if (g_pChannelMgmt.GetHostKey(nChannelID, nRoomID) != cContext.nClientKey)
            {
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_JOINHOST_INFO);
                
                var tJoinHost = new PROTO_JOINHOST_INFO();
                tJoinHost.byDummy = 1;
                tJoinHost.eResult = JOIN_HOST_RESULT.JOINHOST_FAILED;
                tJoinHost.nMapType = -1;
                tJoinHost.gameAddr = 0;
                tJoinHost.gamePort = 0;
                tJoinHost.szGameLogSerial = "";
                tJoinHost.byRankMatchMode = 0;
                tJoinHost.stMainBadgeInfo = cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo;

                CServer.SendMessage(cContext, cPacket);

                for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
                {
                    var nClientKeyInRoom = g_pChannelMgmt.GetClientKeyInRoom(nChannelID, nRoomID, i);
                    if (nClientKeyInRoom < 0 || nClientKeyInRoom == 10000) continue;
                    
                    var cContextInRoom = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                    if (cContextInRoom == null) continue;
                    if (cContextInRoom.tStatInfo.nUserID != tJoinHostResult.iUserID) continue;
                    
                    g_pChannelMgmt.SetLocked(nChannelID, nRoomID, i, true);
                    g_pChannelMgmt.SetPlay(nChannelID, nRoomID, nClientKeyInRoom, false, false, out _, out _);
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_JOIN_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} is JoinGame Failed!!!!",
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                    break;
                }

                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / PROTOCOL_JOINHOST_INFO FAILED : iKey is Not HostKey",
                    nChannelID, nRoomID);
                return;
            }
            
            ProcessJoinHostResult(nChannelID, nRoomID, ref tJoinHostResult);
        }

        private static void OnJoinGame(CMMUserContext cContext, CPacket cPacket)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            var tJoinGameRet = new PROTO_JOINGAME_RESULT();

            if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_UNKNOWNERROR;
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / {2} is not in Room Looby!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }
            
            if (nChannelID == -1 || nRoomID == -1)
            {
                tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_UNKNOWNERROR;
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / {2} is already exited!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }

            if (g_pChannelMgmt.AmIBanned(nChannelID, nRoomID, cContext.tStatInfo.nUserID))
            {
                tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_BANNED;
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / {2} is banned user!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);

            var nGRPlayers = 0;
            var nBLPlayers = 0;
            var nSelectedTeamIndex = 0;
            var nSelectedSlotIndex = 0;
            var bStartMember = false;
            var bPlay = false;
            var nSlotIndexInRoom = 0;
            for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].bPlay &&
                    !cRoomInfo.m_aGlobalRiskPlayers[i].bIsObserver)
                {
                    nGRPlayers++;
                }
                
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aBlackListPlayers[i].bPlay &&
                    !cRoomInfo.m_aBlackListPlayers[i].bIsObserver)
                {
                    nBLPlayers++;
                }

                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == cContext.nClientKey)
                {
                    nSelectedTeamIndex = P_SZ.TEAM_INDEX_BLACK_LIST;
                    nSlotIndexInRoom = i;
                    bPlay = cRoomInfo.m_aBlackListPlayers[i].bPlay;
                    bStartMember = cRoomInfo.m_aBlackListPlayers[i].bStartMember;
                    nSelectedSlotIndex = i;
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == cContext.nClientKey)
                {
                    nSelectedTeamIndex = P_SZ.TEAM_INDEX_GLOBAL_RISK;
                    nSlotIndexInRoom = i + P_SZ.MM_ROOM_TEAM_MAX_USER;
                    bPlay = cRoomInfo.m_aGlobalRiskPlayers[i].bPlay;
                    bStartMember = cRoomInfo.m_aGlobalRiskPlayers[i].bStartMember;
                    nSelectedSlotIndex = i;
                }
            }

            if (g_pChannelMgmt.GetIsLoading(nChannelID, nRoomID))
            {
                tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_WAITING_START;
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / Room Status is Loading But Client({2}) Sended!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }

            if (bPlay)
            {
                tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_WAITING_START;
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / Client({2}) Sended Already!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }

            if (bStartMember)
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / {2}'s Start Memberl!!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                return;
            }
            
            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
            {
                var cAIIntrusionItem = cContext.cInven.GetItemByCode(
                    ITEM_TYPE.IT_FUNC, CAIMode.GetInstance().GetIntrusionCoinItemCode());
                
                if (g_pChannelMgmt.IsAIQuitUser(nChannelID, nRoomID, cContext.tStatInfo.nUserID))
                {
                    tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_AI_QUITUSER;
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_JOIN_GAME] JOINGAME_AI_QUITUSER CHANNEL ID : {0}, ROOM ID : {1} / Client({2}) ",
                        nChannelID, nRoomID, cContext.tStatInfo.nUserID);
                    goto SEND_RESULT;
                }

                if (cRoomInfo.eWinCondition == DEATHMATCHTYPE.DEATHMATCHTYPE_EASY && cRoomInfo.cRound >= 17
                    || cRoomInfo.eWinCondition == DEATHMATCHTYPE.DEATHMATCHTYPE_NORMAL && cRoomInfo.cRound >= 25
                    || cRoomInfo.eWinCondition == DEATHMATCHTYPE.DEATHMATCHTYPE_HARD && cRoomInfo.cRound >= 25)
                {
                    if (cAIIntrusionItem == null || cAIIntrusionItem.GetGauge() == 0)
                    {
                        if (cRoomInfo.eWinCondition == DEATHMATCHTYPE.DEATHMATCHTYPE_EASY)
                            tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_AI_ROUNDLIMIT_EASY;
                        else
                            tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_AI_ROUNDLIMIT_NORMAL;
                        goto SEND_RESULT;
                    }
                }
            }

            tJoinGameRet.gameAddr = cRoomInfo.dwGameAddr;
            tJoinGameRet.gamePort = cRoomInfo.dwGamePort;
            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_WAITING)
            {
                tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_NOTSTART;
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} /  Room Status is not playing But Client({2}) Sended !!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }

            tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_SUCCESS;

            // put modes that not require balance check here...
            if (cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_DEATHMATCH && 
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO && 
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO3 && 
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO4 && 
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD && 
                !cRoomInfo.bLeagueGameRoom)
            {
                if (nSelectedTeamIndex == P_SZ.TEAM_INDEX_GLOBAL_RISK &&
                    !cRoomInfo.m_aGlobalRiskPlayers[nSelectedSlotIndex].bIsObserver &&
                    nGRPlayers - nBLPlayers > 0)
                {
                    tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_NOBALANCE;
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / {2} select :::GR::: Team But GR > BL!!",
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                    goto SEND_RESULT;
                }

                if (nSelectedTeamIndex == P_SZ.TEAM_INDEX_BLACK_LIST &&
                    !cRoomInfo.m_aBlackListPlayers[nSelectedSlotIndex].bIsObserver &&
                    nBLPlayers - nGRPlayers > 0)
                {
                    tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_NOBALANCE;
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / {2} select :::BL::: Team But BL > GR!!",
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                    goto SEND_RESULT;
                }
            }
            
            tJoinGameRet.sHostTeam = cRoomInfo.sHostTeam;
            tJoinGameRet.sHostIndex = cRoomInfo.sHostIndex;
            if (!cRoomInfo.m_bCSModeFlag &&
                (tJoinGameRet.sHostTeam < 0 || tJoinGameRet.sHostIndex < 0))
            {
                tJoinGameRet.eResult = JOINGAME_RESULT.JOINGAME_NOTSTART;
                CServerLog.GetLogger().info(
                    "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1} / Room Status is playing But no selecting HOST INFO({2})!!",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                goto SEND_RESULT;
            }
            
            SEND_RESULT:
            if (tJoinGameRet.eResult != JOINGAME_RESULT.JOINGAME_SUCCESS)
            {
                tJoinGameRet.sHostTeam = -1;
                tJoinGameRet.sHostIndex = -1;
            }
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_JOINGAME_RESULT);
            cPacket.CopyToUserDataArea(tJoinGameRet);
            CServer.SendMessage(cContext, cPacket);

            if (tJoinGameRet.eResult != JOINGAME_RESULT.JOINGAME_SUCCESS)
            {
                if (tJoinGameRet.eResult == JOINGAME_RESULT.JOINGAME_WAITING_START)
                    g_pChannelMgmt.SetForceReadyPlay(nChannelID, nRoomID, cContext.nClientKey, true);
                return;
            }

            g_pChannelMgmt.SetPlay(nChannelID, nRoomID, cContext.nClientKey, true, true, out _, out _);
            CServerLog.GetLogger().info(
                "[PROTOCOL_JOIN_GAME] CHANNEL ID : {0}, ROOM ID : {1}, usn : {2} / Client({3}) JOINGAME_SUCCESS !!",
                nChannelID, nRoomID, cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName);

            cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            
            var tResult = new PROTO_GMGMT_GAMEJOIN();

            for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == cContext.nClientKey)
                {
                    CopyUserInfo(ref tResult.tProtoJoinHost.sUserInfo,
                        ref cRoomInfo.m_aBlackListPlayers[i], i, cRoomInfo.bEliteMode, cRoomInfo.eGameRule,
                        cRoomInfo.nRealMapType);
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == cContext.nClientKey)
                {
                    CopyUserInfo(ref tResult.tProtoJoinHost.sUserInfo,
                        ref cRoomInfo.m_aGlobalRiskPlayers[i], i, cRoomInfo.bEliteMode, cRoomInfo.eGameRule,
                        cRoomInfo.nRealMapType);
                }
            }

            if (cRoomInfo.m_bCSModeFlag)
            {
                tResult.dwGameServerManagerKeyIP = cRoomInfo.dwGameServerManagerKeyIP;
                tResult.nGameServerManagerKey = cRoomInfo.nGameServerManagerKey;
                tResult.nChannelNumber = cContext.tStatInfo.nChannelID;
                tResult.nRoomNumber = cContext.tStatInfo.nRoomID;
                tResult.tRound = cRoomInfo.cRound;
                
                // 1.0 2/09 (0x368): gsmIP, gsmKey, ch, room + the 0x35C user record.
                CGmsLink10.SendGameJoin10(ref tResult);
            }
            else
            {
                cPacket = new CPacket();
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_JOIN_HOST);
                cPacket.CopyToUserDataArea(tResult.tProtoJoinHost);
                CMainServer.GetNetworkManager().SendPacket(g_pChannelMgmt.GetHostKey(nChannelID, nRoomID), cPacket);
            }
        }
        
        private static void OnStartGame(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_START_GAME tStartGame = default;
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            // 1.0 client sends PROTOCOL_START_GAME (0x42) with an EMPTY payload
            // (9-byte frame = header+classes+tail, zero user data). The 5-byte
            // PROTO_START_GAME only arrives from 3.0-era clients. When the
            // payload is missing, leave tStartGame default and fall back to the
            // room's own map type at the SetRealMapType call below.
            var bHasStartGamePayload =
                cPacket.GetReceivedSize() - P_SZ.PROTOCOL_NON_USER_AREA_SIZE >= 5; // sizeof(PROTO_START_GAME), Pack=1
            if (bHasStartGamePayload)
            {
                PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tStartGame) );
            }

            var tResult = new PROTO_STARTGAME_RESULT();
            tResult.eResult = STARTGAME_RESULT.STARTGAME_SUCCESS;
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_STARTGAME_RESULT);

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (nChannelID == -1 || nRoomID == -1)
            {
                tResult.eResult = STARTGAME_RESULT.STARTGAME_NOT_IN_WAITROOM;
                CServerLog.PrintGameRoomLog(
                    "[[ERROR]]USER_NOT_IN_WAITROOM_1,USN:{0},CHANNEL_INDEX:{1},ROOM_INDEX:{2}",
                    cContext.tStatInfo.nUserID, nChannelID, nRoomID);
            }
            else if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                tResult.eResult = STARTGAME_RESULT.STARTGAME_NOT_IN_WAITROOM;
                CServerLog.PrintGameRoomLog(
                    "[[ERROR]]USER_NOT_IN_WAITROOM_2,USN:{0},USER_STAT:{1},CHANNEL_INDEX:{2},ROOM_INDEX:{3}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.iUserInChannelLobby, nChannelID, nRoomID);
            }
            else if (cRoomInfo.bStarted)
            {
                tResult.eResult = STARTGAME_RESULT.STARTGAME_ALREADYSTART;
                CServerLog.PrintGameRoomLog(
                    "[[ERROR]]ROOM_ALREADY_START,USN:{0},CHANNEL_INDEX:{1},ROOM_INDEX:{2}",
                    cContext.tStatInfo.nUserID, nChannelID, nRoomID);
            }
            else
            {
                var nBossClientKey = g_pChannelMgmt.GetBossClientKey(nChannelID, nRoomID);
                if (nBossClientKey == cContext.nClientKey)
                {
                    if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                        cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2 ||
                        cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD3)
                    {
                        var AI_LimitUserCount = CServerConfig.GetAIMinStartUser();
                        cRoomInfo.CheckAIModeAllReady(AI_LimitUserCount, out var nRoomReadyUser);
                        
                        if (nRoomReadyUser < AI_LimitUserCount)
                        {
                            tResult.eResult = STARTGAME_RESULT.STARTGAME_NOT_ENOUGH_USER;
                            CServerLog.PrintGameRoomLog(
                                "[[ERROR]]NOT_ENOUGH_USER,USN:{0},nReadyUser({1})<AI_LimitUserCount({2})",
                                cContext.tStatInfo.nUserID, nRoomReadyUser, AI_LimitUserCount);
                        }

                        // check...
                        if (tResult.eResult == STARTGAME_RESULT.STARTGAME_SUCCESS)
                        {
                            if (!CMapManager.IsExtendUserAIMap(cRoomInfo.nMapType) &&
                                cRoomInfo.nGlobalRiskUserCnt > 4)
                            {
                                tResult.eResult = STARTGAME_RESULT.STARTGAME_OVER_USER_COUNT;
                                CServerLog.PrintGameRoomLog(
                                    "[[ERROR]]OVER_USER_COUNT, USN:{0},nCurrentUser({1})",
                                    cContext.tStatInfo.nUserID, cRoomInfo.nGlobalRiskUserCnt);
                            }
                        }
                    }
                    else if (!g_pChannelMgmt.IsAllReady(nChannelID, nRoomID, ROOMSTATUS.ROOMSTATUS_PLAYING))
                    {
                        tResult.eResult = STARTGAME_RESULT.STARTGAME_NOTREADY;
                    }
                }
                else
                {
                    tResult.eResult = STARTGAME_RESULT.STARTGAME_NOT_IN_WAITROOM;
                    CServerLog.PrintGameRoomLog(
                        "[[ERROR]]USER_NOT_BOSS,USN:{0},CHANNEL_INDEX:{1},ROOM_INDEX:{2}",
                        cContext.tStatInfo.nUserID, nChannelID, nRoomID);
                }
            }

            if (tResult.eResult == STARTGAME_RESULT.STARTGAME_SUCCESS)
            {
                if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_WAVE)
                {
                    if (cRoomInfo.bWaveBalance)
                    {
                        //ProcessWaveTeamChange(nChannelID, nRoomID, false);
                    }
                }

                g_pChannelMgmt.SetRoomCSModeFlag(nChannelID, nRoomID, false);
                if (CServerConfig.GetGameMgmtCount() <= 0)
                {
                    //ElectNewHost(nChannelID, nRoomID, -1);
                    var nElectRet = -1;
                    if (nElectRet >= 0)
                    {
                        SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
                        CServerLog.GetLogger().info(
                            "[PROTOCOL_START_GAME] CHANNEL ID : {0}, ROOM ID : {1} / First Host Selecting Success!!",
                            nChannelID,
                            nRoomID);
                        SendStartHost(nElectRet, nChannelID, nRoomID);
                    }
                    else
                    {
                        SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
                        tResult.eResult = STARTGAME_RESULT.STARTGAME_HOST_START_FAIL;
                        CMainServer.GetNetworkManager().BCastRoomLobbySend(-1, nChannelID, nRoomID, 
                            PROTOCOL_MATCHMAKING, PROTOCOL_STARTGAME_RESULT, 0, 
                            tResult);
                        CServerLog.GetLogger().info(
                            "[PROTOCOL_START_GAME] CHANNEL ID : {0}, ROOM ID : {1} / Nobody Host available in This Room!!",
                            nChannelID,
                            nRoomID);
                    }
                }
                else if (CGMSConnHandlerList.GetInstance().IsConnected(-1))
                {
                    g_pChannelMgmt.SetRoomCSModeFlag(nChannelID, nRoomID, true);
                    SendStartHost(-1, nChannelID, nRoomID);
                }
                else
                {
                    cRoomInfo.eRoomStatus = ROOMSTATUS.ROOMSTATUS_WAITING;
                    tResult.eResult = STARTGAME_RESULT.STARTGAME_HOST_START_FAIL;
                    CServerLog.PrintGameRoomLog(
                        "[[ERROR]]GMS_DISCONNECTED!,USN:{0},CHANNEL_INDEX:{1},ROOM_INDEX:{2},CLAN_HALF:{3}",
                        cContext.tStatInfo.nUserID, nChannelID, nRoomID, 0);
                }
            }
            
            if (tResult.eResult == STARTGAME_RESULT.STARTGAME_SUCCESS)
            { 
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
                g_pChannelMgmt.SetRealMapType(nChannelID, nRoomID,
                    bHasStartGamePayload ? tStartGame.nMapType : cRoomInfo.nMapType);
                g_pChannelMgmt.ResetQulifyHostInfo(nChannelID, nRoomID);
                tResult.eResult = STARTGAME_RESULT.STARTGAME_SUCCESS;
            }

            if (tResult.eResult != STARTGAME_RESULT.STARTGAME_SUCCESS)
            {
                cPacket.CopyToUserDataArea(tResult);
                CServer.SendMessage(cContext, cPacket);
            }

            if (tResult.eResult != STARTGAME_RESULT.STARTGAME_SUCCESS)
            {
                if (tResult.eResult == STARTGAME_RESULT.STARTGAME_NOTREADY)
                {
                    if (cRoomInfo.bLeagueGameRoom && 
                        cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_WAITING)
                    {
                        //OnProcessNotPlayedGameResult
                    }
                }
            }
            else
            {
                if (cRoomInfo.bLeagueGameRoom)
                {
                    
                }
            }
        }
    }
}