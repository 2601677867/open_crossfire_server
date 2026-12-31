using System;
using System.Runtime.InteropServices;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.P_SZ;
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
        private static readonly int[] m_aMMCreateRoomErrorCounter = new int[3];

        private static void OnRoomBotsAdd(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_ROOMBOTS_ADD tProtoRoomBotsAdd = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoRoomBotsAdd) );
            
            var tResult = new PROTO_ROOMBOTS_ADD_RESULT();
            tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_SUCCESS;
            
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            if (nChannelID == -1 || nRoomID == -1)
            {
                tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (cContext.tStatInfo.iUserInChannelLobby < 3)
            {
                tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (g_pChannelMgmt.GetBossClientKey(nChannelID, nRoomID) != cContext.nClientKey)
            {
                tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_UNKNOWNERROR;
                goto SEND_RESULT;
            }
            
            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            var tUserInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, cContext.nClientKey);

            // cannot add to the same team if it is not mixed ai mode
            if (cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX &&
                tProtoRoomBotsAdd.nTeamIndex == tUserInfo.nTeamIndex)
            {
                tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_WRONGSLOT;
                goto SEND_RESULT;
            }
            
            var nSlotIndex = g_pChannelMgmt.AddAIBot(
                nChannelID, nRoomID,
                tProtoRoomBotsAdd.nTeamIndex,
                tProtoRoomBotsAdd.nSlotIndex);

            if (nSlotIndex < 0)
            {
                tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_FULL;
                goto SEND_RESULT;
            }
            
            if (nSlotIndex != tProtoRoomBotsAdd.nSlotIndex)
            {
                tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_WRONGSLOT;
                goto SEND_RESULT;
            }

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
            {
                // add bot to another team as well
                if (tProtoRoomBotsAdd.nTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    nSlotIndex = g_pChannelMgmt.AddAIBot(
                        nChannelID, nRoomID,
                        TEAM_INDEX_GLOBAL_RISK,
                        tProtoRoomBotsAdd.nSlotIndex);
                }
                else if (tProtoRoomBotsAdd.nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    nSlotIndex = g_pChannelMgmt.AddAIBot(
                        nChannelID, nRoomID,
                        TEAM_INDEX_BLACK_LIST,
                        tProtoRoomBotsAdd.nSlotIndex);
                }

                if (nSlotIndex < 0)
                {
                    tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_FULL;
                    goto SEND_RESULT;
                }

                if (nSlotIndex != tProtoRoomBotsAdd.nSlotIndex)
                {
                    tResult.eResult = ROOMBOTSADD.ROOMBOTSADD_WRONGSLOT;
                    goto SEND_RESULT;
                }
            }

            SEND_RESULT:
            if (tResult.eResult == ROOMBOTSADD.ROOMBOTSADD_SUCCESS)
            {
                tResult.nTeamIndex = tProtoRoomBotsAdd.nTeamIndex;
                tResult.nSlotIndex = tProtoRoomBotsAdd.nSlotIndex;
            }

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_ROOMBOTS_ADD_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
            
            if (tResult.eResult == ROOMBOTSADD.ROOMBOTSADD_SUCCESS)
            {
                CMainServer.GetNetworkManager().BCastRoomLobbySend(
                    cContext.nClientKey, nChannelID, nRoomID,
                    PROTOCOL_MATCHMAKING, PROTOCOL_ROOMBOTS_ADD_RESULT, 0,
                    tResult);
                
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE,
                    -1, nChannelID, nRoomID, -1);
            }
        }
        
        private static void OnRoomBotsRemove(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_ROOMBOTS_ADD tProtoRoomBotsRemove = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoRoomBotsRemove) );
            
            var tResult = new PROTO_ROOMBOTS_REMOVE_RESULT();
            tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_SUCCESS;
            
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            if (nChannelID == -1 || nRoomID == -1)
            {
                tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (cContext.tStatInfo.iUserInChannelLobby < 3)
            {
                tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (g_pChannelMgmt.GetBossClientKey(nChannelID, nRoomID) != cContext.nClientKey)
            {
                tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_UNKNOWNERROR;
                goto SEND_RESULT;
            }
            
            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            
            var nRemoveBotResult = g_pChannelMgmt.RemoveBot(
                nChannelID, nRoomID,
                tProtoRoomBotsRemove.nTeamIndex,
                tProtoRoomBotsRemove.nSlotIndex);

            if (nRemoveBotResult < 0)
            {
                if (nRemoveBotResult == -3)
                    tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_NOBOTS;
                else
                    tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
            {
                // add bot to another team as well
                if (tProtoRoomBotsRemove.nTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    nRemoveBotResult = g_pChannelMgmt.RemoveBot(
                        nChannelID, nRoomID,
                        TEAM_INDEX_GLOBAL_RISK,
                        tProtoRoomBotsRemove.nSlotIndex);
                }
                else if (tProtoRoomBotsRemove.nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    nRemoveBotResult = g_pChannelMgmt.RemoveBot(
                        nChannelID, nRoomID,
                        TEAM_INDEX_BLACK_LIST,
                        tProtoRoomBotsRemove.nSlotIndex);
                }

                if (nRemoveBotResult < 0)
                {
                    if (nRemoveBotResult == -3)
                        tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_NOBOTS;
                    else
                        tResult.eResult = ROOMBOTSREMOVE.ROOMBOTSREMOVE_UNKNOWNERROR;
                    goto SEND_RESULT;
                }
            }
            
            SEND_RESULT:
            if (tResult.eResult == ROOMBOTSREMOVE.ROOMBOTSREMOVE_SUCCESS)
            {
                tResult.nTeamIndex = tProtoRoomBotsRemove.nTeamIndex;
                tResult.nSlotIndex = tProtoRoomBotsRemove.nSlotIndex;
            }
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_ROOMBOTS_REMOVE_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
            
            if (tResult.eResult == ROOMBOTSREMOVE.ROOMBOTSREMOVE_SUCCESS)
            {
                CMainServer.GetNetworkManager().BCastRoomLobbySend(
                    cContext.nClientKey, nChannelID, nRoomID,
                    PROTOCOL_MATCHMAKING, PROTOCOL_ROOMBOTS_REMOVE_RESULT, 0,
                    tResult);
                
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE,
                    -1, nChannelID, nRoomID, -1);
            }
        }
        
        // 1.0 INVITEE_LIST is answered with a fixed 0x3F0-byte frame (handler 0x4c9862):
        // an int result, an int count and 50 0x14-byte entries of {int gender,
        // char name[0x10]}. The 3.0 INVITEE array is never allocated and its entries are
        // only 0x12 bytes, so the frame is packed by hand. A caller that is not in a room
        // lobby gets the failure result, an empty channel lobby the unknown error.
        private const int MM_INVITEE_LIST_RESULT_SIZE_10 = 0x3F0;
        private const int MM_INVITEE_LIST_ENTRY_10 = 0x08;
        private const int MM_INVITEE_ENTRY_10_SIZE = 0x14;
        private const int MM_INVITEE_NAME_10_LENGTH = 0x10;

        private static void OnInviteeList(CMMUserContext cContext, CPacket cPacket)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            if (nChannelID == -1 || nRoomID == -1)
            {
                return;
            }

            var tData = new byte[MM_INVITEE_LIST_RESULT_SIZE_10];
            var nInvitees = 0;

            if (cContext.tStatInfo.iUserInChannelLobby < 3)
            {
                WriteRoom10Int32(tData, 0x00, (int) INVITEE_LIST_RESULT.INVITEE_LIST_NOT_ALLOWED);
            }
            else if (g_pChannelMgmt.GetChannelLobbyUserCount(nChannelID) == 0)
            {
                WriteRoom10Int32(tData, 0x00, (int) INVITEE_LIST_RESULT.INVITEE_LIST_UNKNOWNERROR);
            }
            else
            {
                for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
                {
                    var nClientKeyInChannel = g_pChannelMgmt.GetClientKey(nChannelID, i);
                    if (nClientKeyInChannel == -1) continue;

                    var cContextInChannel = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInChannel);
                    if (cContextInChannel != null &&
                        cContextInChannel.tStatInfo.iUserInChannelLobby == 2 &&
                        !cContextInChannel.tStatInfo.tUserSetting.bRejectInvitation)
                    {
                        var nEntry = MM_INVITEE_LIST_ENTRY_10 + nInvitees * MM_INVITEE_ENTRY_10_SIZE;
                        // No gender is modelled in this port, so the entry int stays zero.
                        WriteRoom10String(tData, nEntry + 0x04, MM_INVITEE_NAME_10_LENGTH,
                            cContextInChannel.tStatInfo.szCallName);
                        nInvitees++;
                        if (nInvitees == MM_PROTO_INVITEE_LIST)
                            break;
                    }
                }

                WriteRoom10Int32(tData, 0x00, (int) INVITEE_LIST_RESULT.INVITEE_LIST_SUCCESS);
                WriteRoom10Int32(tData, 0x04, nInvitees);
            }

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_INVITEE_LIST_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        // 1.0 INVITE takes an 8-byte request, {int client key, int user id} (handler
        // 0x4525ae). On success only the invitee is sent the 0x3E INVITE notify and the
        // invitor gets nothing back; every rejection sends the invitor the 0x2C result
        // frame {0x1A clan name, char name[0x0E], int result}. A malformed request or a
        // caller that is not in a room lobby gets no answer at all.
        private const int MM_INVITE_REQUEST_SIZE_10 = 0x08;
        private const int MM_INVITE_RESULT_SIZE_10 = 0x2C;
        private const int MM_INVITE_NOTI_SIZE_10 = 0x3E;
        private const int MM_INVITE_CLAN_10 = 0x00;
        private const int MM_INVITE_NAME_10 = 0x1A;
        private const int MM_INVITE_ROOM_10 = 0x28;
        private const int MM_INVITE_ROOM_PW_10 = 0x2A;
        private const int MM_INVITE_RESULT_10 = 0x28;

        private static void OnInvite(CMMUserContext cContext, CPacket cPacket)
        {
            var wSize = cPacket.GetReceivedSize();
            if (wSize != MM_INVITE_REQUEST_SIZE_10)
            {
                CServerLog.GetLogger().info("[INVITE] bad request size = {0}", wSize);
                return;
            }

            var tRequest = new byte[wSize];
            Array.Copy(cPacket.GetPacketData(), 6, tRequest, 0, wSize);
            var nInviteeClientKey = BitConverter.ToInt32(tRequest, 0x00);
            var nInviteeUserID = BitConverter.ToInt32(tRequest, 0x04);

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            if (cContext.tStatInfo.iUserInChannelLobby < 3 ||
                nChannelID == -1 || nRoomID == -1)
            {
                return;
            }

            var eResult = INVITE_RESULT.INVITE_NOTINWAITINGROOM;
            var cInviteeContext = CMainServer.GetNetworkManager().GetSocketContext(nInviteeClientKey);
            if (cInviteeContext != null &&
                cInviteeContext.tStatInfo.nUserID == nInviteeUserID &&
                cInviteeContext.tStatInfo.iUserInChannelLobby == 2 &&
                cInviteeContext.tStatInfo.nChannelID == nChannelID)
            {
                eResult = cInviteeContext.tStatInfo.tUserSetting.bRejectInvitation
                    ? INVITE_RESULT.INVITE_REFUSE_RESOLUTELY
                    : INVITE_RESULT.INVITE_CONSENT;
            }

            if (eResult == INVITE_RESULT.INVITE_CONSENT)
            {
                var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
                if (cRoomInfo == null) return;

                var tNotify = new byte[MM_INVITE_NOTI_SIZE_10];
                // The original copies the whole 0x22 clan block before writing the name
                // over its tail, so the mark words only survive past the name terminator.
                CChannelMgmt.WriteClanInfo10(tNotify, MM_INVITE_CLAN_10, cContext.tStatInfo.tClanInfo);
                WriteRoom10String(tNotify, MM_INVITE_NAME_10, SF_MAX_CHARACTER_NAME_LENGTH,
                    cContext.tStatInfo.szCallName);
                WriteRoom10Int16(tNotify, MM_INVITE_ROOM_10, nRoomID);
                WriteRoom10String(tNotify, MM_INVITE_ROOM_PW_10, MM_ROOM_PW_MAXLENGTH,
                    cRoomInfo.szRoomPassword);

                var cNotifyPacket = new CPacketWriter();
                cNotifyPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cNotifyPacket.SetSecondClass(PROTOCOL_INVITE);
                cNotifyPacket.WriteByteArray(tNotify, 0, tNotify.Length);
                CServer.SendMessage(cInviteeContext, cNotifyPacket);
                return;
            }

            var tData = new byte[MM_INVITE_RESULT_SIZE_10];
            if (cInviteeContext != null &&
                cInviteeContext.tStatInfo.nUserID != -1 && cInviteeContext.tStatInfo.nUserID != 0)
            {
                CChannelMgmt.WriteClanInfo10(tData, MM_INVITE_CLAN_10, cInviteeContext.tStatInfo.tClanInfo);
                WriteRoom10String(tData, MM_INVITE_NAME_10, SF_MAX_CHARACTER_NAME_LENGTH,
                    cInviteeContext.tStatInfo.szCallName);
            }
            WriteRoom10Int32(tData, MM_INVITE_RESULT_10, (int) eResult);

            var cResultPacket = new CPacketWriter();
            cResultPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cResultPacket.SetSecondClass(PROTOCOL_INVITE_RESULT);
            cResultPacket.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cResultPacket);
        }

        // 1.0 MM_ROOMLEAVE answers with a bare 4-byte int before any of the room
        // traffic happens (handler 0x4c8e30): only a player who was not in the room
        // (leave code -2) gets a failure, the room is destroyed on -1/-3, and the
        // tail that puts him back in the channel lobby runs whatever the answer was.
        // 1.0 has neither the force-finished game nor the AI host move of the port.
        private const int MM_ROOMLEAVE_RESULT_SIZE_10 = 0x04;

        // 1.0 tells the game manager to drop a destroyed room with a 12-byte frame:
        // channel, room, the manager key ip and the manager key.
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct PROTO_GMGMT_DESTROY_ROOM_10
        {
            public short nChannelID;
            public short nRoomID;
            public int dwGameServerManagerKeyIP;
            public int nGameServerManagerKey;
        }

        private static void OnMMRoomLeave(CMMUserContext cContext, CPacket cPacket)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            var nResult = 0;
            var nLeaveRet = 0;
            var nBefBossClientKey = -1;
            var tGameServerInfo = new GAMESERVER_INFO();

            if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_MM_ROOMLEAVE] ROOMLEAVE_UNKNOWNERROR : {0}, {1}",
                    cContext.tStatInfo.szCallName, cContext.tStatInfo.iUserInChannelLobby);
                nResult = 2;
            }
            else if (nChannelID == -1 || nRoomID == -1)
            {
                CServerLog.GetLogger().info(
                    "[PROTOCOL_MM_ROOMLEAVE] ROOMLEAVE_WRONGROOM : {0}",
                    cContext.tStatInfo.szCallName);
                nResult = 1;
            }
            else
            {
                nBefBossClientKey = g_pChannelMgmt.GetBossClientKey(nChannelID, nRoomID);
                nLeaveRet = g_pChannelMgmt.LeaveRoom(nChannelID, nRoomID, cContext.nClientKey,
                    out _, out tGameServerInfo);

                CServerLog.GetLogger().etcinfo(
                    "<<<iUserInChannelLobby>> PROTOCOL_MM_ROOMLEAVE : {0} CHANNEL : {1} ROOM ======================== {2} , {3}",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName, nLeaveRet);

                if (nLeaveRet == -2)
                {
                    nResult = 1;
                    cContext.tStatInfo.iUserInChannelLobby = 2;
                }
            }

            var tData = new byte[MM_ROOMLEAVE_RESULT_SIZE_10];
            WriteRoom10Int32(tData, 0x00, nResult);

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_MM_ROOMLEAVE_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);

            if (nResult == 0)
            {
                if (nLeaveRet == -1 || nLeaveRet == -3)
                {
                    SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_REMOVE, cContext.nClientKey, -1, -1, -1);
                    SendGmgmtDestroyRoom10(nChannelID, nRoomID, cContext, tGameServerInfo);
                }
                else
                {
                    if (cContext.nClientKey == nBefBossClientKey)
                        SendRoomBossChange(nChannelID, nRoomID);

                    SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_REMOVE, cContext.nClientKey);
                    SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
                }
            }

            SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_ADD, cContext);
            cContext.tStatInfo.iUserInChannelLobby = 2;
            cContext.tStatInfo.nRoomID = -1;
            CBuddyUtil.OnLocalUserLocationChanged(cContext);
        }

        private static void SendGmgmtDestroyRoom10(short nChannelID, short nRoomID,
            CMMUserContext cContext, GAMESERVER_INFO tGameServerInfo)
        {
            if (tGameServerInfo.nGameServerManagerKey == -1) return;

            var tDestroyRoom = new PROTO_GMGMT_DESTROY_ROOM_10
            {
                nChannelID = nChannelID,
                nRoomID = nRoomID,
                dwGameServerManagerKeyIP = (int) tGameServerInfo.dwGameServerManagerKeyIP,
                nGameServerManagerKey = tGameServerInfo.nGameServerManagerKey
            };

            var cSirPacket = new CSirPacket();
            cSirPacket.SetFirstClass(PROTOCOL_MM);
            cSirPacket.SetSecondClass(PROTOCOL_GMGMT_DESTROY_ROOM);
            cSirPacket.CopyToUserDataArea(tDestroyRoom);

            if (!cSirPacket.CheckValidPacket()) return;

            if (CGMSConnHandlerList.GetInstance().Send(cSirPacket))
            {
                CServerLog.PrintGMGMTDestroyInfo(
                    "[GMGMT_DESTROY_ROOM][PROTOCOL_MM_ROOMLEAVE] CHANNEL : {0}, ROOM : {1}, USN : {2}, " +
                    "GSM_KEY_IP : {3}, GSM_KEY : {4}",
                    nChannelID, nRoomID, cContext.tStatInfo.nUserID,
                    tGameServerInfo.dwGameServerManagerKeyIP, tGameServerInfo.nGameServerManagerKey);
            }
            else
            {
                CServerLog.GetLogger().error(
                    "[GMGMT_DESTROY_ROOM][PROTOCOL_MM_ROOMLEAVE] send failed, CHANNEL : {0}, ROOM : {1}",
                    nChannelID, nRoomID);
            }
        }

        // 1.0 MM_ROOMENTER sends a 0x20-byte request and expects one fixed 0xFE4-byte
        // frame at class (1, 55): an int result, then the room record and 16 0xF0-byte
        // slot records. The 3.0 structs differ in field order and are split over
        // extension packets, so both directions are packed by hand (original handler
        // 0x4c73c3, slot marshall 0x4751c0). A request that is not exactly 0x20 bytes
        // long, or that names room -1, is answered with nothing at all.
        private const int MM_ROOMENTER_REQUEST_SIZE_10 = 0x20;
        private const int MM_ROOMENTER_RESULT_SIZE_10 = 0xFE4;
        private const int MM_USER_LOCATION_NOTI_SIZE_10 = 0x0E;

        private static void OnMMRoomEnter(CMMUserContext cContext, CPacket cPacket)
        {
            var wSize = cPacket.GetReceivedSize();
            if (wSize != MM_ROOMENTER_REQUEST_SIZE_10)
            {
                CServerLog.GetLogger().info("[MM_ROOMENTER] bad request size = {0}", wSize);
                return;
            }

            var tRequest = new byte[wSize];
            Array.Copy(cPacket.GetPacketData(), 6, tRequest, 0, wSize);

            var nRoomID = BitConverter.ToInt16(tRequest, 0x00);
            if (nRoomID < 0) return;

            var szRoomPassword = ReadRoom10String(tRequest, 0x02, MM_ROOM_PW_MAXLENGTH);
            var bLeagueGame = tRequest[0x16] != 0;
            var dwLeagueIndex = BitConverter.ToUInt32(tRequest, 0x18);
            var dwTeamIndex = BitConverter.ToUInt32(tRequest, 0x1C);

            var nChannelID = cContext.tStatInfo.nChannelID;
            var tData = new byte[MM_ROOMENTER_RESULT_SIZE_10];
            var bEntered = false;

            if (cContext.tStatInfo.iUserInChannelLobby != 2)
            {
                WriteRoom10Int32(tData, 0x00, (int) ROOMENTER_RESULT.ROOMENTER_UNKNOWNERROR);
            }
            else if (nRoomID >= MM_CHANNEL_MAX_ROOM)
            {
                WriteRoom10Int32(tData, 0x00, (int) ROOMENTER_RESULT.ROOMENTER_WRONGROOM);
            }
            else if (g_pChannelMgmt.AmIBanned(nChannelID, nRoomID, cContext.tStatInfo.nUserID))
            {
                WriteRoom10Int32(tData, 0x00, (int) ROOMENTER_RESULT.ROOMENTER_BANNED);
            }
            else
            {
                var nEnterResult = g_pChannelMgmt.EnterRoom(
                    nChannelID, nRoomID, szRoomPassword,
                    cContext.nClientKey, cContext.tStatInfo.nUserID,
                    0, bLeagueGame, dwLeagueIndex, dwTeamIndex);

                // The original reports the requested room number even when the join
                // was refused.
                WriteRoom10Int16(tData, MM_ROOMENTER_ROOM_10, nRoomID);

                if (nEnterResult >= 0)
                {
                    cContext.tStatInfo.iUserInChannelLobby = 3;
                    cContext.tStatInfo.nRoomID = nRoomID;
                    bEntered = true;
                    PackRoomEnter10(tData, g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID), nRoomID);

                    CServerLog.GetLogger().etcinfo(
                        "<<<iUserInChannelLobby>> PROTOCOL_MM_ROOMENTER : {0} CHANNEL : {1} ROOM ======================== {2}",
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                }
                else
                {
                    WriteRoom10Int32(tData, 0x00, (int) MapRoomEnterResult10(nEnterResult));
                    CServerLog.GetLogger().info(
                        "[ROOM_ENTER] rejected, code = {0}, room = {1}, user = {2}",
                        nEnterResult, nRoomID, cContext.tStatInfo.nUserID);
                }
            }

            SendRoom10EnterResult(cContext, tData);
            if (!bEntered) return;

            // The original notifies the channel lobby, the channel room list and the
            // room members in this order, then the joiner itself about the others.
            SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_REMOVE, cContext);
            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, cContext.nClientKey, -1, -1, -1);
            SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_ADD, cContext.nClientKey);
            // 1.0: ROOM_BOSSCHANGE (79) is the frame that makes the local client swap
            // NORMALMENU for HOSTMENU (and enable ButtonStart) once the joiner's slot
            // is in place; see SendRoomBossChange10 for the byte layout.
            SendRoomBossChange10(nChannelID, nRoomID);

            CBuddyUtil.OnLocalUserLocationChanged(cContext);

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                SendUserLocation10(cContext, ref cRoomInfo.m_aBlackListPlayers[i]);
                SendUserLocation10(cContext, ref cRoomInfo.m_aGlobalRiskPlayers[i]);
            }
        }

        // 1.0 maps its internal join codes onto the result the client shows; the AI
        // modes the 3.0 port added have no 1.0 code and fall into the unknown error.
        private static ROOMENTER_RESULT MapRoomEnterResult10(short nEnterResult)
        {
            switch (nEnterResult)
            {
                case -1: return ROOMENTER_RESULT.ROOMENTER_FULL;
                case -2: return ROOMENTER_RESULT.ROOMENTER_WRONGROOM;
                case -4: return ROOMENTER_RESULT.ROOMENTER_WRONGPASSWORD;
                case -5: return ROOMENTER_RESULT.ROOMENTER_WRONGROOM;
                case -6: return ROOMENTER_RESULT.ROOMENTER_PLAYING;
                case -7: return ROOMENTER_RESULT.ROOMENTER_WRONGROOM;
                case -9: return ROOMENTER_RESULT.ROOMENTER_FULL;
                case -10: return ROOMENTER_RESULT.ROOMENTER_FULL;
                case -11: return ROOMENTER_RESULT.ROOMENTER_NOT_LEAGUEROOM;
                case -12: return ROOMENTER_RESULT.ROOMENTER_PLAYING;
                default: return ROOMENTER_RESULT.ROOMENTER_UNKNOWNERROR;
            }
        }

        private static void PackRoomEnter10(byte[] buff, CRoomInfo cRoomInfo, short nRoomID)
        {
            var p = MM_ROOMENTER_ROOM_10;

            WriteRoom10Int16(buff, p + 0x00, nRoomID);
            WriteRoom10Int16(buff, p + 0x02, cRoomInfo.nRoomMaxUser);
            WriteRoom10Int16(buff, p + 0x04, cRoomInfo.nRoomObserverMaxUser);
            // The join record carries the map the room is actually on, not the one it
            // was created with.
            WriteRoom10Int16(buff, p + 0x06, cRoomInfo.nRealMapType);
            buff[p + 0x08] = (byte) (cRoomInfo.bIsFreeCamera ? 1 : 0);
            WriteRoom10Int32(buff, p + 0x0C, (int) cRoomInfo.eGameRule);
            buff[p + 0x10] = cRoomInfo.eWeaponType;
            buff[p + 0x11] = cRoomInfo.eItemDropType;
            WriteRoom10Int32(buff, p + 0x14, (int) cRoomInfo.eWinCondition);
            WriteRoom10Int32(buff, p + 0x18, cRoomInfo.nWinGoal);
            buff[p + 0x1C] = (byte) (cRoomInfo.bEliteMode ? 1 : 0);

            // 1.0 frame layout is 8+8 slots per team (TEAM_B_10 = TEAM_A_10 + 8*0xF0,
            // total 0xF20 + p). The CRoomInfo slot arrays are 25-deep (3.0 50-user
            // rooms), so only the first 8 slots of each team fit the 1.0 wire format;
            // writing MM_ROOM_TEAM_MAX_USER (25) slots per team overruns the 0xFE4
            // buffer with IndexOutOfRange.
            for (var i = 0; i < 8; i++)
            {
                PackSlotInfo10(buff, p + MM_ROOMENTER_TEAM_A_10 + i * MM_SLOTINFO_10_SIZE,
                    ref cRoomInfo.m_aBlackListPlayers[i]);
                PackSlotInfo10(buff, p + MM_ROOMENTER_TEAM_B_10 + i * MM_SLOTINFO_10_SIZE,
                    ref cRoomInfo.m_aGlobalRiskPlayers[i]);
            }

            buff[p + 0xF20] = (byte) (cRoomInfo.bIsPlayingEnter ? 1 : 0);
            WriteRoom10Single(buff, p + 0xF24, cRoomInfo.fTimeToRespawn);
            WriteRoom10Int16(buff, p + 0xF28, (short) cRoomInfo.wInitialTP);
            buff[p + 0xF2A] = (byte) (cRoomInfo.bFriendlyFire ? 1 : 0);

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                WriteRoom10Int32(buff, p + 0xF44, (int) cRoomInfo.m_dwTeamEffectCount);

            WriteRoom10Int32(buff, p + 0xF48, (int) cRoomInfo.m_dwVVIPUserCount);

            // p + 0xF4C onwards is only filled by the original for league rooms, and
            // the client ignores it when the league marker stays zero.

#if DEBUG
            CServerLog.GetLogger().info(
                "[MM_ROOMENTER] wire slotA0 boss={0} bot={1} obs={2} team={3} usn={4} name='{5}' | " +
                "slotB0 boss={6} bot={7} obs={8} team={9} usn={10} name='{11}' | max={12} obsMax={13} map={14}",
                buff[p + MM_ROOMENTER_TEAM_A_10 + 0x00], buff[p + MM_ROOMENTER_TEAM_A_10 + 0x01],
                buff[p + MM_ROOMENTER_TEAM_A_10 + 0x02], BitConverter.ToInt16(buff, p + MM_ROOMENTER_TEAM_A_10 + 0x04),
                BitConverter.ToInt32(buff, p + MM_ROOMENTER_TEAM_A_10 + 0x20),
                ReadRoom10String(buff, p + MM_ROOMENTER_TEAM_A_10 + 0x46, SF_MAX_CHARACTER_NAME_LENGTH),
                buff[p + MM_ROOMENTER_TEAM_B_10 + 0x00], buff[p + MM_ROOMENTER_TEAM_B_10 + 0x01],
                buff[p + MM_ROOMENTER_TEAM_B_10 + 0x02], BitConverter.ToInt16(buff, p + MM_ROOMENTER_TEAM_B_10 + 0x04),
                BitConverter.ToInt32(buff, p + MM_ROOMENTER_TEAM_B_10 + 0x20),
                ReadRoom10String(buff, p + MM_ROOMENTER_TEAM_B_10 + 0x46, SF_MAX_CHARACTER_NAME_LENGTH),
                BitConverter.ToInt16(buff, p + 0x02), BitConverter.ToInt16(buff, p + 0x04),
                BitConverter.ToInt16(buff, p + 0x06));
#endif
        }

        private static void SendRoom10EnterResult(CMMUserContext cContext, byte[] tData)
        {
#if DEBUG
            CServerLog.GetLogger().packet(
                "[MM_ROOMENTER] sent {0} bytes, result = {1}, room = {2}",
                tData.Length, BitConverter.ToInt32(tData, 0), BitConverter.ToInt16(tData, 4));
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_MM_ROOMENTER_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        // 1.0 tells the member that just joined where everybody else is: a 0x0E-byte
        // record per slot (13-byte name plus the location byte) sent as (10, 1, 4).
        private static void SendUserLocation10(CMMUserContext cTarget, ref SLOTINFO tSlotInfo)
        {
            if (tSlotInfo.nClientKey < 0 || tSlotInfo.nClientKey == cTarget.nClientKey) return;

            var cSlotContext = CMainServer.GetNetworkManager().GetSocketContext(tSlotInfo.nClientKey);
            if (cSlotContext == null) return;

            var tData = new byte[MM_USER_LOCATION_NOTI_SIZE_10];
            WriteRoom10String(tData, 0x00, SF_MAX_CHARACTER_NAME_LENGTH, cSlotContext.tStatInfo.szCallName);
            tData[0x0D] = (byte) cSlotContext.tStatInfo.eRoomLocation;

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacketWriter.SetSecondClass(PROTOCOL_ROOM_SECOND);
            cPacketWriter.SetThirdClass(PROTOCOL_USER_LOCATION_NOTI);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cTarget, cPacketWriter);
        }

        // 1.0 MM_ROOMCREATE carries a 0x94-byte request and is answered with a fixed
        // 0x104-byte result frame. Neither matches the 3.0 structs (field order, size
        // and the VVIP array element type differ), so both directions are packed by
        // hand. The original rejects any request whose length is not exactly 0x94
        // without replying, and maps its internal error codes through the table at
        // 0x4caee0: -2 reports the channel as full, -10 an unknown error, while a
        // settings-validation failure leaves the whole result frame zeroed.
        private const int MM_ROOMCREATE_REQUEST_SIZE_10 = 0x94;
        private const int MM_ROOMCREATE_RESULT_SIZE_10 = 0x104;
        private const int MM_ROOM_NAME_10_LENGTH = 0x51;
        private const int MM_ROOM_TEAM_NAME_10_LENGTH = 33;

        private static void OnMMRoomCreate(CMMUserContext cContext, CPacket cPacket)
        {
            var wSize = cPacket.GetReceivedSize();
            if (wSize != MM_ROOMCREATE_REQUEST_SIZE_10)
            {
                CServerLog.GetLogger().info("[MM_ROOMCREATE] bad request size = {0}", wSize);
                return;
            }

            var tRequest = new byte[wSize];
            Array.Copy(cPacket.GetPacketData(), 6, tRequest, 0, wSize);

            var tRoomCreate = new PROTO_MM_ROOMCREATE
            {
                szRoomPW = ReadRoom10String(tRequest, 0x00, MM_ROOM_PW_MAXLENGTH),
                bIsOpen = tRequest[0x14] != 0,
                bIsFreeCamera = tRequest[0x15] != 0,
                nRoomMaxUser = BitConverter.ToInt16(tRequest, 0x16),
                nRoomObserverMaxUser = BitConverter.ToInt16(tRequest, 0x18),
                nMapType = BitConverter.ToInt16(tRequest, 0x1A),
                eGameRule = (ROUNDTYPE) BitConverter.ToInt32(tRequest, 0x1C),
                eWeaponType = tRequest[0x20],
                eItemDropType = tRequest[0x21],
                bBanFlash = tRequest[0x22],
                // 1.0 has no slot-count byte in this request; the host alone is in
                // the room until somebody joins.
                nRoomUser = 1,
                eWinCondition = (DEATHMATCHTYPE) BitConverter.ToInt32(tRequest, 0x24),
                nWinGoal = BitConverter.ToInt32(tRequest, 0x28),
                bEliteMode = tRequest[0x2C] != 0,
                bFriendlyFire = tRequest[0x2D] != 0,
                bIsPlayingEnter = tRequest[0x2E] != 0,
                fTimeToRespawn = BitConverter.ToSingle(tRequest, 0x80),
                m_bLeagueGame = tRequest[0x84] != 0,
                m_dwLeagueIndex = BitConverter.ToUInt32(tRequest, 0x88),
                m_dwTeamIndex = BitConverter.ToUInt32(tRequest, 0x8C),
                m_nLeagueRoomID = BitConverter.ToUInt32(tRequest, 0x90),
                szHash = "",
                szUCCMapPath = "",
                nBotDifficulty = -1
            };
            // 1.0 room names are 80 characters, the in-memory 3.0 field holds 26.
            var szRoomName = ReadRoom10String(tRequest, 0x2F, MM_ROOM_NAME_10_LENGTH);
            NativeUtil.strncpy(ref tRoomCreate.szRoomName, szRoomName, MM_ROOM_NAME_MAXLENGTH);

            var nChannelID = cContext.tStatInfo.nChannelID;
            var tData = new byte[MM_ROOMCREATE_RESULT_SIZE_10];
            short nRoomID = -10;

            if (cContext.tStatInfo.iUserInChannelLobby == 2 && nChannelID != -1)
            {
                nRoomID = g_pChannelMgmt.GetChannelRoomCount(nChannelID) >= MM_CHANNEL_MAX_ROOM
                    ? (short) -1
                    : g_pChannelMgmt.WaitCreateRoom(nChannelID, cContext, ref tRoomCreate);
            }

            if (nRoomID >= 0)
            {
                var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);

                WriteRoom10Int32(tData, 0x00, (int) ROOMCREATE_RESULT.ROOMCREATE_SUCCESS);
                WriteRoom10Int16(tData, 0x04, nRoomID);

                if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                    WriteRoom10Int32(tData, 0x08, (int) cRoomInfo.m_dwTeamEffectCount);

                var aVVIPItems = cContext.cInven.GetVVIPItemList();
                WriteRoom10Int32(tData, 0x10, aVVIPItems.Count);
                for (var i = 0; i < aVVIPItems.Count && i < MAX_VVIP_ITEM_NUM; i++)
                    WriteRoom10Int32(tData, 0x14 + i * 4, aVVIPItems[i].GetItemIndex());

                if (cRoomInfo.nLeagueKey > 0 && tRoomCreate.m_bLeagueGame && cRoomInfo.bLeagueGameRoom)
                {
                    WriteRoom10Int32(tData, 0x98, 1);
                    WriteRoom10String(tData, 0x9C, MM_ROOM_TEAM_NAME_10_LENGTH, cRoomInfo.m_szFirstTeamName);
                    WriteRoom10String(tData, 0xBD, MM_ROOM_TEAM_NAME_10_LENGTH, cRoomInfo.m_szSecondTeamName);
                }

                g_pChannelMgmt.RealCreateRoom(cContext, nChannelID, nRoomID);
                cContext.tStatInfo.nRoomID = nRoomID;
                cContext.tStatInfo.iUserInChannelLobby = 3;

                // Auto-bot: put one bot on the OPPOSITE team right after the room is
                // created (and after the host joins the room broadcast group, lobby==3),
                // so a single client can pass the START_GAME population/balance check
                // (IsAllReady) without a second player. The chat "addbot" path is
                // unreliable under the 1.0 client, hence this explicit hook. AddBot
                // self-guards AI-mode rooms (returns -2 there, they fill via AddAIBot).
                if (CServerConfig.GetIsBotEnable())
                {
                    var nBotSlot = g_pChannelMgmt.AddBot(nChannelID, nRoomID,
                        TEAM_INDEX_GLOBAL_RISK, 0);
                    if (nBotSlot >= 0)
                    {
                        SendChangeBotsData(CHANGEBOTSDATA.CHANGEBOTSDATA_ADD,
                            TEAM_INDEX_GLOBAL_RISK, nBotSlot, cContext);
                        CServerLog.GetLogger().info(
                            "[ROOM_CREATE] auto-bot added: room = {0}, team = GLOBAL_RISK, slot = {1}",
                            nRoomID, nBotSlot);
                    }
                    else
                    {
                        CServerLog.GetLogger().info(
                            "[ROOM_CREATE] auto-bot NOT added: AddBot returned {0}", nBotSlot);
                    }
                }

                CServerLog.GetLogger().etcinfo(
                    "<<<iUserInChannelLobby>> PROTOCOL_MM_ROOMCREATE : {0} CHANNEL : {1} ROOM ======================== {2}",
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                CServerLog.GetLogger().info(
                    "[ROOM_CREATE] host = {0}, room = {1}, name = '{2}', rule = {3}, map = {4}, max = {5}, observer = {6}",
                    cContext.tStatInfo.nUserID, nRoomID, szRoomName,
                    tRoomCreate.eGameRule, tRoomCreate.nMapType, tRoomCreate.nRoomMaxUser,
                    tRoomCreate.nRoomObserverMaxUser);
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_ADD, cContext.nClientKey, -1, -1, -1);
                SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_REMOVE, cContext);

                SendRoom10CreateResult(cContext, tData);

                // 1.0: the room member list UI is populated from the room-enter big
                // packet (0xFE4, all slots of both teams). The room creator never
                // sends MM_ROOMENTER itself, so the original server pushes the same
                // enter result to the host right after the create ACK — without it
                // the host sees an empty member list (self and bots invisible).
                // PackRoomEnter10 runs after AddBot, so the bot slot is included.
                var tEnterData = new byte[MM_ROOMENTER_RESULT_SIZE_10];
                WriteRoom10Int16(tEnterData, MM_ROOMENTER_ROOM_10, nRoomID);
                PackRoomEnter10(tEnterData, cRoomInfo, nRoomID);
                SendRoom10EnterResult(cContext, tEnterData);
                SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_ADD, cContext.nClientKey);
                // 1.0: the creator never sends MM_ROOMENTER, so the only frame that
                // flips its room UI to HOSTMENU is ROOM_BOSSCHANGE (79) carrying its
                // own team/slot. Without it the host keeps the normal menu (ready
                // button only) even though the slot's bIsBoss byte is already 1.
                SendRoomBossChange10(nChannelID, nRoomID);

                CBuddyUtil.OnLocalUserLocationChanged(cContext);
                return;
            }

            switch (nRoomID)
            {
                case -2:
                    WriteRoom10Int32(tData, 0x00, (int) ROOMCREATE_RESULT.ROOMCREATE_ROOMFULL);
                    CServerLog.GetLogger().info("ROOMCREATE_ROOMFULL, count = {0}", ++m_aMMCreateRoomErrorCounter[1]);
                    break;
                case -10:
                    WriteRoom10Int32(tData, 0x00, (int) ROOMCREATE_RESULT.ROOMCREATE_UNKNOWNERROR);
                    CServerLog.GetLogger().info("ROOMCREATE_UNKNOWNERROR, count = {0}", ++m_aMMCreateRoomErrorCounter[2]);
                    break;
                default:
                    // A rejected setting combination is answered with an empty result
                    // frame, so log why the client saw nothing happen.
                    CServerLog.GetLogger().info(
                        "[ROOM_CREATE] rejected, code = {0}, rule = {1}, map = {2}, weapon = {3}, max = {4}, observer = {5}, goal = {6}, respawn = {7:N1}",
                        nRoomID, tRoomCreate.eGameRule, tRoomCreate.nMapType, tRoomCreate.eWeaponType,
                        tRoomCreate.nRoomMaxUser, tRoomCreate.nRoomObserverMaxUser, tRoomCreate.nWinGoal,
                        tRoomCreate.fTimeToRespawn);
                    break;
            }

            SendRoom10CreateResult(cContext, tData);
        }

        private static void SendRoom10CreateResult(CMMUserContext cContext, byte[] tData)
        {
#if DEBUG
            CServerLog.GetLogger().packet(
                "[MM_ROOMCREATE] sent {0} bytes, result = {1}, room = {2}",
                tData.Length, BitConverter.ToInt32(tData, 0), BitConverter.ToInt16(tData, 4));
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_MM_ROOMCREATE_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        // 1.0 CHANGE_TEAMINDEX (85) and CHANGE_OBSERVERINDEX (42) are the same
        // 0x14-byte frame (senders 0x4cbad0 and 0x4cbb80): the 14-byte name, the team
        // index at +0x0E, the slot index at +0x10 and the observer flag at +0x12. The
        // 3.0 struct prepends nothing but carries an extra room-location byte, so the
        // frame is packed by hand.
        private const int MM_CHANGE_TEAMINDEX_SIZE_10 = 0x14;

        private static void SendChangeTeamIndex10(int nSecondClass, CMMUserContext cContext,
            short nTeamIndex, short nSlotIndex, bool bObserverState)
        {
            var tData = new byte[MM_CHANGE_TEAMINDEX_SIZE_10];
            WriteRoom10String(tData, 0x00, SF_MAX_CHARACTER_NAME_LENGTH, cContext.tStatInfo.szCallName);
            WriteRoom10Int16(tData, 0x0E, nTeamIndex);
            WriteRoom10Int16(tData, 0x10, nSlotIndex);
            tData[0x12] = (byte) (bObserverState ? 1 : 0);

            // 1.0 answers the subject with the 8-byte ROOMTEAM_CHANGE_RESULT and relies on
            // the 0x14 CHANGE_TEAMINDEX frame to move the slot itself.  The retail
            // broadcaster (0x4e4270) skips the sender key, but in a 1.0 room the subject
            // is the only lobby member, so the frame never reaches the client that needs
            // it and the slot never moves on screen (only the bot, driven by
            // CHANGE_BOTSDATA, appears to move).  Send it to the sender as well.
            var bSent = BCastRoomLobbySend10(PROTOCOL_MATCHMAKING, nSecondClass, 0,
                -1, cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, tData);
#if DEBUG
            CServerLog.GetLogger().info(
                "[PROTOCOL_CHANGE_TEAMINDEX] send second={0} clientKey={1} name='{2}' team={3} slot={4} obs={5} ok={6}",
                nSecondClass, cContext.nClientKey, cContext.tStatInfo.szCallName,
                nTeamIndex, nSlotIndex, bObserverState, bSent);
#endif
        }

        // 1.0 CHANGE_OBSERVERDATA (41) carries a 6-byte request of three shorts and is
        // answered with one fixed 8-byte ROOMOBSERVER_RESULT (40) frame: the int result
        // at +0x00, the team index at +0x04 and the slot index at +0x06.  A request of
        // any other length is logged and left unanswered, and only a user already in a
        // room (lobby state 3) gets a result; the team index is taken back even for a
        // rejected change, but not for that lobby guard.
        private const int MM_CHANGE_OBSERVER_REQUEST_SIZE_10 = 0x06;
        private const int MM_ROOMOBSERVER_RESULT_SIZE_10 = 0x08;

        private static void OnChangeObserverData(CMMUserContext cContext, CPacket cPacket)
        {
            var wSize = cPacket.GetReceivedSize();
            if (wSize != MM_CHANGE_OBSERVER_REQUEST_SIZE_10)
            {
                CServerLog.GetLogger().info("[CHANGE_OBSERVERDATA] bad request size = {0}", wSize);
                return;
            }

            var tRequest = new byte[wSize];
            Array.Copy(cPacket.GetPacketData(), 6, tRequest, 0, wSize);

            var tChangeObserver = new PROTO_CHANGE_OBSERVER
            {
                nTeamIndex = BitConverter.ToInt16(tRequest, 0x00),
                nSlotIndex = BitConverter.ToInt16(tRequest, 0x02),
                nNewSlotIndex = BitConverter.ToInt16(tRequest, 0x04)
            };

            var tData = new byte[MM_ROOMOBSERVER_RESULT_SIZE_10];

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                WriteRoom10Int32(tData, 0x00, (int) ROOMOBSERVER.ROOM_OBSERVER_UNKNOWNERROR);
            }
            else
            {
                var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
                var bBefObserverState = g_pChannelMgmt
                    .GetUserInfoInRoomByUserID(nChannelID, nRoomID, cContext.tStatInfo.nUserID).bIsObserver;

                var nChangeObserverRet = g_pChannelMgmt.ChangeObserverData(
                    nChannelID, nRoomID, cContext.nClientKey, tChangeObserver);
                if (nChangeObserverRet < 0)
                {
                    if (nChangeObserverRet == -1)
                    {
                        WriteRoom10Int32(tData, 0x00, (int) ROOMOBSERVER.ROOM_OBSERVER_TO_PLAYER_FULL);
                    }
                    else if (nChangeObserverRet == -2)
                    {
                        WriteRoom10Int32(tData, 0x00, (int) ROOMOBSERVER.ROOM_PLAYER_TO_OBSERVER_FULL);
                    }
                    else if (nChangeObserverRet == -3)
                    {
                        WriteRoom10Int32(tData, 0x00, (int) ROOMOBSERVER.ROOM_OBSERVER_UNKNOWNERROR);
                    }
                }
                else
                {
                    WriteRoom10Int32(tData, 0x00, (int) ROOMOBSERVER.ROOM_OBSERVER_CHANGE_SUCCESS);
                    WriteRoom10Int16(tData, 0x06, nChangeObserverRet);

                    var bAftObserverState = g_pChannelMgmt
                        .GetUserInfoInRoomByUserID(nChannelID, nRoomID, cContext.tStatInfo.nUserID).bIsObserver;

                    if (cContext.cInven.HaveVVIPItem())
                    {
                        var tProtoVVIPRoomUserChange = new PROTO_VVIP_ROOM_USER_CHANGE();
                        tProtoVVIPRoomUserChange.m_nRoomID = nRoomID;

                        if (bBefObserverState && !bAftObserverState)
                        {
                            var dwBefVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;
                            cRoomInfo.m_dwVVIPUserCount++;
                            if (dwBefVVIPUserCount == 0 && cRoomInfo.m_dwVVIPUserCount != 0)
                            {
                                tProtoVVIPRoomUserChange.m_dwVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;
                                SendProtoVVIPRoomUserChange(nChannelID, ref tProtoVVIPRoomUserChange);
                            }
                        }
                        else if (!bBefObserverState && bAftObserverState)
                        {
                            cRoomInfo.m_dwVVIPUserCount--;
                            if (cRoomInfo.m_dwVVIPUserCount == 0)
                            {
                                tProtoVVIPRoomUserChange.m_dwVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;
                                SendProtoVVIPRoomUserChange(nChannelID, ref tProtoVVIPRoomUserChange);
                            }
                        }
                    }
                }

                WriteRoom10Int16(tData, 0x04, g_pChannelMgmt.GetTeamIndex(nChannelID, nRoomID, cContext.nClientKey));
            }

            SendRoom10ObserverResult(cContext, tData);

            if (BitConverter.ToInt32(tData, 0x00) != (int) ROOMOBSERVER.ROOM_OBSERVER_CHANGE_SUCCESS) return;

            var nTeamIndex = BitConverter.ToInt16(tData, 0x04);
            var nSlotIndex = BitConverter.ToInt16(tData, 0x06);
            var bObserverState = g_pChannelMgmt.GetObserverState(
                cContext, nChannelID, nRoomID, nTeamIndex, nSlotIndex);

            SendChangeTeamIndex10(PROTOCOL_CHANGE_OBSERVERINDEX,
                cContext, nTeamIndex, nSlotIndex, bObserverState);
        }

        private static void SendRoom10ObserverResult(CMMUserContext cContext, byte[] tData)
        {
#if DEBUG
            CServerLog.GetLogger().packet(
                "[CHANGE_OBSERVERDATA] sent {0} bytes, result = {1}, team = {2}, slot = {3}",
                tData.Length, BitConverter.ToInt32(tData, 0),
                BitConverter.ToInt16(tData, 4), BitConverter.ToInt16(tData, 6));
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_ROOMOBSERVER_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        // 1.0 MM_ROOMSETTING_CHANGE is a 0x24-byte request answered with a fixed
        // 8-byte frame holding the int result and the team effect count (handler
        // 0x4c8913). Request fields are the free camera byte at +0x00, the two slot
        // counts at +0x02/+0x04, the map at +0x06, the rule at +0x08, the weapon at
        // +0x0C, the item drop at +0x0E, the win condition at +0x10, the win goal at
        // +0x14, elite at +0x18, the "playing but still enterable" byte at +0x19, the
        // respawn time at +0x1C, the initial team points at +0x20, friendly fire at
        // +0x22 and live viewing at +0x23. The round, bots and extension fields the
        // 3.0 port added have no 1.0 slot, so they are carried over from the room
        // instead of read out of bytes the client never sends.
        private const int MM_ROOMSETTING_CHANGE_SIZE_10 = 0x24;
        private const int MM_ROOMSETTING_CHANGE_RESULT_SIZE_10 = 0x08;

        private static void OnMMRoomSettingChange(CMMUserContext cContext, CPacket cPacket)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;

            if (nChannelID == -1 || nRoomID == -1)
            {
                return;
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo == null) return;

            var eOldGameRule = cRoomInfo.eGameRule;
            var eResult = ROOMSETTING.ROOMSETTING_UNKNOWNERROR;
            byte[] tRequest = null;

            // The original only refuses a room that is already playing, and reads the
            // request after the guards pass, so a rejected host never gets parsed.
            if (cContext.tStatInfo.iUserInChannelLobby != 3 ||
                g_pChannelMgmt.GetBossClientKey(nChannelID, nRoomID) != cContext.nClientKey ||
                cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
            {
                cRoomInfo.m_dwTeamEffectCount = 0;
            }
            else
            {
                PROTOCOL_ASSERT(cPacket.GetReceivedSize() == MM_ROOMSETTING_CHANGE_SIZE_10);

                tRequest = new byte[MM_ROOMSETTING_CHANGE_SIZE_10];
                Array.Copy(cPacket.GetPacketData(), 6, tRequest, 0, MM_ROOMSETTING_CHANGE_SIZE_10);

                var tRoomSettingChange = new PROTO_MM_ROOMSETTING_CHANGE
                {
                    eChangeFlag = (ROOMSETTINGCHANGEFLAG) 0,
                    bIsFreeCamera = tRequest[0x00] != 0,
                    nRoomMaxUser = BitConverter.ToInt16(tRequest, 0x02),
                    nRoomObserverMaxUser = BitConverter.ToInt16(tRequest, 0x04),
                    nMapType = BitConverter.ToInt16(tRequest, 0x06),
                    eGameRule = (ROUNDTYPE) BitConverter.ToInt32(tRequest, 0x08),
                    eWeaponType = tRequest[0x0C],
                    eItemDropType = tRequest[0x0E],
                    eWinCondition = (DEATHMATCHTYPE) BitConverter.ToInt32(tRequest, 0x10),
                    nWinGoal = BitConverter.ToInt32(tRequest, 0x14),
                    bEliteMode = tRequest[0x18] != 0,
                    bIsPlayingEnter = tRequest[0x19] != 0,
                    fTimeToRespawn = BitConverter.ToSingle(tRequest, 0x1C),
                    wInitialTP = BitConverter.ToUInt16(tRequest, 0x20),
                    bFriendlyFire = tRequest[0x22] != 0,
                    bLiveViewing = tRequest[0x23] != 0,
                    cRound = cRoomInfo.cRound,
                    bBalance = cRoomInfo.bWaveBalance,
                    sBotDifficulty = cRoomInfo.sBotDifficulty,
                    sBotWeapon = cRoomInfo.sBotWeapon,
                    bExtensionPack = cRoomInfo.bExtensionPack,
                    bAutoSwap = cRoomInfo.bAutoSwap,
                    bTigMatch = cRoomInfo.bTigMatch
                };

                var nChangeSetting = g_pChannelMgmt.ChangeSetting(nChannelID, nRoomID, ref tRoomSettingChange);

                eResult = nChangeSetting >= 0 ? ROOMSETTING.ROOMSETTING_SUCCESS
                    : nChangeSetting == -1 ? ROOMSETTING.ROOMSETTING_FAIL
                    : ROOMSETTING.ROOMSETTING_UNKNOWNERROR;

                if (nChangeSetting < 0)
                {
                    CServerLog.PrintGameRoomLog(
                        "[PROTOCOL_MM_ROOMSETTING_CHANGE] ChangeSetting Failed, Channel : {0}, RoomIndex : {1}, nChangeSetting : {2}, ReqUSN : {3}",
                        nChannelID, nRoomID, nChangeSetting, cContext.tStatInfo.nUserID);
                }

                if (eResult != ROOMSETTING.ROOMSETTING_SUCCESS)
                {
                    cRoomInfo.m_dwTeamEffectCount = 0;
                }
                else if (eOldGameRule == tRoomSettingChange.eGameRule)
                {
                    // Rule unchanged: the room keeps the count it already had.
                }
                else if (tRoomSettingChange.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                {
                    // Entering an AI mode costs every team member its team effect
                    // items, counted over the four human slots.
                    cRoomInfo.m_dwTeamEffectCount = 0;

                    for (var i = 0; i < 4; i++)
                    {
                        var nClientKeyInRoom = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                        if (nClientKeyInRoom < 0 || nClientKeyInRoom == 10000) continue;

                        var cContextInRoom = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                        if (cContextInRoom == null) continue;

                        cRoomInfo.m_dwTeamEffectCount +=
                            (uint) cContextInRoom.cInven.GetTeamEffectCount((int) cRoomInfo.eGameRule);
                    }
                }
                else
                {
                    cRoomInfo.m_dwTeamEffectCount = 0;
                }
            }

            var tData = new byte[MM_ROOMSETTING_CHANGE_RESULT_SIZE_10];
            WriteRoom10Int32(tData, 0x00, (int) eResult);
            WriteRoom10Int32(tData, 0x04, (int) cRoomInfo.m_dwTeamEffectCount);

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_MM_ROOMSETTING_CHANGE_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);

            if (eResult != ROOMSETTING.ROOMSETTING_SUCCESS) return;

            // The room lobby gets the request back as the server sent it, with the
            // values ChangeSetting clamped written over the ones the host asked for.
            var tBroadcast = new byte[MM_ROOMSETTING_CHANGE_SIZE_10];
            Array.Copy(tRequest, tBroadcast, MM_ROOMSETTING_CHANGE_SIZE_10);
            tBroadcast[0x00] = (byte) (cRoomInfo.bIsFreeCamera ? 1 : 0);
            WriteRoom10Int16(tBroadcast, 0x02, cRoomInfo.nRoomMaxUser);
            WriteRoom10Int16(tBroadcast, 0x04, cRoomInfo.nRoomObserverMaxUser);
            WriteRoom10Int16(tBroadcast, 0x06, cRoomInfo.nMapType);
            WriteRoom10Int32(tBroadcast, 0x08, (int) cRoomInfo.eGameRule);
            tBroadcast[0x0C] = cRoomInfo.eWeaponType;
            tBroadcast[0x0E] = cRoomInfo.eItemDropType;
            WriteRoom10Int32(tBroadcast, 0x10, (int) cRoomInfo.eWinCondition);
            WriteRoom10Int32(tBroadcast, 0x14, cRoomInfo.nWinGoal);
            tBroadcast[0x18] = (byte) (cRoomInfo.bEliteMode ? 1 : 0);
            tBroadcast[0x19] = (byte) (cRoomInfo.bIsPlayingEnter ? 1 : 0);
            WriteRoom10Single(tBroadcast, 0x1C, cRoomInfo.fTimeToRespawn);
            WriteRoom10Int16(tBroadcast, 0x20, (short) cRoomInfo.wInitialTP);
            tBroadcast[0x22] = (byte) (cRoomInfo.bFriendlyFire ? 1 : 0);
            tBroadcast[0x23] = (byte) (cRoomInfo.bLiveViewing ? 1 : 0);

            BCastRoomLobbySend10(PROTOCOL_MATCHMAKING, PROTOCOL_MM_ROOMSETTING_CHANGE, 0,
                cContext.nClientKey, nChannelID, nRoomID, tBroadcast);

            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, cContext.nClientKey, -1, -1, -1);
        }
        
        private const int MM_ROOMTEAM_CHANGE_RESULT_SIZE_10 = 0x08;

        private static void OnRoomTeamChange(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_ROOMTEAM_CHANGE tRoomTeamChange = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRoomTeamChange) );
            
            var tRoomTeamChangeResult = new PROTO_ROOMTEAM_CHANGE_RESULT();
            
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            short nNewSlotIndex = 0;

            if (cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                tRoomTeamChangeResult.eRoomTeamChange = ROOMTEAMCHANGE.ROOMTEAMCHANGE_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (tRoomTeamChange.nTeamIndex < 0 || tRoomTeamChange.nTeamIndex > 1)
            {
                CServerLog.GetLogger().error(
                    "PROTOCOL_ROOMTEAM_CHANGE::err OVER TeamIndex!! usn : [{0}]-[{1}], room[{2}], nTeamIndex[{3}], newslot[{4}]",
                    cContext.tStatInfo.nUserID, cContext.nClientKey, cContext.tStatInfo.nRoomID, 
                    tRoomTeamChange.nTeamIndex, tRoomTeamChange.nNewSlotIndex);
                tRoomTeamChangeResult.eRoomTeamChange = ROOMTEAMCHANGE.ROOMTEAMCHANGE_FAIL;
                goto SEND_RESULT;
            }
            
            if (tRoomTeamChange.nNewSlotIndex < 0 || tRoomTeamChange.nNewSlotIndex > SF_MAX_USER_IN_ROOM / 2)
            {
                CServerLog.GetLogger().error(
                    "PROTOCOL_ROOMTEAM_CHANGE::err OVER SlotIndex!! usn : [{0}]-[{1}], room[{2}], nTeamIndex[{3}], newslot[{4}]",
                    cContext.tStatInfo.nUserID, cContext.nClientKey, cContext.tStatInfo.nRoomID, 
                    tRoomTeamChange.nTeamIndex, tRoomTeamChange.nNewSlotIndex);
                tRoomTeamChangeResult.eRoomTeamChange = ROOMTEAMCHANGE.ROOMTEAMCHANGE_FAIL;
                goto SEND_RESULT;
            }

            nNewSlotIndex = g_pChannelMgmt.ChangeTeam(cContext, nChannelID, nRoomID, 
                tRoomTeamChange.nTeamIndex, tRoomTeamChange.nNewSlotIndex);
            if (nNewSlotIndex < 0)
            {
                switch (nNewSlotIndex)
                {
                    case -1:
                        tRoomTeamChangeResult.eRoomTeamChange = ROOMTEAMCHANGE.ROOMTEAMCHANGE_FAIL;
                        break;
                    case -2:
                        tRoomTeamChangeResult.eRoomTeamChange = ROOMTEAMCHANGE.ROOMTEAMCHANGE_FULL;
                        break;
                    case -3:
                        tRoomTeamChangeResult.eRoomTeamChange = ROOMTEAMCHANGE.ROOMTEAMCHANGE_UNKNOWNERROR;
                        break;
                }
                
                goto SEND_RESULT;
            }

            tRoomTeamChangeResult.eRoomTeamChange = ROOMTEAMCHANGE.ROOMTEAMCHANGE_SUCCESS;
            tRoomTeamChangeResult.nSlotIndex = nNewSlotIndex;
            tRoomTeamChangeResult.bObserverState = 
                g_pChannelMgmt.GetObserverState(cContext, nChannelID, nRoomID, tRoomTeamChange.nTeamIndex, nNewSlotIndex);

            SEND_RESULT:
            // 1.0 answers ROOMTEAM_CHANGE with a fixed 8-byte frame: the int result,
            // the new slot index at +0x04 and the observer flag at +0x06.
            var tData = new byte[MM_ROOMTEAM_CHANGE_RESULT_SIZE_10];
            WriteRoom10Int32(tData, 0x00, (int) tRoomTeamChangeResult.eRoomTeamChange);
            WriteRoom10Int16(tData, 0x04, tRoomTeamChangeResult.nSlotIndex);
            tData[0x06] = (byte) (tRoomTeamChangeResult.bObserverState ? 1 : 0);

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_ROOMTEAM_CHANGE_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);

            if (tRoomTeamChangeResult.eRoomTeamChange == ROOMTEAMCHANGE.ROOMTEAMCHANGE_SUCCESS)
            {
                if (tRoomTeamChange.nTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_ROOMTEAM_CHANGE] CHANNEL ID : {0}, ROOM ID : {1} / {2} Go To The TEAM_INDEX_BLACK_LIST {3}!!!",
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName, nNewSlotIndex);
                }
                else if (tRoomTeamChange.nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    CServerLog.GetLogger().info(
                        "[PROTOCOL_ROOMTEAM_CHANGE] CHANNEL ID : {0}, ROOM ID : {1} / {2} Go To The TEAM_INDEX_GLOBAL_RISK {3}!!!",
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName, nNewSlotIndex);
                }

                SendChangeTeamIndex10(PROTOCOL_CHANGE_TEAMINDEX, cContext,
                    tRoomTeamChange.nTeamIndex, nNewSlotIndex, tRoomTeamChangeResult.bObserverState);
            }
        }
    }
}