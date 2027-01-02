using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.Sack;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.MgmtNetworkHandler;
using cf_gamesrv.Packet.Logic.ServerCommons;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.System.Gacha;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using static Network.Protocol.P_SZ;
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

using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler
    {
        protected static bool CheckAIModeHostMove(short nChannelID, short nRoomID, out int nClientKey)
        {
            nClientKey = -1;
            
            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD) return false;
            if (cRoomInfo.nMapType < 0 || cRoomInfo.nMapType >= 1018) return false;
            if (cRoomInfo.eRoomStatus != ROOMSTATUS.ROOMSTATUS_WAITING) return false;
            if (cRoomInfo.m_aGlobalRiskPlayers[4].nClientKey == -1) return false;
            
            var nIndex = -1;
            for (var i = 0; i < 5; i++)
            {
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == -1)
                {
                    nIndex = i;
                    break;
                }
            }

            if (nIndex == -1 || nIndex >= 4) return false;
            g_pChannelMgmt.MoveUserInfoToNewSlot(nChannelID, nRoomID, 1, 1, 4, nIndex);
            nClientKey = cRoomInfo.m_aGlobalRiskPlayers[nIndex].nClientKey;

            return true;
        }
        
        protected static bool LeaveRoomNSend(CMMUserContext cContext, bool bSendForceLeaveRoomResult)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            var nClientKey = cContext.nClientKey;
            
            if (nChannelID == -1 || nRoomID == -1 || cContext.tStatInfo.iUserInChannelLobby != 3)
                return false;

            var bLeagueGameRoom = false;
            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo.bLeagueGameRoom)
            {
                bLeagueGameRoom = true;
            }

            var nLeaveRoomRet = g_pChannelMgmt.LeaveRoom(nChannelID, nRoomID, nClientKey, out _, out _);
            if (nLeaveRoomRet == -2)
                return false;
            if (nLeaveRoomRet == -1 || nLeaveRoomRet == -3)
            {
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_REMOVE, nClientKey, -1, -1, -1);
                if (bLeagueGameRoom)
                {
                    
                }
            }

            if (bSendForceLeaveRoomResult)
            {
                var tForceRoomLeaveRet = new PROTO_FORCE_ROOMLEAVE_RESULT();
                tForceRoomLeaveRet.eResult = FORCE_ROOMLEAVE_RESULT.FROOMLEAVE_TIMEOUT;
                
                var cPacket = new CPacket();
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_FORCE_ROOMLEAVE_RESULT);
                cPacket.CopyToUserDataArea(tForceRoomLeaveRet);
                CServer.SendMessage(cContext, cPacket);
            }

            SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_REMOVE, nClientKey);
            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
            
            if (CheckAIModeHostMove(nChannelID, nRoomID, out var nMoveClientKey))
                SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_MOVE, nMoveClientKey);
            SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_ADD, cContext);
            SendRoomBossChange(nChannelID, nRoomID);

            cContext.tStatInfo.iUserInChannelLobby = 2;
            cContext.tStatInfo.nRoomID = -1;
            CBuddyUtil.OnLocalUserLocationChanged(cContext);

            return true;
        }

        public static void ProcessHostUserStat(
            short nChannelNumber, short nRoomNumber,
            ref PROTO_USER_STAT tUserStat,
            int iHostClientKey)
        {
            CMMUserContext cHostContext = null;

            if (iHostClientKey >= 0)
            {
                cHostContext = CMainServer.GetNetworkManager().GetSocketContext(iHostClientKey);
                if (cHostContext == null)
                    return;
            }

            var cRoom = g_pChannelMgmt.GetRoomInfo(nChannelNumber, nRoomNumber);
            if (cRoom == null) return;

            string szGameLogSerial;
            if (cHostContext != null)
                szGameLogSerial = cHostContext.tStatInfo.szGameLogSerial;
            else
                szGameLogSerial = cRoom.szGameLogSerial;

            if (string.IsNullOrEmpty(szGameLogSerial) || nChannelNumber == -1 || nRoomNumber == -1)
            {
                if (cHostContext != null)
                    CServerLog.LogHackInfo(
                        cHostContext.tStatInfo.nUserID,
                        cHostContext.tStatInfo.szCallName,
                        cHostContext.IPAddress.ToString(),
                        cHostContext.tStatInfo.szPCBID,
                        nChannelNumber,
                        nRoomNumber,
                        10002,
                        164);
                return;
            }

            if (!cRoom.m_bCSModeFlag) // if cRoom.bIsPublicHost
            {
                if (cHostContext != null)
                    CServerLog.LogHackInfo(
                        cHostContext.tStatInfo.nUserID,
                        cHostContext.tStatInfo.szCallName,
                        cHostContext.IPAddress.ToString(),
                        cHostContext.tStatInfo.szPCBID,
                        nChannelNumber,
                        nRoomNumber,
                        10000,
                        164);
                return;
            }

            /*if (!IsValidHostUserStat())
            {
                if (cHostContext != null)
                    CServerLog.LogHackInfo(
                        cHostContext.tStatInfo.lUSN,
                        cHostContext.tStatInfo.szCallName,
                        cHostContext.IPAddress.ToString(),
                        cHostContext.tStatInfo.szPCBID,
                        nChannelNumber,
                        nRoomNumber,
                        10001,
                        164);
                return;
            }*/

            //var bBanned = cRoom.AmIBanned(tUserStat.iUserID);

            if (tUserStat.bGracefulDisconnect == 0)
            {
                tUserStat.iAcquiredEP = 0;
                tUserStat.iAcquiredGP = 0;
            }

            var tHostUserStatResult = new PROTO_HOST_USER_STAT_RESULT();
            if (tUserStat.iUserID == -1)
            {
                tHostUserStatResult.eResult = HOST_USER_STAT_RESULT.HOST_USER_STAT_UNKNOWN_ERROR;
            }
            else
            {
                tHostUserStatResult.eResult = HOST_USER_STAT_RESULT.HOST_USER_STAT_SUCCESS;
            }

            if (iHostClientKey >= 0)
            {
                var cPacket = new CPacket();
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_HOST_USER_STAT_RESULT);
                cPacket.CopyToUserDataArea(tHostUserStatResult);
                CServer.SendMessage(cHostContext, cPacket);
            }

            if (tHostUserStatResult.eResult == HOST_USER_STAT_RESULT.HOST_USER_STAT_SUCCESS)
            {
                ref var ptSlotInfo = ref g_pChannelMgmt.GetUserInfoInRoomByUserID(nChannelNumber, nRoomNumber, 
                    tUserStat.iUserID);
                ptSlotInfo.bStartMember = false;
                ptSlotInfo.bReady = false;
                ptSlotInfo.bPlay = false;
                //var cContext = CMainServer.GetNetworkManager().GetSocketContextByUSN(tUserStat.iUserID);
                //if (cContext == null) return;

                //cContext.tStatInfo.bJoined = false;
            }
        }
        
        protected static void SendRoomBossChange(short nChannelID, short nRoomID)
        {
            var tProtoRoomBossChange = new PROTO_ROOM_BOSSCHANGE();
            g_pChannelMgmt.GetBossIndex(nChannelID, nRoomID, ref tProtoRoomBossChange.iTeamIndex, ref tProtoRoomBossChange.iBossIndex);
            
            CMainServer.GetNetworkManager().BCastRoomLobbySend(-1, nChannelID, nRoomID,
                PROTOCOL_MATCHMAKING, PROTOCOL_ROOM_BOSSCHANGE, 0,
                tProtoRoomBossChange);
        }

        protected static void SendChangePlay(int nClientKey, bool bPlay)
        {
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
            
            var tChangePlay = new PROTO_CHANGE_PLAY();
            NativeUtil.strncpy(ref tChangePlay.aszCharacterName, cContext.tStatInfo.szCallName, P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
            tChangePlay.bPlay = bPlay;

            CMainServer.GetNetworkManager().BCastRoomLobbySend(nClientKey,
                cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_PLAY, 0,
                tChangePlay);
        }

        // 1.0 2/11 ROUND_CHANGE_NTY: the fields arrive at the 1.0 offsets (ch, room, round).
        protected static void ProcessEscapeRoundChange(short nChannelID, short nRoomID, byte cRound)
        {
            if (nChannelID == -1 || nRoomID == -1)
            {
                CServerLog.GetLogger().info(
                    "[CBaseGameNetworkHandler::ProcessEscapeRoundChange] Room is invalid, CHANNEL({0}), ROOM({1})",
                    nChannelID, nRoomID);
                return;
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo.eRoomStatus != ROOMSTATUS.ROOMSTATUS_PLAYING)
            {
                CServerLog.GetLogger().info(
                    "[CBaseGameNetworkHandler::ProcessEscapeRoundChange] Room is not playing, CHANNEL({0}), ROOM({1})",
                    nChannelID, nRoomID);
                return;
            }
            
            var tProtoRoomSettingChange = new PROTO_MM_ROOMSETTING_CHANGE();
            tProtoRoomSettingChange.eChangeFlag |= ROOMSETTINGCHANGEFLAG.ROOMSETTINGCHANGEFLAG_ROUND;
            tProtoRoomSettingChange.cRound = cRound;

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2 ||
                cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD3)
            {
                if (tProtoRoomSettingChange.cRound != cRoomInfo.cRound + 1)
                {
                    CServerLog.PrintGameRoomLog(
                        "[ProcessRoundChange] tChangeNty.cRound is Strange! Channel : {0}, Room : {1}, RoomRound : {2}, NtyRound : {3}",
                        nChannelID, nRoomID, cRoomInfo.cRound, cRound);
                }
            }

            var nChangeSetting = g_pChannelMgmt.ChangeSetting(nChannelID, nRoomID, ref tProtoRoomSettingChange);
            if (nChangeSetting < 0)
            {
                CServerLog.PrintGameRoomLog(
                    "[ProcessRoundChange] ChangeSetting is Fail ! Channel : {0}, Room : {1}, nChangeSetting : {2}",
                    nChannelID, nRoomID, nChangeSetting);   
                return;
            }

            CMainServer.GetNetworkManager().BCastRoomLobbySend(-1, nChannelID, nRoomID,
                PROTOCOL_MATCHMAKING, PROTOCOL_MM_ROOMSETTING_CHANGE, 0,
                tProtoRoomSettingChange);
            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
        }

        protected static void ProcessJoinHostResult(short nChannelID, short nRoomID,
            ref PROTO_JOIN_HOST_RESULT tJoinHostResult)
        {
            CRoomInfo cRoomInfo;
            if (nChannelID != -1 && nRoomID != -1)
            {
                cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            }
            else
            {
                if (tJoinHostResult.eResult == JOIN_HOST_RESULT.JOINHOST_SUCCESS)
                    tJoinHostResult.eResult = JOIN_HOST_RESULT.JOINHOST_FAILED;

                cRoomInfo = new CRoomInfo();
                
                CServerLog.GetLogger().error(
                    "[OnGMgmtInsertCharacterResult] no such room ({2},{3})",
                    nChannelID,
                    nRoomID);
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_JOINHOST_INFO);
            
            var tJoinHost = new PROTO_JOINHOST_INFO();
            tJoinHost.byDummy = 1;
            tJoinHost.eResult = tJoinHostResult.eResult;
            tJoinHost.nMapType = cRoomInfo.nRealMapType;
            tJoinHost.gameAddr = tJoinHostResult.gameAddr;
            tJoinHost.gamePort = tJoinHostResult.gamePort;
            tJoinHost.szGameLogSerial = cRoomInfo.szGameLogSerial;
            tJoinHost.byRankMatchMode = 0;

            for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
            {
                var nClientKeyInRoom = g_pChannelMgmt.GetClientKeyInRoom(nChannelID, nRoomID, i);

                if (nClientKeyInRoom >= 0 && nClientKeyInRoom != 10000)
                {
                    var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                    if (cContext != null)
                    {
                        if (cContext.tStatInfo.nUserID == tJoinHostResult.iUserID)
                        {
                            tJoinHost.nGhostPlayCnt = cContext.tStatInfo.nGhostPlayCount;
                            tJoinHost.stMainBadgeInfo = cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo;

                            cPacket.CopyToUserDataArea(tJoinHost);
                            CServer.SendMessage(cContext, cPacket);
                            if (tJoinHost.eResult == JOIN_HOST_RESULT.JOINHOST_SUCCESS)
                            {
                                g_pChannelMgmt.SetLocked(nChannelID, nRoomID, i, false);
                                if (i >= P_SZ.MM_ROOM_TEAM_MAX_USER)
                                {
                                    g_pChannelMgmt.CopyUserStatInfo(nChannelID, nRoomID,
                                        cRoomInfo.m_aGlobalRiskPlayers[i - P_SZ.MM_ROOM_TEAM_MAX_USER].nStartTime,
                                        cRoomInfo.m_aGlobalRiskPlayers[i - P_SZ.MM_ROOM_TEAM_MAX_USER].szStartDate,
                                        true,
                                        "G",
                                        nClientKeyInRoom);
                                }
                                else
                                {
                                    g_pChannelMgmt.CopyUserStatInfo(nChannelID, nRoomID,
                                        cRoomInfo.m_aBlackListPlayers[i].nStartTime,
                                        cRoomInfo.m_aBlackListPlayers[i].szStartDate,
                                        true,
                                        "B",
                                        nClientKeyInRoom);
                                }

                                SendChangePlay(nClientKeyInRoom, true);
                                CServerLog.GetLogger().info(
                                    "[PROTOCOL_JOIN_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} is JoinGame GOGOGO!!!!",
                                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                            }
                            else
                            {
                                g_pChannelMgmt.SetLocked(nChannelID, nRoomID, i, false);
                                g_pChannelMgmt.SetPlay(nChannelID, nRoomID, nClientKeyInRoom, false, false, out _,
                                    out _);
                                SendChangePlay(nClientKeyInRoom, false);
                                CServerLog.GetLogger().info(
                                    "[PROTOCOL_JOIN_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} is JoinGame NONONO!!!!",
                                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                            }

                        }
                    }
                }
            }
        }
        
        // 1.0 2/10 BAN_USER: { ch, room, usn }; the reply packet object is reused as the
        // carrier of PROTOCOL_GAME_YOUBANNED for the banned player.
        protected static void ProcessBanUser(short nChannelID, short nRoomID, long iBannedUserUSN, CPacket cPacket)
        {
            if (nChannelID == -1 || nRoomID == -1)
            {
                CServerLog.GetLogger().info(
                    "[CBaseGameNetworkHandler::ProcessBanUser] Room is invalid, CHANNEL({0}), ROOM({1}) BannedUser({2})",
                    nChannelID, nRoomID, iBannedUserUSN);
                return;
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);

            if (cRoomInfo.eRoomStatus != ROOMSTATUS.ROOMSTATUS_PLAYING && 
                cRoomInfo.eRoomStatus != ROOMSTATUS.ROOMSTATUS_PLAYING_P_ENTER)
            {
                CServerLog.GetLogger().info(
                    "[CBaseGameNetworkHandler::ProcessBanUser] Room is not playing, CHANNEL({0}), ROOM({1}) BannedUser({2})",
                    nChannelID, nRoomID, iBannedUserUSN);
                return;
            }

            if (g_pChannelMgmt.AddBanUser(nChannelID, nRoomID, iBannedUserUSN) != 0)
            {
                CServerLog.GetLogger().info(
                    "[CBaseGameNetworkHandler::ProcessBanUser] Fail to AddBanUser(), CHANNEL({0}), ROOM({1}) BannedUser({2})",
                    nChannelID, nRoomID, iBannedUserUSN);
                return;
            }

            var cContext = CMainServer.GetNetworkManager().GetSocketContextByUSN(iBannedUserUSN);
            if (cContext == null)
            {
                CServerLog.GetLogger().info(
                    "[CBaseGameNetworkHandler::ProcessBanUser] Not found user, CHANNEL({0}), ROOM({1}) BannedUser({2})",
                    nChannelID, nRoomID, iBannedUserUSN);
                return;
            }

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GAME_YOUBANNED);
            CServer.SendMessage(cContext, cPacket);
        }

        public static void ProcessStartHostResult(short nChannelID, short nRoomID, 
            ref PROTO_START_HOST_RESULT tStartHostResult, int nHostClientKey)
        {
            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo == null)
            {
                CServerLog.GetLogger().info("[MGMT_STARTING_GAME_RESULT] room is not exist!!! {0},{1}",
                    nChannelID, nRoomID);
                return;
            }

            if (cRoomInfo.bStarted)
            {
                return;
            }

            CMMUserContext cHostContext = null;
            if (nHostClientKey < 0)
            {
                // 1.0 GSM chain: the 3/05 STARTING_GAME_RESULT carries no host client
                // key, so recover it from the room slots (sHostTeam/sHostIndex, with a
                // bHosted scan as fallback). Without it the host's JOIN_HOST record and
                // the personal packets below are never sent and the client times out
                // with "connection to host delayed" after loading.
                // sHostTeam/sHostIndex/bHosted are kept in lockstep with the boss slot
                // by CRoomMgmt.SyncHostInfo; refresh once more here so the recovery never
                // reads stale identity fields.
                g_pChannelMgmt.SyncHostInfo(nChannelID, nRoomID);
                if (cRoomInfo.sHostIndex >= 0)
                {
                    nHostClientKey = cRoomInfo.sHostTeam == TEAM_INDEX_GLOBAL_RISK
                        ? cRoomInfo.m_aGlobalRiskPlayers[cRoomInfo.sHostIndex].nClientKey
                        : cRoomInfo.m_aBlackListPlayers[cRoomInfo.sHostIndex].nClientKey;
                }
                else
                {
                    for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER && nHostClientKey < 0; i++)
                    {
                        if (cRoomInfo.m_aBlackListPlayers[i].bHosted && cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0)
                            nHostClientKey = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                        else if (cRoomInfo.m_aGlobalRiskPlayers[i].bHosted && cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0)
                            nHostClientKey = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                    }
                }
                CServerLog.GetLogger().info(
                    "[MGMT_STARTING_GAME_RESULT] recovered host clientKey={0} (team={1}, slot={2})",
                    nHostClientKey, cRoomInfo.sHostTeam, cRoomInfo.sHostIndex);
            }
            if (nHostClientKey >= 0)
            {
                cHostContext = CMainServer.GetNetworkManager().GetSocketContext(nHostClientKey);
                if (cHostContext == null) return;
            }

            if (tStartHostResult.eResult != START_HOST_RESULT.STARTHOST_SUCCESS)
            {
                if (cHostContext != null)
                {
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_START_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} and Elect New Host!!",
                        nChannelID, nRoomID, cHostContext.tStatInfo.szCallName);
                }
                else
                {
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_START_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1} / {2} and Elect New Host!!",
                        nChannelID, nRoomID, "null");
                }
                
                if (cRoomInfo.m_bCSModeFlag)
                {
                    var tResult = new PROTO_STARTGAME_RESULT();
                    var cStartGameResultPacket = new CPacket();
                    cStartGameResultPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                    cStartGameResultPacket.SetSecondClass(PROTOCOL_STARTGAME_RESULT);

                    if (cRoomInfo.bLeagueGameRoom)
                    {
                        tResult.eResult = STARTGAME_RESULT.STARTGAME_UNKNOWNERROR;
                    }
                    else
                    {
                        tResult.eResult = STARTGAME_RESULT.STARTGAME_HOST_START_FAIL;
                    }

                    cStartGameResultPacket.CopyToUserDataArea(tResult);
                    
                    for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        var nClientKeyInRoom = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                        if (nClientKeyInRoom >= 0 && nClientKeyInRoom != 10000)
                            CMainServer.GetNetworkManager().SendPacket(nClientKeyInRoom, cStartGameResultPacket);
                        nClientKeyInRoom = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                        if (nClientKeyInRoom >= 0 && nClientKeyInRoom != 10000)
                            CMainServer.GetNetworkManager().SendPacket(nClientKeyInRoom, cStartGameResultPacket);
                    }
                    
                    g_pChannelMgmt.SetRoomNoEnter(nChannelID, nRoomID, true);
                    CServerLog.PrintGameRoomLog(
                        "[[ERROR]]START_HOST_FAIL,RESULT:{0},CHANNEL_INDEX:{1},ROOM_INDEX:{2},CLAN_HALF:{3}",
                        (int)tResult.eResult, nChannelID, nRoomID, 0);
                }
                else
                {
                    // elect new host
                }
                
                return;
            }

            var tGameServerInfo = new PROTO_GAMESERVER_INFO();
            
            cRoomInfo.bStarted = true;
            SendRoomBossChange(nChannelID, nRoomID);

            tGameServerInfo.byResult = 1;
            tGameServerInfo.gameAddr = tStartHostResult.gameAddr;
            tGameServerInfo.gamePort = tStartHostResult.gamePort;
            tGameServerInfo.nMapType = g_pChannelMgmt.GetMapType(nChannelID, nRoomID);
            tGameServerInfo.sHostTeam = g_pChannelMgmt.GetHostTeam(nChannelID, nRoomID);
            tGameServerInfo.sHostIndex = g_pChannelMgmt.GetHostIndex(nChannelID, nRoomID);
            if (cHostContext != null) tGameServerInfo.nGhostPlayCnt = cHostContext.tStatInfo.nGhostPlayCount;
            tGameServerInfo.szGameLogSerial = cRoomInfo.szGameLogSerial;

            // 1.0 client endpoint layout selection (see PROTO_GAMESERVER_INFO_10 above).
            //   bin     - 3.0 binary struct
            //   str     - plain ASCII "IP:PORT"
            //   res+str - result byte followed by ASCII "IP:PORT"
            //   bin10   - original 1.0 cf_cgamesrv.exe 20-byte body (addr first):
            //             { u32 gameAddr; u32 gamePort; u16 mapType; u16 hostTeam;
            //               u16 hostIndex; 6 x zero }
            //   bin10r  - bin10 with first two u32 swapped: { u32 gamePort; u32 gameAddr; ... }
            //             VERIFIED 2027-01-01 on the 1.0 crossfire.exe: it reads port=u16@0
            //             (network byte order) and addr=u32@4. Default now.
            var nGsInfoSize = (ushort) Marshal.SizeOf(tGameServerInfo);
            object gsInfoBody = tGameServerInfo;
            var szGsInfoLayout = (Environment.GetEnvironmentVariable("GSINFO_LAYOUT") ?? "bin10r").Trim().ToLowerInvariant();
            if (szGsInfoLayout == "str" || szGsInfoLayout == "res+str")
            {
                var szEndpoint = new global::System.Net.IPAddress(tStartHostResult.gameAddr).ToString()
                    + ":" + tStartHostResult.gamePort;
                var aBody = new List<byte>();
                if (szGsInfoLayout == "res+str") aBody.Add(0x01);
                aBody.AddRange(global::System.Text.Encoding.ASCII.GetBytes(szEndpoint));
                aBody.Add(0x00);
                while (aBody.Count < 132) aBody.Add(0x00);
                gsInfoBody = new MM_PK.PROTO_GAMESERVER_INFO_10 { aBody = aBody.ToArray() };
                nGsInfoSize = 132;
                CServerLog.GetLogger().info(
                    "[GAMESERVER_INFO] 1.0 layout '{0}' endpoint='{1}' (addr=0x{2:X8} port={3})",
                    szGsInfoLayout, szEndpoint, tStartHostResult.gameAddr, tStartHostResult.gamePort);
            }
            else if (szGsInfoLayout == "bin10" || szGsInfoLayout == "bin10r")
            {
                var bSwap = szGsInfoLayout == "bin10r";
                var tGsInfo10 = new MM_PK.PROTO_GAMESERVER_INFO_10BIN
                {
                    nAddr0 = bSwap ? tStartHostResult.gamePort : tStartHostResult.gameAddr,
                    nAddr1 = bSwap ? tStartHostResult.gameAddr : tStartHostResult.gamePort,
                    sMapType = unchecked((ushort) tGameServerInfo.nMapType),
                    sHostTeam = unchecked((ushort) tGameServerInfo.sHostTeam),
                    sHostIndex = unchecked((ushort) tGameServerInfo.sHostIndex),
                    aTail = new byte[6],
                };
                gsInfoBody = tGsInfo10;
                nGsInfoSize = (ushort) Marshal.SizeOf(tGsInfo10);
                CServerLog.GetLogger().info(
                    "[GAMESERVER_INFO] 1.0 layout '{0}' nAddr0=0x{1:X8} nAddr1=0x{2:X8} (addr=0x{3:X8} port={4})",
                    szGsInfoLayout, tGsInfo10.nAddr0, tGsInfo10.nAddr1,
                    tStartHostResult.gameAddr, tStartHostResult.gamePort);
            }

#if DEBUG
            var nDbgStartMembers = 0;
            for (var dbgI = 0; dbgI < P_SZ.MM_ROOM_TEAM_MAX_USER; dbgI++)
            {
                if (cRoomInfo.m_aBlackListPlayers[dbgI].bStartMember &&
                    cRoomInfo.m_aBlackListPlayers[dbgI].nClientKey >= 0 &&
                    cRoomInfo.m_aBlackListPlayers[dbgI].nClientKey != 10000)
                    nDbgStartMembers++;
                if (cRoomInfo.m_aGlobalRiskPlayers[dbgI].bStartMember &&
                    cRoomInfo.m_aGlobalRiskPlayers[dbgI].nClientKey >= 0 &&
                    cRoomInfo.m_aGlobalRiskPlayers[dbgI].nClientKey != 10000)
                    nDbgStartMembers++;
            }
            CServerLog.GetLogger().info(
                "[GAMESERVER_INFO] hostKey={0} ctxNull={1} csMode={2} result={3} addr={4} port={5} map={6} hostTeam={7} hostIdx={8} ghost={9} serial='{10}' startMembers={11}",
                nHostClientKey, cHostContext == null, cRoomInfo.m_bCSModeFlag, tGameServerInfo.byResult,
                tGameServerInfo.gameAddr, tGameServerInfo.gamePort, tGameServerInfo.nMapType,
                tGameServerInfo.sHostTeam, tGameServerInfo.sHostIndex, tGameServerInfo.nGhostPlayCnt,
                tGameServerInfo.szGameLogSerial ?? "<null>", nDbgStartMembers);
#endif

            g_pChannelMgmt.SetRoomGameServerInfo(nChannelID, nRoomID,
                tGameServerInfo.gameAddr, tGameServerInfo.gamePort);
            g_pChannelMgmt.SetIsLoading(nChannelID, nRoomID, false);
            g_pChannelMgmt.SetRecvedHostResult(nChannelID, nRoomID, true);

            // 1.0: the host is flagged bStartMember=true by IsAllReady (a boss counts as
            // ready), so the "ready but not yet a start member" loop further down never
            // emits the host's 2/09 GAMEJOIN. Without that 2/09 the engine never receives
            // the host's 0x35C user record (hostsrv WM_COPYDATA dwData=12) and the client
            // UDP join finds no such player -> "connection to host delayed". Send the host
            // record explicitly, before GAMESERVER_INFO reaches the client, so the engine
            // has time to register it while the client processes the endpoint/loads.
            if (cRoomInfo.m_bCSModeFlag && nHostClientKey >= 0)
            {
                var tHostJoin = new PROTO_GMGMT_GAMEJOIN();
                var bHostSlotFound = false;
                for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER; i++)
                {
                    if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == nHostClientKey)
                    {
                        CopyUserInfo(ref tHostJoin.tProtoJoinHost.sUserInfo,
                            ref cRoomInfo.m_aBlackListPlayers[i], i, cRoomInfo.bEliteMode,
                            cRoomInfo.eGameRule, cRoomInfo.nRealMapType);
                        bHostSlotFound = true;
                        break;
                    }

                    if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == nHostClientKey)
                    {
                        CopyUserInfo(ref tHostJoin.tProtoJoinHost.sUserInfo,
                            ref cRoomInfo.m_aGlobalRiskPlayers[i], i, cRoomInfo.bEliteMode,
                            cRoomInfo.eGameRule, cRoomInfo.nRealMapType);
                        bHostSlotFound = true;
                        break;
                    }
                }

                if (bHostSlotFound)
                {
                    tHostJoin.dwGameServerManagerKeyIP = cRoomInfo.dwGameServerManagerKeyIP;
                    tHostJoin.nGameServerManagerKey = cRoomInfo.nGameServerManagerKey;
                    tHostJoin.nChannelNumber = nChannelID;
                    tHostJoin.nRoomNumber = nRoomID;
                    tHostJoin.tRound = cRoomInfo.cRound;

                    if (tHostJoin.dwGameServerManagerKeyIP == 0 ||
                        tHostJoin.nGameServerManagerKey < 0)
                    {
                        CServerLog.GetLogger().error(
                            "[MGMT_STARTING_GAME_RESULT] host 2/09 has bad GSM key: gsmIP=0x{0:X8} gsmKey={1} (ch={2}, room={3}); 2/03 did not set the room key",
                            tHostJoin.dwGameServerManagerKeyIP, tHostJoin.nGameServerManagerKey,
                            nChannelID, nRoomID);
                    }

                    var bHostSent = CGmsLink10.SendGameJoin10(ref tHostJoin);
                    CServerLog.GetLogger().info(
                        "[MGMT_STARTING_GAME_RESULT] host 2/09 sent={0} key={1} team={2} slot={3} gsmIP=0x{4:X8} gsmKey={5} ch={6} room={7} usn={8} name='{9}'",
                        bHostSent, nHostClientKey, cRoomInfo.sHostTeam, cRoomInfo.sHostIndex,
                        tHostJoin.dwGameServerManagerKeyIP, tHostJoin.nGameServerManagerKey,
                        nChannelID, nRoomID, cHostContext.tStatInfo.nUserID,
                        cHostContext.tStatInfo.szCallName);
                }
                else
                {
                    CServerLog.GetLogger().error(
                        "[MGMT_STARTING_GAME_RESULT] host 2/09 NOT sent: no slot holds hostKey={0} (team={1}, slot={2})",
                        nHostClientKey, cRoomInfo.sHostTeam, cRoomInfo.sHostIndex);
                }
            }

            // 1.0 CS-mode (GMS-managed ServerAppHost) room: the lobby host is just a
            // regular player on the game port, so it must receive GAMESERVER_INFO too.
            // In direct host mode the host gets its endpoint through PROTOCOL_START_HOST
            // and is excluded here.
            CMainServer.GetNetworkManager().BCastRoomLobbySend2StartMemberOrNot(
                cRoomInfo.m_bCSModeFlag ? -1 : nHostClientKey,
                nChannelID, nRoomID, true,
                PROTOCOL_MATCHMAKING, PROTOCOL_GAMESERVER_INFO, 0,
                gsInfoBody, nGsInfoSize);
            
            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);

            //pRoomInfo.m_nGameServerManagerKey = tStartingGameResult.m_nGameServerManagerKey;
            
            // check if player is ready but did not send.... <- left out players

            for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER; i++)
            {
                var tResult = new PROTO_GMGMT_GAMEJOIN();
                
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aBlackListPlayers[i].nClientKey != 10000 &&
                    !cRoomInfo.m_aBlackListPlayers[i].bStartMember &&
                    cRoomInfo.m_aBlackListPlayers[i].bReady &&
                    !(cRoomInfo.m_bCSModeFlag &&
                      cRoomInfo.m_aBlackListPlayers[i].nClientKey == nHostClientKey))
                {
                    g_pChannelMgmt.SetPlay(nChannelID, nRoomID, 
                        cRoomInfo.m_aBlackListPlayers[i].nClientKey, true, true, out _, out _);
                    CopyUserInfo(ref tResult.tProtoJoinHost.sUserInfo,
                        ref cRoomInfo.m_aBlackListPlayers[i], i, cRoomInfo.bEliteMode, cRoomInfo.eGameRule,
                        cRoomInfo.nRealMapType);
                    
                    if (cRoomInfo.m_bCSModeFlag)
                    {
                        tResult.dwGameServerManagerKeyIP = cRoomInfo.dwGameServerManagerKeyIP;
                        tResult.nGameServerManagerKey = cRoomInfo.nGameServerManagerKey;
                        tResult.nChannelNumber = nChannelID;
                        tResult.nRoomNumber = nRoomID;
                        tResult.tRound = cRoomInfo.cRound;
                
                        // 1.0 2/09 (0x368): gsmIP, gsmKey, ch, room + the 0x35C user record.
                        CGmsLink10.SendGameJoin10(ref tResult);
                    }
                    else if (nHostClientKey >= 0)
                    {
                        var cPacket = new CPacket();
                        cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                        cPacket.SetSecondClass(PROTOCOL_JOIN_HOST);
                        cPacket.CopyToUserDataArea(tResult.tProtoJoinHost);
                        CMainServer.GetNetworkManager().SendPacket(nHostClientKey, cPacket);
                    }
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    !cRoomInfo.m_aGlobalRiskPlayers[i].bStartMember &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].bReady &&
                    !(cRoomInfo.m_bCSModeFlag &&
                      cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == nHostClientKey))
                {
                    g_pChannelMgmt.SetPlay(nChannelID, nRoomID, 
                        cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey, true, true, out _, out _);
                    CopyUserInfo(ref tResult.tProtoJoinHost.sUserInfo,
                        ref cRoomInfo.m_aGlobalRiskPlayers[i], i, cRoomInfo.bEliteMode, cRoomInfo.eGameRule,
                        cRoomInfo.nRealMapType);
                    
                    if (cRoomInfo.m_bCSModeFlag)
                    {
                        tResult.dwGameServerManagerKeyIP = cRoomInfo.dwGameServerManagerKeyIP;
                        tResult.nGameServerManagerKey = cRoomInfo.nGameServerManagerKey;
                        tResult.nChannelNumber = nChannelID;
                        tResult.nRoomNumber = nRoomID;
                        tResult.tRound = cRoomInfo.cRound;
                
                        // 1.0 2/09 (0x368): gsmIP, gsmKey, ch, room + the 0x35C user record.
                        CGmsLink10.SendGameJoin10(ref tResult);
                    }
                    else if (nHostClientKey >= 0)
                    {
                        var cPacket = new CPacket();
                        cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                        cPacket.SetSecondClass(PROTOCOL_JOIN_HOST);
                        cPacket.CopyToUserDataArea(tResult.tProtoJoinHost);
                        CMainServer.GetNetworkManager().SendPacket(nHostClientKey, cPacket);
                    }
                }
            }

            if (cHostContext != null)
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_START_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1}, eGameRule: {2}, nMapType: {3} / " + 
                    "StartHost Success. Host CallName is {4}!!",
                    nChannelID, nRoomID, cRoomInfo.eGameRule, cRoomInfo.nRealMapType,
                    cHostContext.tStatInfo.szCallName);
            }
            else
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_START_HOST_RESULT] CHANNEL ID : {0}, ROOM ID : {1}, eGameRule: {2}, nMapType: {3} / " + 
                    "StartHost Success. Host CallName is {4}!!",
                    nChannelID, nRoomID, cRoomInfo.eGameRule, cRoomInfo.nRealMapType,
                    "null");
            }
        }

        public static void SendStartHost(int nHostClientKey, short nChannelID, short nRoomID)
        {
            CMMUserContext cHostContext = null;
            var tStartHost = new PROTO_START_HOST();

            var nStartLogKey = CTimeMaker.GetInstance().MakeTime(out var szStartDate);
            
            if (nHostClientKey >= 0)
            {
                cHostContext = CMainServer.GetNetworkManager().GetSocketContext(nHostClientKey);
                if (cHostContext == null)
                {
                    CServerLog.GetLogger().info(
                        "[CBaseGameNetworkHandler::SendStartHost] CHANNEL ID : {0}, ROOM ID : {1} / Host is already disconnected!!",
                        nChannelID, nRoomID);
                    return;
                }

                if (cHostContext.tStatInfo.nUserID == -1)
                {
                    CServerLog.GetLogger().info(
                        "[CBaseGameNetworkHandler::SendStartHost] CHANNEL ID : {0}, ROOM ID : {1} / Host({2}) is already exited!!",
                        nChannelID, nRoomID, cHostContext.tStatInfo.szCallName);
                    return;
                }
                
                CServerLog.GetLogger().info(
                    "[CBaseGameNetworkHandler::SendStartHost] CHANNEL ID : {0}, ROOM ID : {1} / {2} is Host!!",
                    nChannelID, nRoomID, cHostContext.tStatInfo.szCallName);
            }

            g_pChannelMgmt.SetIsLoading(nChannelID, nRoomID, true);
            if (g_pChannelMgmt.SetStartGame(nChannelID, nRoomID, szStartDate, nStartLogKey) >= 0)
            {
                CMainServer.GetNetworkManager().BCastRoomLobbySend2StartMemberOrNot(
                    -1, nChannelID, nRoomID, true,
                    PROTOCOL_MATCHMAKING, PROTOCOL_STARTED_HOST, 0);
                g_pChannelMgmt.SetRecvedHostResult(nChannelID, nRoomID, false);
                InsertGamePlayLog(nChannelID, nRoomID);
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cHostContext != null)
                tStartHost.tStartHeader.nHostGhostPlayCnt = cHostContext.tStatInfo.nGhostPlayCount;
            else
                tStartHost.tStartHeader.nHostGhostPlayCnt = 0;

            if (cHostContext != null)
            {
                cHostContext.tStatInfo.szHostingGameLogSerial = cRoomInfo.szGameLogSerial;
                cHostContext.tStatInfo.nHostingChannelID = nChannelID;
                cHostContext.tStatInfo.nHostingRoomID = nRoomID;
            }

            tStartHost.tStartHeader.nFirstRound = new int[2];
            tStartHost.tStartHeader.nTeamClanIndex = new int[2];
            
            tStartHost.tStartHeader.szGameLogSerial = cRoomInfo.szGameLogSerial;
            tStartHost.tStartHeader.nChannelNumber = nChannelID;
            tStartHost.tStartHeader.nRoomNumber = nRoomID;
            tStartHost.tStartHeader.nMapIndex = cRoomInfo.nMapType;
            tStartHost.tStartHeader.nRoomMaxUser = cRoomInfo.nRoomMaxUser;
            tStartHost.tStartHeader.nRoomObserverMaxUser = cRoomInfo.nRoomObserverMaxUser;
            
            tStartHost.tStartHeader.eRoundType = cRoomInfo.eGameRule;
            if (cRoomInfo.nRealMapType < 1000 ||
                CMapManager.GetMapWeaponInfo(cRoomInfo.nMapType, cRoomInfo.eWeaponType))
                tStartHost.tStartHeader.eWeaponType = cRoomInfo.eWeaponType;
            else
                tStartHost.tStartHeader.eWeaponType = CMapManager.GetMapWeaponType(cRoomInfo.nMapType);
            
            tStartHost.tStartHeader.eItemDropType = cRoomInfo.eItemDropType;
            tStartHost.tStartHeader.bEliteMode = cRoomInfo.bEliteMode;
            if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                if (cRoomInfo.bClanMain)
                    tStartHost.tStartHeader.eClanGameType = CLANGAMETYPE.CLANGAME_MAIN;
                else
                    tStartHost.tStartHeader.eClanGameType = CLANGAMETYPE.CLANGAME_NORMAL;

                tStartHost.tStartHeader.nTeamClanIndex[0] = cRoomInfo.nStartTeamClanIndex[0];
                tStartHost.tStartHeader.nTeamClanIndex[1] = cRoomInfo.nStartTeamClanIndex[1];
                tStartHost.tStartHeader.szTeamClanID1 = cRoomInfo.szStartTeamClanID[0];
                tStartHost.tStartHeader.szTeamClanID2 = cRoomInfo.szStartTeamClanID[1];
            }
            else
            {
                if (cRoomInfo.bLeagueGameRoom)
                    tStartHost.tStartHeader.eClanGameType = CLANGAMETYPE.CLANGAME_NORMAL;
                else
                    tStartHost.tStartHeader.eClanGameType = CLANGAMETYPE.CLANGAME_NONE;

                tStartHost.tStartHeader.nTeamClanIndex[0] = -1;
                tStartHost.tStartHeader.nTeamClanIndex[1] = -1;
                tStartHost.tStartHeader.szTeamClanID1 = "";
                tStartHost.tStartHeader.szTeamClanID2 = "";
            }
            
            if (cRoomInfo.bEliteMode ||
                cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMDEATHMATCH ||
                cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_DEATHMATCH ||
                //cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH_DEATH ||
                cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_WAVE ||
                cRoomInfo.eGameRule == ROUNDTYPE.ROUND_TYPE_ESCAPE)
            {
                tStartHost.tStartHeader.nRoundsPerLevel = 1;
            }
            else if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2)
            {
                //tStartHost.tStartHeader.byAIDifficulty = (byte) (cRoomInfo.eWinCondition - 4);
                tStartHost.tStartHeader.nRoundsPerLevel = 1;
                //tStartHost.tStartHeader.nDeathMatchGoal = 100;
            }
            else
            {
                tStartHost.tStartHeader.nRoundsPerLevel = (short) cRoomInfo.nWinGoal;
            }

            tStartHost.tStartHeader.eDeathMatchType = cRoomInfo.eWinCondition;
            tStartHost.tStartHeader.nDeathMatchGoal = cRoomInfo.nWinGoal;

            tStartHost.pProtoMgmtGameStartUserInfo = new PROTO_GAME_USER_INFO[P_SZ.SF_MAX_USER_IN_ROOM];
            short nStartPlayerCount = 0;
            for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
            {
                tStartHost.pProtoMgmtGameStartUserInfo[i].iSlotIndex = -1;
                
                int nSlotIndex;
                if (i < P_SZ.MM_ROOM_TEAM_MAX_USER)
                    nSlotIndex = i;
                else
                    nSlotIndex = i - P_SZ.MM_ROOM_TEAM_MAX_USER;

                if (nSlotIndex >= 0)
                {
                    ref var ptSlotInfo = ref cRoomInfo.m_aGlobalRiskPlayers[nSlotIndex];
                    if (i < P_SZ.MM_ROOM_TEAM_MAX_USER)
                        ptSlotInfo = ref cRoomInfo.m_aBlackListPlayers[nSlotIndex];

                    if (ptSlotInfo.nClientKey == 10000)
                    {
                        CopyBotUserInfo(
                            ref tStartHost.pProtoMgmtGameStartUserInfo[nStartPlayerCount],
                            (byte) ptSlotInfo.nTeamIndex, 
                            nSlotIndex);
                        nStartPlayerCount++;
                    }
                    else if (ptSlotInfo.bReady || ptSlotInfo.bIsBoss)
                    {
                        CopyUserInfo(
                            ref tStartHost.pProtoMgmtGameStartUserInfo[nStartPlayerCount],
                            ref ptSlotInfo,
                            nSlotIndex,
                            cRoomInfo.bEliteMode,
                            cRoomInfo.eGameRule,
                            cRoomInfo.nMapType);
                        nStartPlayerCount++;
                    }
                }
            }
            tStartHost.tStartHeader.nUserCount = nStartPlayerCount;

            if (cHostContext != null)
                tStartHost.tStartHeader.nHostIP = cHostContext.nClientAddr;
            else
                tStartHost.tStartHeader.nHostIP = 0;

            if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                tStartHost.tStartHeader.bIsClanGame = true;
                tStartHost.tStartHeader.bClanHalfTime = false;
                
                if (tStartHost.tStartHeader.bClanHalfTime)
                {
                    tStartHost.tStartHeader.nFirstRound[0] = 0;
                    tStartHost.tStartHeader.nFirstRound[1] = 0;
                }
                else
                {
                    tStartHost.tStartHeader.nFirstRound[0] = 0;
                    tStartHost.tStartHeader.nFirstRound[1] = 0;
                }
            }
            else
            {
                if (cRoomInfo.bLeagueGameRoom)
                {
                    tStartHost.tStartHeader.bClanHalfTime = false;
                    tStartHost.tStartHeader.bIsClanGame = true;
                }
                else
                {
                    tStartHost.tStartHeader.bIsClanGame = false;
                    tStartHost.tStartHeader.bClanHalfTime = false;
                }

                if (tStartHost.tStartHeader.bClanHalfTime)
                {
                    tStartHost.tStartHeader.nFirstRound[0] = 0;
                    tStartHost.tStartHeader.nFirstRound[1] = 0;
                }
                else
                {
                    tStartHost.tStartHeader.nFirstRound[0] = 0;
                    tStartHost.tStartHeader.nFirstRound[1] = 0;
                }
            }
            tStartHost.tStartHeader.bIsTournament =
                CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.TOURNAMENT_SERVER;
            tStartHost.tStartHeader.fTimeToRespawn = cRoomInfo.fTimeToRespawn;
            tStartHost.tStartHeader.wInitialTP = cRoomInfo.wInitialTP;
            tStartHost.tStartHeader.bFriendlyFire = cRoomInfo.bFriendlyFire;
            tStartHost.tStartHeader.bExtensionPack = cRoomInfo.bExtensionPack;
            tStartHost.tStartHeader.nBotDifficulty = cRoomInfo.sBotDifficulty;
            tStartHost.tStartHeader.nBotWeapon = cRoomInfo.sBotWeapon;

            var structSize = Marshal.SizeOf(typeof(PROTO_START_HOST));
            var buffer = new byte[structSize];
            var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            Marshal.StructureToPtr(tStartHost, handle.AddrOfPinnedObject(), false);
            handle.Free();
            
            tStartHost.tStartHeader.sProtoHashData.Calculate(buffer, cRoomInfo.szGameLogSerial);

            tStartHost.tStartHeader.m_stAIGachaGroupRateList = CGachaSystem.GetInstance().m_stAIGachaGroupRateList;

            if (cRoomInfo.m_bCSModeFlag)
            {
                OnCSModeStartGame(ref tStartHost, cRoomInfo);
                return;
            }

            if (nHostClientKey >= 0)
            {
                var cStartHostPacket = new CPacket();
                cStartHostPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cStartHostPacket.SetSecondClass(PROTOCOL_START_HOST);
                cStartHostPacket.CopyToUserDataArea(tStartHost);
                CServer.SendMessage(cHostContext, cStartHostPacket);
            }
        }

        private static void ProcessStartHostFailInCSMode(short nChannelID, short nRoomID, CRoomInfo cRoomInfo)
        {
            var tResult = new PROTO_STARTGAME_RESULT();
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_STARTGAME_RESULT);
            
            tResult.eResult = STARTGAME_RESULT.STARTGAME_HOST_START_FAIL;
            cPacket.CopyToUserDataArea(tResult);

            for (var i = 0; i < P_SZ.MM_ROOM_TEAM_MAX_USER; i++)
            {
                var nClientKeyInRoom = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                if (nClientKeyInRoom >= 0 && nClientKeyInRoom != 10000)
                    CMainServer.GetNetworkManager().SendPacket(nClientKeyInRoom, cPacket);
                
                nClientKeyInRoom = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                if (nClientKeyInRoom >= 0 && nClientKeyInRoom != 10000)
                    CMainServer.GetNetworkManager().SendPacket(nClientKeyInRoom, cPacket);
            }
            
            g_pChannelMgmt.SetRoomNoEnter(nChannelID, nRoomID, true);
        }

        // 1.0 CS-mode start: a single 2/02 frame carrying the whole 0x3AFC start block
        // (header 0x3E + 16 user records 0x35C + clan tail).  The 3.0 head/body pair does
        // not exist on the 1.0 link.
        private static bool OnCSModeStartGame(ref PROTO_START_HOST tStartHost, CRoomInfo cRoomInfo)
        {
            if (tStartHost.tStartHeader.nUserCount <= 0)
            {
                CServerLog.GetLogger().error("GameStart Not Add !!!");
                ProcessStartHostFailInCSMode(
                    tStartHost.tStartHeader.nChannelNumber, tStartHost.tStartHeader.nRoomNumber, cRoomInfo);
                return false;
            }

            if (!CGmsLink10.SendStartHost10(ref tStartHost))
            {
                CServerLog.GetLogger().error(
                    "GMGMT_GAMESTART send failed( CHANNEL ID : {0}, ROOM ID : {1} )",
                    tStartHost.tStartHeader.nChannelNumber, tStartHost.tStartHeader.nRoomNumber);
                ProcessStartHostFailInCSMode(
                    tStartHost.tStartHeader.nChannelNumber, tStartHost.tStartHeader.nRoomNumber, cRoomInfo);
                return false;
            }

            return true;
        }

        private static bool CheckItemModeType(ROUNDTYPE eRoundType, int nModeFlag)
        {
            if (nModeFlag == 2)
            {
                return eRoundType >= ROUNDTYPE.ROUNDTYPE_TEAMMATCH && 
                       eRoundType < ROUNDTYPE.ROUNDTYPE_MAX;
            }

            switch ( eRoundType )
            {
                case ROUNDTYPE.ROUNDTYPE_TEAMMATCH:
                    return (nModeFlag & 8) != 0;
                case ROUNDTYPE.ROUNDTYPE_TEAMDEATHMATCH:
                    return (nModeFlag & 0x10) != 0;
                case ROUNDTYPE.ROUNDTYPE_HIDDEN:
                    return (nModeFlag & 0x40) != 0;
                case ROUNDTYPE.ROUNDTYPE_DEATHMATCH:
                    return (nModeFlag & 0x20) != 0;
                case ROUNDTYPE.ROUNDTYPE_AIMOD:
                case ROUNDTYPE.ROUNDTYPE_AIMOD2:
                case ROUNDTYPE.ROUNDTYPE_AIMOD3:
                    return (nModeFlag & 0x100) != 0;
                case ROUNDTYPE.ROUNDTYPE_NANO3:
                case ROUNDTYPE.ROUNDTYPE_NANO4:
                    return (nModeFlag & 0x2000) != 0;
                case ROUNDTYPE.ROUNDTYPE_WAVE:
                    return (nModeFlag & 0x1000) != 0;
                case ROUNDTYPE.ROUNDTYPE_HIDDEN2_ELIMINATION:
                case ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION:
                    return (nModeFlag & 0x200) != 0;
            }
            
            return false;
        }

        public static void CopyUserInfo(
            ref PROTO_GAME_USER_INFO tGameUserInfo,
            ref SLOTINFO tSlotInfo,
            int nSlotIndex,
            bool bEliteMode,
            ROUNDTYPE eRoundType,
            short nMapType)
        {
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(tSlotInfo.nClientKey);
            
            CFeverSystem.GetInstance().Fever_Ping(cContext, CFeverSystem.GetInstance().CheckFeverTime(cContext));
            
            if (cContext.tStatInfo.nFeverLuckyGauge != 0 || cContext.tStatInfo.nFeverGameGauge != 0)
            {
                CServerLog.PrintFeverSystemLog(
                    " CopyUserInfo() : usn : {0} , feverlevel: {1} fevertime: {2} endfevertime : {3} " +
                    ",bonusgp : {4} , bonusep: {5} , nfeverluckygauge: {6}, nFeverGameGauge : {7}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.byFeverLevel,
                    cContext.tStatInfo.iFeverTime, cContext.tStatInfo.iEndFeverTime,
                    cContext.tStatInfo.nFerverBonusGPPercent, cContext.tStatInfo.nFerverBonusEPPercent,
                    cContext.tStatInfo.nFeverLuckyGauge, cContext.tStatInfo.nFeverGameGauge);
                cContext.tStatInfo.nFeverLuckyGauge = 0;
                cContext.tStatInfo.nFeverGameGauge = 0;
            }
            
            tGameUserInfo.tVVIPAttachmentDoll = new PROTO_USER_ATTACH_INFO[P_SZ.MAX_SACK_PER_USER];
            for (var i = 0; i < P_SZ.MAX_SACK_PER_USER; i++)
            {
                tGameUserInfo.tVVIPAttachmentDoll[i].nItemIndex = new int[P_SZ.MAX_VVIP_ATTACHMENT_WEAPON_TYPE];
            }
            tGameUserInfo.tVVIPAttachmentVFX = new PROTO_USER_ATTACH_INFO[P_SZ.MAX_SACK_PER_USER];
            for (var i = 0; i < P_SZ.MAX_SACK_PER_USER; i++)
            {
                tGameUserInfo.tVVIPAttachmentVFX[i].nItemIndex = new int[P_SZ.MAX_VVIP_ATTACHMENT_WEAPON_TYPE];
            }
            tGameUserInfo.tVVIPAttachmentSkin = new PROTO_USER_ATTACH_INFO[P_SZ.MAX_SACK_PER_USER];
            for (var i = 0; i < P_SZ.MAX_SACK_PER_USER; i++)
            {
                tGameUserInfo.tVVIPAttachmentSkin[i].nItemIndex = new int[P_SZ.MAX_VVIP_ATTACHMENT_WEAPON_TYPE];
            }
            tGameUserInfo.tVVIPAttachmentSound = new PROTO_USER_ATTACH_INFO[P_SZ.MAX_SACK_PER_USER];
            for (var i = 0; i < P_SZ.MAX_SACK_PER_USER; i++)
            {
                tGameUserInfo.tVVIPAttachmentSound[i].nItemIndex = new int[P_SZ.MAX_VVIP_ATTACHMENT_WEAPON_TYPE];
            }

            tGameUserInfo.nNameCardIndex1 = cContext.tStatInfo.m_nNameCardIndex1;
            tGameUserInfo.nNameCardIndex2 = cContext.tStatInfo.m_nNameCardIndex2;
            tGameUserInfo.nColorCallNameIndex = tSlotInfo.nColorCallNameIndex;
            tGameUserInfo.nColorChattingIndex = tSlotInfo.nColorChattingIndex;
            tGameUserInfo.stMainBadgeInfo = cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo;
            tGameUserInfo.bIsObserver = tSlotInfo.bIsObserver;
            tGameUserInfo.iUserID = cContext.tStatInfo.nUserID;
            tGameUserInfo.bIsBoss = tSlotInfo.bIsBoss;
            tGameUserInfo.bIsBots = false;
            tGameUserInfo.bIsSupervisor = cContext.tStatInfo.bSupervisor;
            tGameUserInfo.tTeamIndex = (byte) tSlotInfo.nTeamIndex;
            tGameUserInfo.iSlotIndex = nSlotIndex;
            tGameUserInfo.nClientKey = tSlotInfo.nClientKey;
            tGameUserInfo.szUserID = cContext.tStatInfo.nUserID.ToString();
            NativeUtil.strncpy(ref tGameUserInfo.aszUserCharname,
                cContext.tStatInfo.szCallName, P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
            tGameUserInfo.tCurRankType = (byte) cContext.tStatInfo.nLevel;
            tGameUserInfo.wFameGrade = FameSystem.GetInstance()
                .GetFameGrade(cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel);
            tGameUserInfo.iEP = cContext.tStatInfo.nExp;
            tGameUserInfo.szStartDate = tSlotInfo.szStartDate;
            tGameUserInfo.nStartTime = tSlotInfo.nStartTime;

            var cMainCharacter = cContext.cInven.GetMainCharacter();
            if (cMainCharacter != null)
            {
                tGameUserInfo.tCharItemInfoIndex = cMainCharacter.GetIndex();
                tGameUserInfo.aDressItemInfoIndex = new int[P_SZ.MAX_DRESS_PART * P_SZ.MAX_DRESS_LAYER];

                for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
                for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j++)
                {
                    var cDressItem = cContext.cInven.GetMainCharacter().GetDressItem(i, j);
                    if (cDressItem != null)
                        tGameUserInfo.aDressItemInfoIndex[i * P_SZ.MAX_DRESS_LAYER + j] = cDressItem.GetIndex();
                    else
                        tGameUserInfo.aDressItemInfoIndex[i * P_SZ.MAX_DRESS_LAYER + j] = -1;
                }
            }

            tGameUserInfo.aItemInfo = new PROTO_GAME_USER_ITEM_INFO[P_SZ.MAX_FUNC_ITEM];
            for (var i = 0; i < P_SZ.MAX_FUNC_ITEM; i++)
            {
                tGameUserInfo.aItemInfo[i].nItemIndex = -1;
                tGameUserInfo.aItemInfo[i].nCount = 0;
                tGameUserInfo.aItemInfo[i].lInvenSRL = -1;
            }
            
            tGameUserInfo.aFuncItemInfoIndex = new int[P_SZ.MAX_FUNC_ITEM];
            for (var i = 0; i < P_SZ.MAX_FUNC_ITEM; i++)
            {
                tGameUserInfo.aFuncItemInfoIndex[i] = -1;
            }

            tGameUserInfo.nSprayItemIndex = new short[P_SZ.MAX_SEND_SPRAYINFO_TO_HOST];
            for (var i = 0; i < P_SZ.MAX_SEND_SPRAYINFO_TO_HOST; i++)
            {
                tGameUserInfo.nSprayItemIndex[i] = -1;
            }

            var nItemCnt = 0;
            var nSprayItemCnt = 0;
            var nFuncItemInfoIndexCnt = 0;
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                if (cFuncItem == null || !cFuncItem.GetUseOn()) continue;

                if (cFuncItem.GetPropertyVal() == IP_SPRAY)
                {
                    if (nSprayItemCnt < P_SZ.MAX_SEND_SPRAYINFO_TO_HOST)
                    {
                        tGameUserInfo.nSprayItemIndex[nSprayItemCnt] = (short) cFuncItem.GetIndex();
                        nSprayItemCnt++;
                    }
                    
                    continue;
                }
                
                if (!CheckItemModeType(eRoundType, cFuncItem.GetModeFlag())) continue;

                //if (cFuncItem.GetPropertyVal() == P_SZ.ITEM_PROPERTY_WAVE_CARD || cFuncItem.GetGauge() != 99999)
                {
                    tGameUserInfo.aItemInfo[nItemCnt].nItemIndex = cFuncItem.GetIndex();
                    tGameUserInfo.aItemInfo[nItemCnt].nCount = cFuncItem.GetGauge();
                    tGameUserInfo.aItemInfo[nItemCnt].lInvenSRL = cFuncItem.GetInvenSRL();
                    
                    

                    if (cFuncItem.GetSpecialData().IsWaveCard())
                    {
                        tGameUserInfo.tWaveCardInfo = cFuncItem.GetSpecialData().GetWaveCardData();
                    }

                    nItemCnt++;
                    if (nItemCnt == P_SZ.MAX_FUNC_ITEM)
                    {
                        CServerLog.PrintPrimaryError(
                            "host_start add item exceeds! usn {0}", cContext.tStatInfo);
                        break;
                    }
                }
                /*else if (nFuncItemInfoIndexCnt < P_SZ.MAX_FUNC_ITEM)
                {
                    CServerLog.GetLogger().error("host_start add func item index {0}", cFuncItem.GetInfo().szName);
                    
                    tGameUserInfo.aFuncItemInfoIndex[nFuncItemInfoIndexCnt] = cFuncItem.GetItemIndex();
                    nFuncItemInfoIndexCnt++;
                }*/
            }

            tGameUserInfo.aSackInfo = new PROTO_SACKINFO[P_SZ.MAX_SACK_PER_USER];
            for (var i = 0; i < P_SZ.MAX_SACK_PER_USER; i++)
            {
                //tGameUserInfo.aSackInfo[i].iNumber = i;

                tGameUserInfo.aSackInfo[i].aWeaponItemInfoIndex = new int[P_SZ.ITEM_PER_SACK];
                tGameUserInfo.aSackInfo[i].bIsWeaponZeroState = new byte[P_SZ.ITEM_PER_SACK];

                for (var j = 0; j < P_SZ.ITEM_PER_SACK; j++)
                {
                    tGameUserInfo.aSackInfo[i].aWeaponItemInfoIndex[j] = -1;
                    tGameUserInfo.aSackInfo[i].bIsWeaponZeroState[j] = 1;
                }

                CSack cSack = null;
                if (i < cContext.cInven.GetSackCount())
                    cSack = cContext.cInven.GetSack(i);
                if (cSack == null || !cSack.IsEnabled()) continue;
                
                //var nWeaponIndex = 0;
                tGameUserInfo.aSackInfo[i].iNumber = 0;
                
                for (var iwt = 0; iwt < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; iwt++)
                for (var iwi = 0; iwi < P_SZ.g_aWeaponSlotCount[iwt]; iwi++)
                {
                    var cWeaponItem = cContext.cInven.GetSack(i).GetWeaponItem((WEAPON_CATEGORY) iwt, iwi);
                    if (cWeaponItem != null)
                    {
                        tGameUserInfo.aSackInfo[i].aWeaponItemInfoIndex[tGameUserInfo.aSackInfo[i].iNumber] = cWeaponItem.GetIndex();

                        if (cWeaponItem.GetGauge() > 0)
                        {
                            tGameUserInfo.aSackInfo[i].bIsWeaponZeroState[tGameUserInfo.aSackInfo[i].iNumber] = 0;
                        }
                        else
                        {
                            tGameUserInfo.aSackInfo[i].bIsWeaponZeroState[tGameUserInfo.aSackInfo[i].iNumber] = 1;
                        }
                    }
                    
                    tGameUserInfo.aSackInfo[i].iNumber++;
                }
            }

            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                if (cFuncItem == null) continue;
                if (cFuncItem.GetSpecialData().GetTargetInvenSRL() == -1) continue;

                var cTargetWeapon = (CWeaponItem)
                    cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, cFuncItem.GetSpecialData().GetTargetInvenSRL());
                if (cTargetWeapon == null) continue;
                if (cTargetWeapon.GetSack() == null) continue;

                var nSackNum = cTargetWeapon.GetSack().GetSrl();
                var nCategory = cTargetWeapon.GetInfo().nItemCategory1;
                
                if (nCategory < 0 || nCategory >= P_SZ.MAX_VVIP_ATTACHMENT_WEAPON_TYPE) continue;

                if (cFuncItem.GetPropertyVal() == IP_DOLL)
                {
                    tGameUserInfo.tVVIPAttachmentDoll[nSackNum].nItemIndex[nCategory] = cFuncItem.GetIndex();
                }
                else if (cFuncItem.GetPropertyVal() == IP_VFX)
                {
                    tGameUserInfo.tVVIPAttachmentVFX[nSackNum].nItemIndex[nCategory] = cFuncItem.GetIndex();
                }
                else if (cFuncItem.GetPropertyVal() != IP_VVIP_SKIN)
                {
                    tGameUserInfo.tVVIPAttachmentSkin[nSackNum].nItemIndex[nCategory] = cFuncItem.GetIndex();
                }
                else if (cFuncItem.GetPropertyVal() == IP_REALITY_SOUND)
                {
                    tGameUserInfo.tVVIPAttachmentSound[nSackNum].nItemIndex[nCategory] = cFuncItem.GetIndex();
                }
                
            }
            
        }
        
        private static void CopyBotUserInfo(
            ref PROTO_GAME_USER_INFO tGameUserInfo,
            byte tTeamIndex,
            int nSlotIndex)
        {
            tGameUserInfo.iUserID = -1;
            tGameUserInfo.szUserID = $"__BOTS{nSlotIndex:00}";
            NativeUtil.strncpy(ref tGameUserInfo.aszUserCharname, "BOTS", P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
            tGameUserInfo.bIsBoss = false;
            tGameUserInfo.bIsBots = true;
            tGameUserInfo.bIsSupervisor = false;
            tGameUserInfo.tTeamIndex = tTeamIndex;
            tGameUserInfo.iSlotIndex = nSlotIndex;
            //tGameUserInfo.nClientKey = 0;
            //tGameUserInfo.tCurRankType = 0;
            tGameUserInfo.tCharItemInfoIndex = 0;
            tGameUserInfo.aDressItemInfoIndex = new int[P_SZ.MAX_DRESS_PART * P_SZ.MAX_DRESS_LAYER];
            tGameUserInfo.aDressItemInfoIndex[0] = 16;
            tGameUserInfo.aDressItemInfoIndex[2] = 17;
            tGameUserInfo.aDressItemInfoIndex[4] = -1;
            tGameUserInfo.aDressItemInfoIndex[6] = -1;
            tGameUserInfo.aDressItemInfoIndex[8] = -1;
            tGameUserInfo.aDressItemInfoIndex[10] = -1;
            tGameUserInfo.aDressItemInfoIndex[12] = -1;
            
            tGameUserInfo.aSackInfo = new PROTO_SACKINFO[P_SZ.MAX_SACK_PER_USER];
            //tGameUserInfo.aSackInfo[0].iNumber = 0;
            //tGameUserInfo.aSackInfo[0].aWeaponItemInfoIndex[0] = 21;
            
            tGameUserInfo.aItemInfo = new PROTO_GAME_USER_ITEM_INFO[P_SZ.MAX_FUNC_ITEM];
            for (var i = 0; i < P_SZ.MAX_FUNC_ITEM; i++)
            {
                tGameUserInfo.aItemInfo[i].nItemIndex = -1;
                tGameUserInfo.aItemInfo[i].nCount = 0;
                tGameUserInfo.aItemInfo[i].lInvenSRL = -1;
            }
            
            tGameUserInfo.aFuncItemInfoIndex = new int[P_SZ.MAX_FUNC_ITEM];
            for (var i = 0; i < P_SZ.MAX_FUNC_ITEM; i++)
            {
                tGameUserInfo.aFuncItemInfoIndex[i] = -1;
            }
            
            tGameUserInfo.nSprayItemIndex = new short[P_SZ.MAX_SEND_SPRAYINFO_TO_HOST];
            for (var i = 0; i < P_SZ.MAX_SEND_SPRAYINFO_TO_HOST; i++)
            {
                tGameUserInfo.nSprayItemIndex[i] = -1;
            }
            
            for (var i = 0; i < P_SZ.MAX_SACK_PER_USER; i++)
            {
                tGameUserInfo.aSackInfo[i].iNumber = 0;
                
                tGameUserInfo.aSackInfo[i].aWeaponItemInfoIndex = new int[P_SZ.ITEM_PER_SACK];
                tGameUserInfo.aSackInfo[i].bIsWeaponZeroState = new byte[P_SZ.ITEM_PER_SACK];
                
                for (var j = 0; j < P_SZ.ITEM_PER_SACK; j++)
                {
                    tGameUserInfo.aSackInfo[i].aWeaponItemInfoIndex[j] = -1;
                    tGameUserInfo.aSackInfo[i].bIsWeaponZeroState[j] = 1;
                }
            }
        }
    }
}