using System;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Commons;
using Commons.Native;
using Network.Packet;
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

using static DBGWMGR.E_GDBGW_DEFS;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler
    {
        protected static void CopyToProtoSlotInfo(ref PROTO_SLOTINFO tProtoSlotInfo, ref SLOTINFO tSlotInfo)
        {
            tProtoSlotInfo.bIsBoss = tSlotInfo.bIsBoss;
            tProtoSlotInfo.bIsBots = tSlotInfo.bIsBots;
            tProtoSlotInfo.bIsObserver = tSlotInfo.bIsObserver;
            tProtoSlotInfo.nTeamIndex = tSlotInfo.nTeamIndex;
            tProtoSlotInfo.bReady = tSlotInfo.bReady;
            tProtoSlotInfo.bPlay = tSlotInfo.bPlay;
#if USE_CFVIP_SYSTEM
            tProtoSlotInfo.bSpecialUser = tSlotInfo.bSpecialUser;
            tProtoSlotInfo.cSpecialUserLevel = tSlotInfo.cSpecialUserLevel;
            tProtoSlotInfo.bGreenCommunityUser = tSlotInfo.bGreenCommunityUser;
#endif
            tProtoSlotInfo.nNameCardIndex1 = tSlotInfo.nNameCardIndex1;
            tProtoSlotInfo.nNameCardIndex2 = tSlotInfo.nNameCardIndex2;
            tProtoSlotInfo.nColorCallNameIndex = tSlotInfo.nColorCallNameIndex;
            tProtoSlotInfo.nColorChattingIndex = tSlotInfo.nColorChattingIndex;
            tProtoSlotInfo.nAchieveCallNameEffectValue = tSlotInfo.nAchieveCallNameEffectValue;
            tProtoSlotInfo.nAchieveNameCardEffectValue = tSlotInfo.nAchieveNameCardEffectValue;
            tProtoSlotInfo.achieveDisplayInfo = tSlotInfo.achieveDisplayInfo;
            tProtoSlotInfo.stMainBadgeInfo = tSlotInfo.stMainBadgeInfo;
            tProtoSlotInfo.dwVVIPItemCount = tSlotInfo.dwVVIPItemCount;
            tProtoSlotInfo.arrVVIPItemInfoIndex = tSlotInfo.arrVVIPItemInfoIndex;
            tProtoSlotInfo.is_globalroom_enter_ = tSlotInfo.is_globalroom_enter_;

            if (tSlotInfo.nClientKey >= 0 && tSlotInfo.nClientKey != 10000)
            {
                var cContext = CMainServer.GetNetworkManager().GetSocketContext(tSlotInfo.nClientKey);
                tProtoSlotInfo.nRankingLevel = cContext.tStatInfo.nLevel;
                tProtoSlotInfo.wFameGrade = FameSystem.GetInstance()
                    .GetFameGrade(cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel);
                tProtoSlotInfo.nNumWin = cContext.tStatInfo.nWin;
                tProtoSlotInfo.nNumLose = cContext.tStatInfo.nLose;
                tProtoSlotInfo.nNumKill = cContext.tStatInfo.nKill;
                tProtoSlotInfo.nNumDeath = cContext.tStatInfo.nDeath;
                tProtoSlotInfo.eUserManners = cContext.tStatInfo.eManners;
                tProtoSlotInfo.nUserID = cContext.tStatInfo.nUserID;
                tProtoSlotInfo.szClanName = cContext.tStatInfo.tClanInfo;
                NativeUtil.strncpy(ref tProtoSlotInfo.szCharacterName, cContext.tStatInfo.szCallName,
                    SF_MAX_CHARACTER_NAME_LENGTH);
                tProtoSlotInfo.aRingData = cContext.tStatInfo.aUserRingData;

                var cMainCharacter = cContext.cInven.GetMainCharacter();
                if (cMainCharacter != null)
                {
                    tProtoSlotInfo.nMainCharacterIndex = cContext.cInven.GetMainCharacter().GetIndex();
                    tProtoSlotInfo.szMainCharacterItemCode = cContext.cInven.GetMainCharacter().GetItemCode();
                }
                
                var cMainWeaponItem = cContext.cInven.GetMainSack().GetWeaponItem(WEAPON_CATEGORY.WC_MAIN, 0);
                if (cMainWeaponItem != null)
                {
                    tProtoSlotInfo.nMainWeaponIndex = cMainWeaponItem.GetIndex();
                }

                tProtoSlotInfo.nDisplayKill = cContext.tStatInfo.nKill;
                tProtoSlotInfo.nDisplayDeath = cContext.tStatInfo.nDeath;
            }
            else
            {
                tProtoSlotInfo.nUserID = -1;
                //tProtoSlotInfo.szCharacterName[0] = 0;
                tProtoSlotInfo.nRankingLevel = 0;
                tProtoSlotInfo.wFameGrade = 0;
                tProtoSlotInfo.nNumWin = 0;
                tProtoSlotInfo.nNumLose = 0;
                tProtoSlotInfo.nNumKill = 0;
                tProtoSlotInfo.nNumDeath = 0;
                tProtoSlotInfo.eUserManners = USERMANNERS.USERMANNERS_DEFAULT;
                //tProtoSlotInfo.szClanName
                /*tProtoSlotInfo.aRingData = new RING_DATA[MAX_RING_COUNT];
                for (var i = 0; i < MAX_RING_COUNT; i++)
                {
                    tProtoSlotInfo.aRingData[i].nnFirst = -1;
                    tProtoSlotInfo.aRingData[i].bFlag = 1;
                    tProtoSlotInfo.aRingData[i].nNew = -1;

                    tProtoSlotInfo.aRingData[i].aBuff = new RING_BUFF_DATA[MAX_RING_BUFF_COUNT];
                    for (var j = 0; j < MAX_RING_BUFF_COUNT; j++)
                    {
                        tProtoSlotInfo.aRingData[i].aBuff[j].nBuffType = -1;
                        tProtoSlotInfo.aRingData[i].aBuff[j].nBuffRarity = -1;
                        tProtoSlotInfo.aRingData[i].aBuff[j].nBuffValue = 0;
                    }
                }*/
            }
        }

        // 1.0 CHANGE_USERLIST is a fixed 0x130-byte frame (original sender 0x4605d0):
        // an int action, a 14-byte boss name, the 0xF0-byte slot record at +0x14 with
        // its slot index at +0x12, the 0x22-byte clan block at +0x104 and the AIMOD
        // team effect count at +0x128. Only ADD fills the slot record; REMOVE writes
        // the leaving player's name into that record's name field (+0x5A = 0x14+0x46)
        // and the new boss name at +0x04, so the 3.0 struct cannot be reused.
        private const int MM_CHANGE_USERLIST_SIZE_10 = 0x130;
        private const int MM_CHANGE_USER_BOSS_NAME_10 = 0x04;
        private const int MM_CHANGE_USER_SLOT_INDEX_10 = 0x12;
        private const int MM_CHANGE_USER_SLOT_10 = 0x14;
        private const int MM_CHANGE_USER_LEAVER_NAME_10 = 0x5A;
        private const int MM_CHANGE_USER_CLAN_10 = 0x104;
        private const int MM_CHANGE_USER_TEAM_EFFECT_10 = 0x128;

        protected static bool SendChangeUserList(CHANGEUSERLIST eChangeUserList, int nClientKey)
        {
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
            if (cContext == null) return false;

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            if (nChannelID < 0 || nRoomID < 0) return false;

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo == null) return false;

            var tData = new byte[MM_CHANGE_USERLIST_SIZE_10];
            WriteRoom10Int32(tData, 0x00, (int) eChangeUserList);

            if (eChangeUserList == CHANGEUSERLIST.CHANGEUSERLIST_ADD)
            {
                for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                {
                    if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == nClientKey)
                    {
                        PackSlotInfo10(tData, MM_CHANGE_USER_SLOT_10,
                            ref cRoomInfo.m_aBlackListPlayers[i]);
                    }
                    else if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                    {
                        PackSlotInfo10(tData, MM_CHANGE_USER_SLOT_10,
                            ref cRoomInfo.m_aGlobalRiskPlayers[i]);
                    }
                    else
                    {
                        continue;
                    }

                    WriteRoom10Int16(tData, MM_CHANGE_USER_SLOT_INDEX_10, (short) i);
                    CChannelMgmt.WriteClanInfo10(tData, MM_CHANGE_USER_CLAN_10, cContext.tStatInfo.tClanInfo);
                    break;
                }
            }
            else if (eChangeUserList == CHANGEUSERLIST.CHANGEUSERLIST_REMOVE)
            {
                WriteRoom10String(tData, MM_CHANGE_USER_LEAVER_NAME_10,
                    SF_MAX_CHARACTER_NAME_LENGTH, cContext.tStatInfo.szCallName);

                for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                {
                    var nBossClientKey = -1;

                    if (cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0 && cRoomInfo.m_aBlackListPlayers[i].bIsBoss)
                        nBossClientKey = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                    else if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0 && cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss)
                        nBossClientKey = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                    else
                        continue;

                    var cBossContext = CMainServer.GetNetworkManager().GetSocketContext(nBossClientKey);
                    if (cBossContext != null)
                        WriteRoom10String(tData, MM_CHANGE_USER_BOSS_NAME_10,
                            SF_MAX_CHARACTER_NAME_LENGTH, cBossContext.tStatInfo.szCallName);
                    break;
                }
            }

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                WriteRoom10Int32(tData, MM_CHANGE_USER_TEAM_EFFECT_10,
                    (int) cRoomInfo.m_dwTeamEffectCount);

            // 1.0 rooms are almost always one lobby client plus a bot, and
            // BCastRoomLobbySend10 skips the sender key, so the subject never got its
            // own CHANGEUSERLIST_ADD / MOVE (no local user entry -> host button never
            // appeared, team switch only moved the bot).  ADD and MOVE now reach the
            // subject too; REMOVE stays exclusive to the remaining members.
            var nBCastClientKey = eChangeUserList == CHANGEUSERLIST.CHANGEUSERLIST_REMOVE
                ? cContext.nClientKey : -1;

            return BCastRoomLobbySend10(PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_USERLIST, 0,
                nBCastClientKey, nChannelID, nRoomID, tData);
        }

        // 1.0 PROTOCOL_ROOM_BOSSCHANGE (79) is what actually switches the room UI to
        // the host menu. CShell 0x0d421e reads a byte team index at +0x00 and a dword
        // slot index at +0x04 (8-byte frame: 3 padding bytes after the team byte; the
        // 3.0 PROTO_ROOM_BOSSCHANGE is Pack=1 and only 5 bytes, so hand-pack it), then
        // calls 0x1125e0(team, slot) which sets that slot's boss byte at entry+0x01 in
        // the matching team table and calls 0x112120 to re-evaluate the menu group
        // (HOSTMENU + ButtonStart when the boss entry is the local player's slot).
        // Neither the 0xFE4 room-enter packet nor CHANGE_USERLIST_ADD triggers that
        // re-evaluation, so a host that never receives this frame stays on NORMALMENU
        // (ready button only) even though its slot already carries bIsBoss = 1.
        private const int MM_ROOM_BOSSCHANGE_SIZE_10 = 8;

        protected static bool SendRoomBossChange10(short nChannelID, short nRoomID)
        {
            byte nTeamIndex = 0;
            var nBossIndex = -1;
            if (g_pChannelMgmt.GetBossIndex(nChannelID, nRoomID, ref nTeamIndex, ref nBossIndex) < 0 ||
                nBossIndex < 0)
            {
                CServerLog.GetLogger().info(
                    "[ROOM_BOSSCHANGE] no boss, ch={0}, room={1}", nChannelID, nRoomID);
                return false;
            }

            var tData = new byte[MM_ROOM_BOSSCHANGE_SIZE_10];
            tData[0x00] = nTeamIndex;
            WriteRoom10Int32(tData, 0x04, nBossIndex);

            CServerLog.GetLogger().info(
                "[ROOM_BOSSCHANGE] ch={0} room={1} team={2} slot={3}", nChannelID, nRoomID, nTeamIndex, nBossIndex);

            return BCastRoomLobbySend10(PROTOCOL_MATCHMAKING, PROTOCOL_ROOM_BOSSCHANGE, 0,
                -1, nChannelID, nRoomID, tData);
        }

        public static void SendChangeBotsData(
            CHANGEBOTSDATA eBotsData, short nTeamIndex, short nSlotIndex,
            CMMUserContext cContext)
        {
            var tProtoChangeBotsData = new PROTO_CHANGE_BOTSDATA();
            tProtoChangeBotsData.eBotsData = eBotsData;
            tProtoChangeBotsData.nTeamIndex = nTeamIndex;
            tProtoChangeBotsData.nSlotIndex = nSlotIndex;

            CMainServer.GetNetworkManager().BCastRoomLobbySend(-1,
                cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_BOTSDATA, 0,
                tProtoChangeBotsData);
        }
        
        // 1.0 CHANGE_CHANNELROOM_LIST is 0xcc bytes: an int action, the same 0xc4-byte
        // room record MM_ROOMLIST uses at +0x04, and the number of free room slots at
        // +0xc8. The 3.0 struct has neither the trailing count nor the 1.0 field order,
        // so the frame is packed by hand (original sender 0x45fd90, packer 0x4c0440).
        private const int MM_CHANGE_CHANNELROOM_LIST_SIZE_10 = 0xCC;
        private const int MM_CHANGE_ROOM_ENTRY_10 = 0x04;
        private const int MM_CHANGE_ROOM_MAP_TYPE_10 = MM_CHANGE_ROOM_ENTRY_10 + 0x16;
        private const int MM_CHANGE_ROOM_FREE_COUNT_10 = 0xC8;

        // 1.0 CHANGE_CHANNELUSER_LIST is 0x58 bytes: an int action plus the 0x54-byte
        // channel user record at +0x04.
        private const int MM_CHANGE_USER_ENTRY_10 = 0x04;

        public static void SendChangeChannelRoomList(CHANNELROOM eChannelRoom, 
            int nClientKey, short _nChannelID, short _nRoomID, int _nClanID)
        {
            short nChannelID;
            short nRoomID;
            
            if (nClientKey == -1)
            {
                nChannelID = _nChannelID;
                nRoomID = _nRoomID;

                if (nChannelID < 0)
                    return;
                if (nRoomID < 0)
                    return;
            }
            else
            {
                var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
                if (cContext == null) return;
                nChannelID = cContext.tStatInfo.nChannelID;
                nRoomID = cContext.tStatInfo.nRoomID;
                if (nChannelID < 0) return;
                if (nRoomID < 0) return;
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo == null) return;

            if (cRoomInfo.bRoomNoEnter &&
                cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING_P_ENTER)
                return;

            var tData = new byte[MM_CHANGE_CHANNELROOM_LIST_SIZE_10];
            WriteChangeRoomInt32(tData, 0x00, (int) eChannelRoom);

            switch (eChannelRoom)
            {
                case CHANNELROOM.CHANNELROOM_ADD:
                    g_pChannelMgmt.CopyRoomEntry10(nChannelID, nRoomID, tData, MM_CHANGE_ROOM_ENTRY_10);
                    break;
                case CHANNELROOM.CHANNELROOM_CHANGE:
                    g_pChannelMgmt.CopyRoomEntry10(nChannelID, nRoomID, tData, MM_CHANGE_ROOM_ENTRY_10);
                    // A change reports the map the room is actually on, which the
                    // original takes from the slot's real-map field.
                    WriteChangeRoomInt16(tData, MM_CHANGE_ROOM_MAP_TYPE_10, cRoomInfo.nRealMapType);
                    if (cRoomInfo.nRoomUser == 0)
                    {
                        WriteChangeRoomInt32(tData, 0x00, (int) CHANNELROOM.CHANNELROOM_REMOVE);
                        WriteChangeRoomInt16(tData, MM_CHANGE_ROOM_ENTRY_10, nRoomID);
                    }
                    break;
                case CHANNELROOM.CHANNELROOM_REMOVE:
                    WriteChangeRoomInt16(tData, MM_CHANGE_ROOM_ENTRY_10, nRoomID);
                    break;
            }

            WriteChangeRoomInt16(tData, MM_CHANGE_ROOM_FREE_COUNT_10,
                (short) (MM_CHANNEL_MAX_ROOM - g_pChannelMgmt.GetChannelRoomCount(nChannelID)));

#if DEBUG
            CServerLog.GetLogger().packet(
                "[MM_CHANGE_CHANNELROOM_LIST] room = {0}, action = {1}, free = {2}",
                nRoomID, BitConverter.ToInt32(tData, 0), BitConverter.ToInt16(tData, MM_CHANGE_ROOM_FREE_COUNT_10));
#endif

            BCastChannelLobbySend10(PROTOCOL_MATCHMAKING, PROTOCOL_MM_CHANGE_CHANNELROOM_LIST,
                nChannelID, tData);
        }

        // The original broadcasts to every member waiting in the channel lobby, the
        // sender included; the client key its callers pass is never used to filter.
        private static void BCastChannelLobbySend10(int nFirstClass, int nSecondClass,
            short nChannelID, byte[] tData)
        {
            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass((byte) nFirstClass);
            cPacketWriter.SetSecondClass((byte) nSecondClass);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);

            for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
            {
                var cContext = g_pChannelMgmt.GetClientSocketContext(nChannelID, i);
                if (cContext == null || cContext.tStatInfo.iUserInChannelLobby != 2) continue;

                CServer.SendMessage(cContext, cPacketWriter);
            }
        }

        // The original room-lobby broadcaster (0x4e4270) walks the room's 16 slots,
        // skips the subject, the empty slots and the game-server key 10000, and only
        // sends to members still standing in the room lobby.
        protected static bool BCastRoomLobbySend10(int nFirstClass, int nSecondClass, int nThirdClass,
            int nSenderClientKey, short nChannelID, short nRoomID, byte[] tData)
        {
            if (nChannelID < 0 || nRoomID < 0) return false;

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass((byte) nFirstClass);
            cPacketWriter.SetSecondClass((byte) nSecondClass);
            cPacketWriter.SetThirdClass((byte) nThirdClass);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);

            var nSent = 0;
            for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
            {
                var nClientKeyInRoom = g_pChannelMgmt.GetClientKeyInRoom(nChannelID, nRoomID, i);
                if (nClientKeyInRoom == -1 || nClientKeyInRoom == 10000 ||
                    nClientKeyInRoom == nSenderClientKey) continue;

                var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                if (cContext == null || cContext.tStatInfo.iUserInChannelLobby != 3) continue;

                CServer.SendMessage(cContext, cPacketWriter);
                nSent++;
            }

#if DEBUG
            if (nSecondClass == PROTOCOL_CHANGE_USERLIST || nSecondClass == PROTOCOL_CHANGE_TEAMINDEX ||
                nSecondClass == PROTOCOL_CHANGE_READY || nSecondClass == PROTOCOL_CHANGE_BOTSDATA)
            {
                CServerLog.GetLogger().info(
                    "[BCAST10] second={0} sender={1} ch={2} room={3} len={4} sent={5}",
                    nSecondClass, nSenderClientKey, nChannelID, nRoomID, tData.Length, nSent);
            }
#endif
            return true;
        }

        private static void WriteChangeRoomInt32(byte[] buff, int offset, int value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 4);
        }

        private static void WriteChangeRoomInt16(byte[] buff, int offset, short value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 2);
        }

        protected static void SendChangeChannelUserList(CHANNELUSER eChannelUser, CMMUserContext cContext)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            if (nChannelID < 0) return;

            var tData = new byte[CChannelMgmt.CHANNEL_USER_CHANGE_10_SIZE];
            WriteChangeRoomInt32(tData, 0x00, (int) eChannelUser);
            CChannelMgmt.PackChannelUserChange10(tData, MM_CHANGE_USER_ENTRY_10, cContext);

#if DEBUG
            CServerLog.GetLogger().packet(
                "[CHANGE_CHANNELUSER_LIST] user = {0}, action = {1}",
                cContext.tStatInfo.szCallName, BitConverter.ToInt32(tData, 0));
#endif

            if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                BCastChannelLobbySend10(PROTOCOL_CLANMATCHMAKING, PROTOCOL_CMM_CHANGE_CHANNELUSER_LIST,
                    nChannelID, tData);
            }
            else
            {
                BCastChannelLobbySend10(PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_CHANNELUSER_LIST,
                    nChannelID, tData);
            }
        }

        public static void SendChangeChannelRoomList(CHANNELROOM eChannelRoom, int nClientKey, short _nChannelID, short _nRoomID)
        {
            SendChangeChannelRoomList(eChannelRoom, nClientKey, _nChannelID, _nRoomID, -1);
        }
        
        // 1.0 CHANGE_READY (87) is a 14-byte frame (sender 0x460a10): the 13-byte name
        // plus the ready flag in the last byte, which is why the original's strcpy of a
        // 14-byte name field is immediately overwritten by that flag.
        private const int MM_CHANGE_READY_SIZE_10 = 0x0E;

        public static void BroadcastChangeReady(CMMUserContext cContext, bool bReady)
        {
            var tData = new byte[MM_CHANGE_READY_SIZE_10];
            WriteRoom10String(tData, 0x00, SF_MAX_CHARACTER_NAME_LENGTH, cContext.tStatInfo.szCallName);
            tData[0x0D] = (byte) (bReady ? 1 : 0);

            // Include the subject: in a 1.0 room it is the only client that would
            // ever need its own ready flag mirrored back into the slot list.
            BCastRoomLobbySend10(PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_READY, 0,
                -1, cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, tData);
        }
        
        public static void BroadcastChangePlay(CMMUserContext cContext, bool bPlay)
        {
            var tChangePlay = new PROTO_CHANGE_PLAY();
            NativeUtil.strncpy(ref tChangePlay.aszCharacterName, cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            tChangePlay.bPlay = bPlay;
            
            CMainServer.GetNetworkManager().BCastRoomLobbySend(
                cContext.nClientKey, cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_READY, 0,
                tChangePlay);
        }

        // The 0xF0-byte slot record the original marshals with 0x4751c0, shared by
        // MM_ROOMENTER, CHANGE_USERLIST and the room player list frames.
        protected const int MM_SLOTINFO_10_SIZE = 0xF0;

        // The room record inside an MM_ROOMENTER or QUICKJOIN reply starts at +0x04,
        // followed by the 8+8 team slot arrays.
        protected const int MM_ROOMENTER_ROOM_10 = 0x04;
        // Original packer (cf_gamesrv.exe 0x4c7818..0x4c7960):
        //   [ebp-0x211ec] = &record, where record = buffer + 0x04 (the result dword
        //   at buffer+0x00 is skipped by that pointer, NOT by the packer argument).
        //   slot A = record + i*0xF0 + 0x20  -> wire 0x04 + 0x20 + i*0xF0 = 0x24 + i*0xF0
        //   slot B = record + i*0xF0 + 0x7A0 -> wire 0x04 + 0x7A0 + i*0xF0 = 0x7A4 + i*0xF0
        // PackRoomEnter10 already carries that +0x04 in `p` (MM_ROOMENTER_ROOM_10),
        // so the offsets added to `p` are the raw record-relative displacements
        // 0x20 / 0x7A0. Adding another 4 here shifted the whole slot area by +4 and
        // made every slot field (USN/name/flags) land on the wrong bytes.
        protected const int MM_ROOMENTER_TEAM_A_10 = 0x20;
        protected const int MM_ROOMENTER_TEAM_B_10 = 0x7A0;

        protected static void PackSlotInfo10(byte[] buff, int offset, ref SLOTINFO tSlotInfo)
        {
            buff[offset + 0x00] = (byte) (tSlotInfo.bIsBoss ? 1 : 0);
            buff[offset + 0x01] = (byte) (tSlotInfo.bIsBots ? 1 : 0);
            buff[offset + 0x02] = (byte) (tSlotInfo.bIsObserver ? 1 : 0);
            WriteRoom10Int16(buff, offset + 0x04, tSlotInfo.nTeamIndex);
            buff[offset + 0x06] = (byte) (tSlotInfo.bReady ? 1 : 0);
            buff[offset + 0x07] = (byte) (tSlotInfo.bPlay ? 1 : 0);
            WriteRoom10Int32(buff, offset + 0x54, tSlotInfo.nNameCardIndex1);
            WriteRoom10Int32(buff, offset + 0x58, tSlotInfo.nNameCardIndex2);
            WriteRoom10Int32(buff, offset + 0x5C, tSlotInfo.stMainBadgeInfo.nMainBadgeKind);
            WriteRoom10Int32(buff, offset + 0x60, tSlotInfo.stMainBadgeInfo.nMainBadgeLevel);
            buff[offset + 0x64] = tSlotInfo.nColorChattingIndex;
            buff[offset + 0x65] = tSlotInfo.nColorCallNameIndex;
            WriteRoom10Int32(buff, offset + 0x6C, (int) tSlotInfo.dwVVIPItemCount);

            var cSlotContext = tSlotInfo.nClientKey >= 0 && tSlotInfo.nClientKey != 10000
                ? CMainServer.GetNetworkManager().GetSocketContext(tSlotInfo.nClientKey)
                : null;

            // A free slot, or one whose socket is already gone, is reported the way the
            // original does it: user id -1, default manners, no name and no clan.
            if (cSlotContext == null)
            {
                WriteRoom10Int32(buff, offset + 0x1C, (int) USERMANNERS.USERMANNERS_DEFAULT);
                WriteRoom10Int32(buff, offset + 0x20, -1);
                return;
            }

            var tStat = cSlotContext.tStatInfo;
            WriteRoom10Int32(buff, offset + 0x08, tStat.nLevel);
            WriteRoom10Int32(buff, offset + 0x0C, tStat.nKill);
            WriteRoom10Int32(buff, offset + 0x10, tStat.nDeath);
            WriteRoom10Int32(buff, offset + 0x14, tStat.nWin);
            WriteRoom10Int32(buff, offset + 0x18, tStat.nLose);
            WriteRoom10Int32(buff, offset + 0x1C, (int) tStat.eManners);
            WriteRoom10Int32(buff, offset + 0x20, (int) tStat.nUserID);
            CChannelMgmt.WriteClanInfo10(buff, offset + 0x24, tStat.tClanInfo);
            WriteRoom10String(buff, offset + 0x46, SF_MAX_CHARACTER_NAME_LENGTH, tStat.szCallName);

            // offset + 0x70 holds the 0x80-byte cosmetics block the original copies out
            // of the owner's inventory; zero means the default character and weapon.
        }

        protected static void WriteRoom10Int32(byte[] buff, int offset, int value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 4);
        }

        protected static void WriteRoom10Int16(byte[] buff, int offset, short value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 2);
        }

        protected static void WriteRoom10Single(byte[] buff, int offset, float value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 4);
        }

        protected static void WriteRoom10String(byte[] buff, int offset, int size, string value)
        {
            if (string.IsNullOrEmpty(value)) return;

            var aBytes = Global.Encoding.GetBytes(value);
            Array.Copy(aBytes, 0, buff, offset, Math.Min(aBytes.Length, size - 1));
        }

        protected static string ReadRoom10String(byte[] buff, int offset, int size)
        {
            var nLength = 0;
            while (nLength < size - 1 && buff[offset + nLength] != 0) nLength++;

            return Global.Encoding.GetString(buff, offset, nLength);
        }
    }
}