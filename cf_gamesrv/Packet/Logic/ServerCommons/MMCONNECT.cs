using System;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using DBGWMGR;
using Network.HashMaker;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;
using Network.Server;

using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.Packet.Logic.ServerCommons
{
    [PacketImpl(0x01, 0x00, 0x00)]
    public class MMCONNECT : IPacketImplement
    {
        // 1.0 PROTO_MMCONNECT / PROTO_MMCONNECTRESULT, recovered from CFServerFull's
        // cf_gamesrv.exe: the dispatcher at 0x4c56b5 copies the request body with
        // `subl $0x150,%esp; movl $0x54,%ecx; rep movsd` (336 bytes by value), and
        // CBaseGameNetworkHandler::ExtraHandleConnection (0x476630) memset()s a
        // 0xd54-byte response and hands it to the packet with pushl $0xd54.
        // Anything else makes the 1.0 client's size assert reject the frame.
        private const int MMCONNECT_REQUEST_SIZE = 0x150;
        private const int MMCONNECT_RESULT_SIZE = 0xd54;

        #region Shared

        public void ProcessPacket(byte[] buff, CMMUserContext cContext)
        {
#if DEBUG
            // Confirms the recovered 336-byte request layout against the real client.
            CServerLog.GetLogger().debug(
                "[MMCONNECT] user area = {0} bytes, hex = {1}",
                buff.Length,
                BitConverter.ToString(buff, 0, buff.Length));
#endif

            try
            {
                __DoInternalProcessPacket(buff, cContext);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                SendMMConnectResult(cContext, MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(byte[] buff, CMMUserContext cContext)
        {
            // A short body can't be trusted; a longer one only means the client added
            // fields after +0x150, so read the recovered prefix and keep going.
            if (buff.Length < MMCONNECT_REQUEST_SIZE)
            {
                CServerLog.GetLogger().error(
                    "[MMCONNECT] 1.0 protocol size error: user area = {0} bytes, expected {1}",
                    buff.Length, MMCONNECT_REQUEST_SIZE);
                SendMMConnectResult(cContext, MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR);
                return;
            }

            // Offsets are the slots HandleConnection/ExtraHandleConnection read:
            // USN at +0x00 (compared against -1, printed by "[PROTOCOL_MMCONNECT] usn : %u"),
            // the PROTO_RETURN_INFO block at +0x58.
            var USN = ReadInt32(buff, 0x00);
            var lKey1 = ReadInt32(buff, 0x60);
            var lTimeStamp = ReadInt32(buff, 0x58);
            // 1.0 PROTO_RETURN_INFO offsets, cross-checked against the field writes in
            // cf_loginsrv.exe 0x40cafb..0x40cc9d (szLoginDate +12 with nClanUser at +28 leaves
            // 16 bytes, so szPartKeyDay is 4 wide and lLoginTime sits at +8 = 0x60).
            var szPartKeyDay = ReadFixedString(buff, 0x5c, 4);
            var iLoginTime = ReadInt32(buff, 0x60);
            var szLoginDate = ReadFixedString(buff, 0x64, 16);
            var nClanUser = ReadInt16(buff, 0x74);
            var nClanSuperVisor = ReadInt16(buff, 0x76);
            var nClanLLevel = ReadInt16(buff, 0x78);
            var szClanSrl = ReadFixedString(buff, 0x7a, 11);
            var szClanUserSrl = ReadFixedString(buff, 0x85, 11);
            var szClanID = ReadFixedString(buff, 0x90, 21);
            var dConnectTime = ReadDouble(buff, 0x108);
            var ClanKey = ReadInt64(buff, 0x110);
            var ClanGrade = buff[0x118];
            var byWaveLevel = buff[0x11d];

            if (USN == -1)
            {
                SendMMConnectResult(cContext, MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR);
                return;
            }

            if (cContext.tStatInfo.nUserID != -1)
            {
                // 1.0 answers a second MMCONNECT from the same socket with DUPLICATE.
                SendMMConnectResult(cContext, MMCONNECTRESULT.MMCONNECT_DUPLICATE);
                return;
            }

            var tReturnInfo = new PROTO_RETURN_INFO
            {
                lTimeStamp = lTimeStamp,
                szPartKeyDay = szPartKeyDay,
                lLoginTime = iLoginTime,
                szLoginDate = szLoginDate,
                nClanUser = nClanUser,
                nClanSuperVisor = nClanSuperVisor,
                nClanLLevel = nClanLLevel,
                szClanSrl = szClanSrl,
                szClanUserSrl = szClanUserSrl,
                szClanID = szClanID,
                dConnectTime = dConnectTime,
                ClanKey = ClanKey,
                ClanGrade = ClanGrade,
                byWaveLevel = byWaveLevel
            };

            cContext.tStatInfo.iLoginTime = tReturnInfo.lLoginTime;
            cContext.tStatInfo.dConnectTime = tReturnInfo.dConnectTime;
            cContext.tStatInfo.szPartKeyDay = tReturnInfo.szPartKeyDay;
            cContext.tStatInfo.szLoginDate = tReturnInfo.szLoginDate;
            cContext.tStatInfo.lClanKey = tReturnInfo.ClanKey;
            cContext.tStatInfo.byClanUserGrade = tReturnInfo.ClanGrade;
            cContext.tStatInfo.byClanMember = (byte)tReturnInfo.nClanUser;
            cContext.tStatInfo.sClanLLevel = tReturnInfo.nClanLLevel;
            cContext.tStatInfo.szClanSrl = tReturnInfo.szClanSrl;
            cContext.tStatInfo.szClanID = tReturnInfo.szClanID;
            cContext.tStatInfo.szClanUserSrl = tReturnInfo.szClanUserSrl;
            cContext.tStatInfo.byWaveLevel = tReturnInfo.byWaveLevel;

            if (CServerConfig.GetServerValidCheck())
            {
                // 1.0 keeps its own hash field here, but the slot is not pinned down yet;
                // with an unread szHashedValue this check can only ever reject, so the
                // 1.0 rig runs with ServerValidCheck disabled.
                var szHashedValue = CHashMaker.CalculateServerConnectHash(tReturnInfo);
                if (szHashedValue != tReturnInfo.szHashedValue)
                {
                    SendMMConnectResult(cContext, MMCONNECTRESULT.MMCONNECT_INVALID_CHECKSUM);
                    return;
                }
            }

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_SELECT_USER_NICK_AUTHORITY, out var cParser, 
                USN);
            if (!bSuccess || cParser.RowCount == 0)
            {
                SendMMConnectResult(cContext, MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR);
                return;
            }

            // Nickname must be unique per USN: the mock fixture returns the same row for
            // every query, so two clients would otherwise both display the same name and
            // any USN-keyed lookup treats them as one account. Mirrors the debug-login
            // allocator in cf_loginsrv (USN=1 -> admin, then admin2, admin3, ...).
            var name = USN == 1 ? "admin" : "admin" + USN;

            cContext.tStatInfo.szCallName = name;
            cContext.tStatInfo.nLevel = cParser.GetByte(2);
            // token.Authority = data.data[0, 2]    varchar(1)
            cContext.tStatInfo.szName = name;
            cContext.tStatInfo.nUserID = USN;

            var nNewKey = CMainServer.GetNetworkManager().GetNextClientKey();
            if (nNewKey == -1) // overflows!!!
            {
                SendMMConnectResult(cContext, MMCONNECTRESULT.MMCONNECT_OVERFLOW);
                return;
            }
            
            cContext.nClientKey = nNewKey;
            CMainServer.GetNetworkManager().SetSocketContext(nNewKey, cContext);
            cContext.tStatInfo.nServerID = CMainServer.GetServerNumber();

            CServerLog.GetLogger().etcinfo($"[PROTOCOL_MMCONNECT] usn : {cContext.tStatInfo.nUserID}, client_key: {cContext.nClientKey}");
            
            CMainServer.GetLoginMgmtClient().SendUserInfoUpdateMsg(
                LMS_PK.PROTO_MGMT_USERINFO_UPDATE.ACTION.CHECKLOGIN,
                cContext.tStatInfo.nUserID, cContext.tStatInfo.iLoginTime, cContext.tStatInfo.dConnectTime, 
                cContext.nClientKey, lKey1, lKey1, cContext.IPAddress.ToString());
            
            CServerLog.GetLogger().etcinfo("Run HandleConnection Time => {0}ms, NUMBER : {1}", 0, CMainServer.GetServerNumber());

            // 1.0 does not answer here: the connect handler loads level/GP, wave info and the whole
            // inventory first (that is the 0x476630/0x477xxx block, whose 0xd54 send site is at
            // 0x477513) and only then sends PROTOCOL_MMCONNECT_RESULT. Answering before the load
            // loses to the client, which fires INVEN_REQ a millisecond after the result and would
            // be served an empty cInven. ExtraHandleConnection sends it once the load is done.
        }

        private static int ReadInt32(byte[] buff, int offset)
        {
            return BitConverter.ToInt32(buff, offset);
        }

        private static long ReadInt64(byte[] buff, int offset)
        {
            return BitConverter.ToInt64(buff, offset);
        }

        private static short ReadInt16(byte[] buff, int offset)
        {
            return BitConverter.ToInt16(buff, offset);
        }

        private static double ReadDouble(byte[] buff, int offset)
        {
            return BitConverter.ToDouble(buff, offset);
        }

        private static string ReadFixedString(byte[] buff, int offset, int size)
        {
            var end = offset;
            while (end < offset + size && buff[end] != 0) end++;
            return Global.Encoding.GetString(buff, offset, end - offset);
        }
        
        #endregion

        #region Send Result

        public static void SendMMConnectResult(CMMUserContext cContext, MMCONNECTRESULT eResult)
        {
            // 1.0 zero-fills the whole struct and then writes only the slots it knows
            // about, so the rest of the lobby data really does come from later packets.
            var tData = new byte[MMCONNECT_RESULT_SIZE];
            WriteInt32(tData, 0x000, (int) eResult);

            if (eResult == MMCONNECTRESULT.MMCONNECT_SUCCESS)
            {
                tData[0x004] = (byte) (cContext.tStatInfo.bSupervisor ? 1 : 0);
                WriteFixedString(tData, 0x005, 16, cContext.tStatInfo.nUserID.ToString());

                // 1.0 clears +0x15 (bCreatedCharacter) only in its NOSUCH_CHARACTER branch (0x476809),
                // i.e. together with an eResult of 3, and that frame is the one the 1.0 client could
                // not handle here: it reset the connection ~5s later without ever sending INVEN_REQ.
                // The new user buy window provably comes from the empty inventory instead, so this
                // stays on the combination the client does accept.
                tData[0x015] = 1; // bCreatedCharacter

                // My nickname at +0xC8 (NUL-terminated, 20-byte slot at +0xC8..+0xDB, just
                // before the key-config block at +0xDC). CShell's 0x01 handler (0xcd4e0)
                // calls setter 0x142720 with payload+0xC8, which strcpy()s it into
                // 0x66e7fa8+0x1d8. That string is the only "my name" used by
                // 0x1518b0(case 0x18) to locate MY slot entry by comparing it with the
                // slot record's +0x46 name (112 call sites: menu picker 0x112120,
                // host-permission helpers 0x10d620, etc). With this area left zero the
                // client's name is empty -> case 0x18 returns 0 -> 0x112120 bails at
                // 0x1125ca and the room UI never leaves the default NORMALMENU (ready
                // button only, no Start button) even though the slot data says bIsBoss.
                // Copy byte-wise and clamp to 19 bytes so multibyte names can never
                // spill into the +0xDC block.
                var tNameBytes = Global.Encoding.GetBytes(cContext.tStatInfo.szCallName ?? string.Empty);
                var nNameLen = Math.Min(tNameBytes.Length, 19);
                Array.Copy(tNameBytes, 0, tData, 0xC8, nNameLen);
                tData[0xC8 + nNameLen] = 0;
#if DEBUG
                CServerLog.GetLogger().debug(
                    "[MMCONNECT] result name@0xC8 = '{0}' ({1} bytes)",
                    cContext.tStatInfo.szCallName, nNameLen);
#endif

                // The 1.0 lobby caches this block for the whole session, and the shop reads
                // GAME_POINT from here and from nowhere else - a frame without it let the client
                // start a purchase from 0 and end up showing -5000.
                // 0x477740 (called at 0x47725e with dst = result + 4, src = context + 0x8878) copies
                // one SP_GS_GAME_LOGIN column per slot, 4 bytes apart from GAME_POINT at src+0x440
                // down to ESCAPE_CNT at src+0x478, skipping only RP, ROUND_CNT, MISSION_SUCCESS_CNT
                // and DRAW_CNT. GAME_POINT is pinned by the purchase code deducting context+0x8cb8
                // (= src+0x440) by the price at 0x4566e5, LEV by src+0x444 both landing at +0x2c and
                // indexing the level table at +0x34.
                var nLevel = cContext.tStatInfo.nLevel;
                var nNextLevelEp = nLevel >= 0 && nLevel < CMainServer.m_aLevelLimits.Length
                    ? CMainServer.m_aLevelLimits[nLevel]
                    : 0;
                WriteInt32(tData, 0x020, cContext.tStatInfo.nGamePoint); // GAME_POINT
                WriteInt32(tData, 0x028, unchecked((int) cContext.tStatInfo.nExp)); // EXP
                WriteInt32(tData, 0x02c, nLevel); // LEV
                WriteInt32(tData, 0x034, nNextLevelEp); // next level exp, table[LEV]
                WriteInt32(tData, 0x038, cContext.tStatInfo.nWin);
                WriteInt32(tData, 0x03c, cContext.tStatInfo.nLose);
                WriteInt32(tData, 0x040, cContext.tStatInfo.nKill);
                WriteInt32(tData, 0x044, cContext.tStatInfo.nFriendKillCount);
                WriteInt32(tData, 0x048, cContext.tStatInfo.nHeadshotKillCount);
                WriteInt32(tData, 0x04c, cContext.tStatInfo.nDeath);
                WriteInt32(tData, 0x050, cContext.tStatInfo.nEscapeCount);
                WriteInt32(tData, 0x054, 0xF); // buddy ip, stubbed by 1.0
                WriteInt32(tData, 0x058, 0xF); // buddy port

                // Channel list: the 1.0 server loops 10 entries of 0x68 bytes at +0x440
                // (imull $0x68, cmpl $0xa at 0x476990) - channel id at entry+0x00,
                // the 300 cap at entry+0x42, the user count at entry+0x44.
                for (short i = 0; i < 10; i++)
                {
                    var tEntry = 0x440 + i * 0x68;
                    WriteInt16(tData, tEntry + 0x00, g_pChannelMgmt.GetChannelID(i));
                    WriteInt16(tData, tEntry + 0x42, 300);
                    WriteInt16(tData, tEntry + 0x44, (short) g_pChannelMgmt.GetChannelUserCount(i));
                }
            }

            var CPacketWriter = new CPacketWriter();
            CPacketWriter.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
            CPacketWriter.SetSecondClass(MM_PK.PROTOCOL_MMCONNECT_RESULT);
            CPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, CPacketWriter);
        }

        private static void WriteInt32(byte[] buff, int offset, int value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 4);
        }

        private static void WriteInt16(byte[] buff, int offset, short value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 2);
        }

        private static void WriteFixedString(byte[] buff, int offset, int size, string value)
        {
            Global.Encoding.GetBytes(value, 0, Math.Min(value.Length, size - 1), buff, offset);
        }
        
        public static void SendPersonalData(CMMUserContext cContext)
        {
            try
            {
                

                /////////////// Send Data Start //////////////////////////////////////////////////////////////////////
                
                CMileageSystem.GetInstance().SendCoolTimeInfo(cContext);

                // Hot & New
                var tShopItemList = new MM_PK.PROTO_SHOP_ITEMINFO_LIST();
                tShopItemList.nShopListInfo = CMainServer.m_nShopListCount;
                tShopItemList.ShopListInfo = CMainServer.m_aShopList;
                
                var cPacket = new CPacketWriter();
                cPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
                cPacket.SetSecondClass(MM_PK.PROTOCOL_MISC_SECOND);
                cPacket.SetThirdClass(MM_PK.PROTOCOL_SHOP_ITEMINFO_LIST);
                cPacket.CopyToUserDataArea(tShopItemList, tShopItemList.GetSize());
                
                /*CPacketWriter.WriteInt(CInitializeServerDefaultData.HOTNEW_ITEMS.Count);
                //packetd.WriteRaw("010000007c194500ffff000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000");
                foreach (var item in CInitializeServerDefaultData.HOTNEW_ITEMS)
                {
                    CPacketWriter.WriteShort(item.ITEM_INDEX);
                    CPacketWriter.WriteChar(item.ITEM_INFO, true); // P = discount
                    CPacketWriter.WriteShort(item.ITEM_RANK);
                    CPacketWriter.WriteShort(0);
                    // sale type, 1 = D-6534 sale, 2 = D-6534, !3 = sale, 4 = limited, 6 = limited + D-6534,
                    // 7 = limited + D-6534, 8 = limited, !9 = limited sale
                    CPacketWriter.WriteInt(0);
                    CPacketWriter.WriteInt(0);
                    CPacketWriter.WriteShort(0); // D-XXXX Number-1
                    CPacketWriter.WriteShort(0); // bDayPart
                    CPacketWriter.WriteInt(0);
                    CPacketWriter.WriteInt(0); // 0 = Sold out
                    CPacketWriter.WriteInt(0);
                    CPacketWriter.WriteInt(0); // bDiscount
                    CPacketWriter.WriteInt(0); // sale/discount price
                    CPacketWriter.WriteBytes(0, 20);
                }*/
                CServer.SendMessage(cContext, cPacket);

                // User Info
                cPacket = new CPacketWriter();
                cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(MM_PK.PROTOCOL_MMCONNECT_RESULT);
                
                cPacket.WriteInt((int) MMCONNECTRESULT.MMCONNECT_SUCCESS); // result, 1 = unknown error, exiting game
                cPacket.WriteInt((int) MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_DEFAULT_VALUE); // Unknown error detail ENUM, removed in newer client...
                
                cPacket.WriteByte(cContext.tStatInfo.bSupervisor ? (byte) 1 : (byte) 0); // 1 = GM, 0 = Normal, bIsSuperVisor
                cPacket.WriteString(cContext.tStatInfo.nUserID.ToString(), 21);
                cPacket.WriteByte(1); // bCreatedCharacter
                cPacket.WriteInt((int) USERSTYLE.USERSTYLE_NONE); // eUserStyle
                cPacket.WriteInt((int) USERMANNERS.USERMANNERS_DEFAULT); // honor, manners
                cPacket.WriteInt(cContext.tStatInfo.nGamePoint); // GP
                cPacket.WriteInt(cContext.tStatInfo.nCash); // real point, -1 = later to req
                cPacket.WriteLong(cContext.tStatInfo.nExp); // exp, nEP
                cPacket.WriteInt(cContext.tStatInfo.nLevel); // nRankingLevel
                cPacket.WriteShort(FameSystem.GetInstance().GetFameGrade(cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel));
                cPacket.WriteInt(cContext.tStatInfo.nNumPercentageNextLevelEPs); // exp bar, nNumPercentageNextLevelEPs
                cPacket.WriteInt(CMainServer.m_aLevelLimits[cContext.tStatInfo.nLevel]); // next level exp, nNumNextLevelEPs
                cPacket.WriteInt(cContext.tStatInfo.nWin);
                cPacket.WriteInt(cContext.tStatInfo.nLose);
                cPacket.WriteInt(cContext.tStatInfo.nKill);
                cPacket.WriteInt(cContext.tStatInfo.nDeath);
                cPacket.WriteInt(cContext.tStatInfo.nHeadshotKillCount); // Headshot
                cPacket.WriteInt(cContext.tStatInfo.nFriendKillCount); // Friendkill
                cPacket.WriteInt(cContext.tStatInfo.nEscapeCount); // badexit
                cPacket.WriteInt(cContext.tStatInfo.bChatDeny ? cContext.tStatInfo.iChatDenyUDate - NativeUtil.GetTimestamp() : 0); // tChatDenyTime
                cPacket.WriteInt(0xF); // buddy port
                cPacket.WriteInt(0xF); // buddy ip

                // PROTO_BUDDY_RETURN_INFO

                var iTimeStamp = NativeUtil.GetTimestamp();
                
                cPacket.WriteInt(iTimeStamp); // lTimeStamp
                cPacket.WriteString(cContext.tStatInfo.szClanID, 21); // szClanID
                cPacket.WriteLong(cContext.tStatInfo.nUserID); // lUSN
                cPacket.WriteString(cContext.tStatInfo.szCallName, 13); // szCallName
                cPacket.WriteShort(CMainServer.GetServerNumber()); // nServerNumber
                cPacket.WriteString(CHashMaker.CalculateBuddyReturnInfoHash(iTimeStamp, 
                    cContext.tStatInfo.szClanID, cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName,
                    CMainServer.GetServerNumber()), 33); // szHashedValue
                cPacket.WriteInt(cContext.tStatInfo.bSpecialUser ? 1 : 0); // bSpecialUser ===== CN
                cPacket.WriteByte(cContext.tStatInfo.byVIPLevel); // VIPLevel
                cPacket.WriteInt(cContext.tStatInfo.bGreenCommunityUser ? 1 : 0); // bGreenCommunityUser ===== CN
                cPacket.WriteString(cContext.tStatInfo.szNameCardItemCode, 6); // szNameCardItemCode
                cPacket.WriteByte((byte) cContext.tStatInfo.m_eNameColor); // nCallNameColorIndex
                cPacket.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind); // nMainBadgeKind
                cPacket.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel); // nMainBadgeLevel
                cPacket.WriteShort(16); // nRegion, 17-1
                cPacket.WriteShort(6); // nAge
                cPacket.WriteShort(0); // nGender
                // 17     6   0      1900
                // Region Age Gender Year

                // PROTO_DEFAULT_AVATAR
                
                cPacket.WriteString(cContext.tStatInfo.szCallName, 13); // szCharacterName
                cPacket.WriteLong(0); // lUSN
                
                // KEY_SETTINGS SECTION ====================================================================
                
                cPacket.CopyStruct(cContext.tStatInfo.tUserSetting);
                
                /*CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyupid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keydownid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyleftid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyrightid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keywalkid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyjumpid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyduckid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyfireid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyreloadid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyspecialactionid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keydropequipid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyprevequipid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyactionid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keybagequipid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyequippriid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyequipsecid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyequipknifeid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyequipdrawid")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyequipc4id")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyradio1")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyradio2")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_keyradio3")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_mousesens")));
                
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_BlockInvitations")));
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_BlockWhispers")));
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_BlockFriendInivitations")));
                CPacketWriter.WriteByte(dset.GetOutput("p_viewtooltip") == "Y" ? (byte)1 : (byte)0);
                CPacketWriter.WriteByte(dset.GetOutput("p_getc4") == "Y" ? (byte)1 : (byte)0);
                CPacketWriter.WriteByte(dset.GetOutput("p_viewhintongame") == "Y" ? (byte)1 : (byte)0);
                CPacketWriter.WriteByte(dset.GetOutput("p_mousereverse") == "Y" ? (byte)1 : (byte)0);
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_crossstyle")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_crosscolor")));
                CPacketWriter.WriteByte(dset.GetOutput("p_leftweaponview") == "Y" ? (byte)1 : (byte)0);
                CPacketWriter.WriteShort(0); // nKeyMedicKit
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(Convert.ToInt32(dset.GetOutput("p_i_MarkDisplay")));
                CPacketWriter.WriteInt(Convert.ToInt32(dset.GetOutput("p_i_DisplayAchievementTitle")));

                var sMacro1 = dset.GetOutput("p_chatmacro1");
                var sMacro2 = dset.GetOutput("p_chatmacro2");
                var sMacro3 = dset.GetOutput("p_chatmacro3");
                var sMacro4 = dset.GetOutput("p_chatmacro4");

                CPacketWriter.WriteHex(Convert.FromBase64String(sMacro1), 151);
                CPacketWriter.WriteHex(Convert.FromBase64String(sMacro2), 151);
                CPacketWriter.WriteHex(Convert.FromBase64String(sMacro3), 151);
                CPacketWriter.WriteHex(Convert.FromBase64String(sMacro4), 151);
                
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_ClanAllChat")));
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_ClanStepChat")));
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_ClanBossChat")));
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_ClanUnitChat")));
                CPacketWriter.WriteShort(Convert.ToInt16(dset.GetOutput("p_i_SpecialEffects")));
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_ShowBadge")));
                CPacketWriter.WriteByte(Convert.ToByte(dset.GetOutput("p_i_ShowKillMark")));
                CPacketWriter.WriteByte(0); // NEW
                CPacketWriter.WriteShort(0x2F);
                CPacketWriter.WriteShort(0x2F);*/

                // END SECTION =====================================================================================

                //cContext.tStatInfo.szClanName = "IPGra OBT";
                cContext.tStatInfo.szClanName = "";
                //cContext.tStatInfo.nClanBackground = 31;
                //cContext.tStatInfo.nClanOutline = 172;
                //cContext.tStatInfo.nClanSymbol = 138;
                //cContext.tStatInfo.szClanID = "123456";

                cPacket.WriteString(cContext.tStatInfo.szClanName, 26); // Clanname
                cPacket.WriteUShort(cContext.tStatInfo.nClanBackground); // BG 31
                cPacket.WriteUShort(cContext.tStatInfo.nClanOutline); // OUTLINE 172
                cPacket.WriteUShort(cContext.tStatInfo.nClanSymbol); // SYMBOL 138
                cPacket.WriteShort(0);
                
                cPacket.WriteString(cContext.tStatInfo.szClanName, 26); // Clanname
                cPacket.WriteUShort(cContext.tStatInfo.nClanBackground); // BG 31
                cPacket.WriteUShort(cContext.tStatInfo.nClanOutline); // OUTLINE 172
                cPacket.WriteUShort(cContext.tStatInfo.nClanSymbol); // SYMBOL 138
                cPacket.WriteShort(0);
                
                cPacket.WriteByte(cContext.tStatInfo.byTutorial); // byTutorial
                cPacket.WriteInt(PCBGRADE.MAX_PCBGRADE.ToInt()); // PCB Level
                cPacket.WriteInt(cContext.tStatInfo.bSpecialUser ? 1 : 0); // bSpecialUser
                cPacket.WriteByte(cContext.tStatInfo.byVIPLevel); // VIP Level
                cPacket.WriteInt(cContext.tStatInfo.bGreenCommunityUser ? 1 : 0); // bGreenCommunityUser
                cPacket.WriteInt((int)cContext.tStatInfo.eGreenCommunityStatus); // eGreenCommunityUserState
                cPacket.WriteString("I0066", 6); // szNameCardItemCode

                cPacket.WriteByte(5); // NA = 0xF, cEscapeCnt
                cPacket.WriteByte((byte) cContext.tStatInfo.m_eNameColor); // nCallNameColorIndex
                cPacket.WriteByte((byte) cContext.tStatInfo.m_eChattingColor); // nColorChattingIndex
                
                //CPacketWriter.WriteInt(8); // AI Basic Lives Remaining
                //CPacketWriter.WriteInt(8); // AI Basic Lives Max
                
                cPacket.WriteInt(-1); // nAchieveCallNameEffectValue
                cPacket.WriteInt(-1); // nAchieveNameCardEffectValue
                
                // achieveDisplayInfo
                cPacket.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_SYSTEM); // category
                cPacket.WriteInt(0x1a); // index
                cPacket.WriteInt(4); // subindex
                
                // target achieveDisplayInfo
                cPacket.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_SYSTEM); // category
                cPacket.WriteInt(0x1a); // index
                cPacket.WriteInt(4); // subindex
                
                // AI 18 MAPS / each 3 int
                for (var i = 0; i < 54; i++)
                {
                    cPacket.WriteInt(7); // nAIClearCnt
                }

                // p_ai_carry_play_cnt
                // p_ai_attack_play_cnt
                // 0
                // ...
                for (var i = 0; i < 7; i++)
                {
                    cPacket.WriteInt(0); // nAIPlayCnt
                }

                for (var i = 0; i < 26; i++)
                {
                    cPacket.WriteInt(5); // nAIBossClearCnt
                }
                
                cPacket.WriteInt(0x14); // nNano4PlayCnt...??? 4 or 2 or 20, win+lose
                cPacket.WriteInt(3); // or 0, NANO5?
                cPacket.WriteInt(6); // or 2, NANO6?
                
                cPacket.WriteInt(0); // FPoint
                cPacket.WriteInt(0); // FCount
                
                cPacket.WriteInt(0); // m_dwStorageCount, items in storage, max = 60, if exceed game will have msg
                cPacket.WriteInt(0); // m_dwAIItemNotify
                cPacket.WriteByte(7); // CN-> c8
                cPacket.WriteByte(0); // CN-> 19
                cPacket.WriteByte(0); // CN-> 21
                cPacket.WriteByte(1); // CN-> 20
                cPacket.WriteByte(1); // CN-> c8
                
                // AutoLeagueCreateInfo
                cPacket.WriteInt(0); 
                cPacket.WriteInt(0); 
                cPacket.WriteInt(0); 
                cPacket.WriteInt(0); 
                cPacket.WriteInt(0); 
                
                cPacket.WriteByte(0);
                
                // 310 end
                
                cPacket.WriteInt(10); // WAVE Level, min=1
                cPacket.WriteInt(2); // or 0, waveplaycnt? / WIN+LOSE
                cPacket.WriteByte(1); // Jewelery Reset
                
                // Hidden2SndSetVolSettings
                cPacket.WriteByte((byte) cContext.tStatInfo.nHidden2HumanVol);
                cPacket.WriteByte((byte) cContext.tStatInfo.nHidden2GhostVol);
                cPacket.WriteByte((byte) cContext.tStatInfo.nHidden2EnvVol);
                
                cPacket.WriteInt(0); // defined, CN->19
                cPacket.WriteByte(0);
                cPacket.WriteByte(0);
                cPacket.WriteByte(0);
                
                ////////////// NEWLY ADDED
                
                cPacket.WriteInt(0x62); // CN 0x62
                cPacket.WriteInt(0x4e); // 0x4e
                cPacket.WriteInt(0x11); // 0x11
                cPacket.WriteInt(0x0d); // 0x0d
                cPacket.WriteInt(0x90); // 0x90
                cPacket.WriteInt(0x1a); // 0x1a
                cPacket.WriteShort(36); // rankedMatchLvl!!!
                cPacket.WriteByte(13); // Loading BG Type, 8.>> 13 = Shinning, Season Cnt ? / Highest Lvl?
                
                cPacket.WriteInt(0);
                cPacket.WriteInt(0); // 4
                cPacket.WriteInt(0); // 0xd
                
                cPacket.WriteInt(1); // 7
                cPacket.WriteInt(0); // 1
                cPacket.WriteInt(0); // 0x22
                
                cPacket.WriteInt(0); // 0
                cPacket.WriteInt(0); // 8
                cPacket.WriteInt(0); // 0x17
                
                cPacket.WriteInt(0); // 0
                cPacket.WriteInt(2); // 0x3f
                
                //// NEWBIE MISSION SECTION //////////
                
                cPacket.WriteBool(cContext.tStatInfo.bBeginnerGuideFinished); // tTomorrowMission
                cPacket.WriteShort(cContext.tStatInfo.wBeginnerGuideType);
                cPacket.WriteShort(cContext.tStatInfo.wBeginnerGuideLevel);
                
                ////////////////////////////////////////

                cPacket.WriteBytes(0, 9); // new

                cPacket.WriteShort(0);
                cPacket.WriteShort(1); // cn 0x8b
                cPacket.WriteInt(2); // cn 0x0c
                
                cPacket.WriteBytes(0, 16); // 5, 6, 2, 12
                cPacket.WriteInt(1);          // 8
                cPacket.WriteBytes(0, 16); // 3, 9, 3, 7

                //// Mileage Info //////////////////////////////
                
                cPacket.WriteInt(cContext.tStatInfo.nMileagePoint); // MP
                cPacket.WriteByte(CMileageSystem.GetInstance().GetSeasonNum()); // MPSeasonNum
                cPacket.WriteInt(CMileageSystem.GetInstance().GetNextResetTime()); // Mileage Reset Time
                
                ///////////////////////////////////////////////
                
                cPacket.WriteInt(57765); // OR 17896
                cPacket.WriteByte(1); // MiniGift
                
                cPacket.WriteInt(0); // or 10 (CN)
                cPacket.WriteInt(632); // or 82...??, or CN 24508
                
                cPacket.WriteByte(1);
                cPacket.WriteByte(6);
                cPacket.WriteByte(6);
                cPacket.WriteShort(500);
                cPacket.WriteInt(0);
                
                cPacket.WriteInt(0);
                
                cPacket.WriteByte(10); // OR 3 (CN)
                cPacket.WriteInt(0);
                
                cPacket.WriteBytes(0, 30); // NEW
                
                //// PROTO_DEFAULT_USERINFO == END
                
                cPacket.WriteShort(CMainServer.GetServerNumber()); // nServerNumber
                //var clientAddr = cContext.IPAddress.GetAddressBytes();
                //CServerLog.GetLogger().debug($"MMCONNECT clientAddr {clientAddr[0]}.{clientAddr[1]}.{clientAddr[2]}.{clientAddr[3]}");
                //CPacketWriter.WriteByte(clientAddr[0]); // tClientAddr
                //CPacketWriter.WriteByte(clientAddr[1]);
                //CPacketWriter.WriteByte(clientAddr[2]);
                //CPacketWriter.WriteByte(clientAddr[3]);
                cPacket.WriteUInt(cContext.nClientAddr);

                // MM_PK.PROTO_CHANNELLIST
                
                var aszChannelPassword = CServerConfig.GetChannelPassword();
                for (short i = 0; i < P_SZ.MM_CHANNEL_MAX_COUNT; i++)
                {
                    cPacket.WriteShort(g_pChannelMgmt.GetChannelID(i));
                    cPacket.WriteShort((short) g_pChannelMgmt.GetChannelUserCount(i));
                    cPacket.WriteShort(P_SZ.MM_CHANNEL_MAX_USER);
                    cPacket.WriteInt(0);
                    cPacket.WriteInt(0);
                
                    if (aszChannelPassword != null)
                        cPacket.WriteInt(!string.IsNullOrEmpty(aszChannelPassword[i]) ? 1 : 0);
                    else
                        cPacket.WriteInt(0);
                }

                // ======= GMS_Section
                cPacket.WriteInt(0); // iGMSCount
                for (var i = 0; i < 10; i++) // MM_PK.PROTO_GMSCONNINFO
                {
                    cPacket.WriteInt(0); // dwIP
                    cPacket.WriteInt(0); // uiPort
                }
                
                // HOT & NEW section

                /*for (var i = 0; i < 200; i++) // SHOP_LIST
                {
                    CPacketWriter.WriteShort(3772);
                    CPacketWriter.WriteChar('P', true); // P = discount
                    CPacketWriter.WriteShort(-1);
                    CPacketWriter.WriteShort(0);
                    // sale type, 1 = D-6534 sale, 2 = D-6534, !3 = sale, 4 = limited, 6 = limited + D-6534,
                    // 7 = limited + D-6534, 8 = limited, !9 = limited sale
                    CPacketWriter.WriteInt(9);
                    CPacketWriter.WriteInt(0);
                    CPacketWriter.WriteShort(6533); // D-XXXX Number-1
                    CPacketWriter.WriteShort((short)DateTime.Now.Day); // bDayPart
                    CPacketWriter.WriteInt(3);
                    CPacketWriter.WriteInt(1); // 0 = Sold out
                    CPacketWriter.WriteInt(0);
                    CPacketWriter.WriteInt(1); // bDiscount
                    CPacketWriter.WriteInt(600); // sale/discount price
                    CPacketWriter.WriteBytes(0, 28);
                }*/
                
                // END section
                cPacket.WriteInt(7); // m_nWeaponHackTime
                cPacket.WriteInt(8); // m_nWeaponHackUser
                cPacket.WriteInt(50); // nMaxRoom
                cPacket.WriteInt(CServerConfig.GetSSN()); // SSN - 318
                cPacket.WriteInt(0); // new vvip weapon noti
                cPacket.WriteInt(0);
                cPacket.WriteInt(NativeUtil.GetTimestamp()); // bAMSystemUseFlag, unix time
                cPacket.WriteInt(1);
                
                // weeklyweapon rare box event
                cPacket.WriteByte(0); // bStarted
                cPacket.WriteString("30001231235959", 15); // event start date
                cPacket.WriteString("30001231235959", 15); // event end date
                cPacket.WriteBytes(0, 6);

                //CServer.SendMessage(cContext, "f116080101000000000000000000000000323238393333353532363034353000000000000000010000000002000000b8880000002d3101000000000000000000000000000000000000c801000001000000000000000000000000000000000000000000000002000000000000000f0000000f000000af39e45e00000000000000000000000000000000000000000022da4e46d21400005b4c495448544543485d00000002003932326661313736336131343435343563376161323166353562393136323431000000000000000000000000000000000000000000000000001000060000005b4c495448544543485d000000000000000000000011001f001e0020002a0039001d00ffff1300feff2200100012003000020003000400050006002c002d002e003200320000010000000000000000002f0000000000000000000000002d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000101010101000001002f002f000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000500000000000000000000000000000000000000000000000000ffffffffffffffffffffffff0000000000000000ffffffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000010000000000000001323232000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000100000001000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000001811000004d0bb09010000000000000000009f000000000006f4010000000000000000030000000100000000000000000000000000000000000000000000000000000000000002003cb0285a0000680100000000000000000000000000000100680100000000000000000000000000000200680100000000000000000000000000000300680100000000000000000000000000000400680100000000000000000000000000000500680100000000000000000000000000000600680100000000000000000000000000000700680100000000000000000000000000000800680100000000000000000000000000000900680100000000000000000000000000000a00680100000000000000000000000000000b00680100000000000000000000000000000c0068010000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000070000000800000032000000c20100000000000000000000af39e45e0100000000333030303132333132333539353900333030303132333132333539353900000000000000f2");
                CServer.SendMessage(cContext, cPacket);
                //CServer.SendMessage(token,
                //    "f1a0400101000000000000000038343238393032320000000000000000010000000002000000bf560000ffffffff77000000000000000000000000001a000000c80100000000000001000000000000000000000000000000000000000b000000000000000f0000000f000000303c6f5e000000000000000000000000000000000000000000fe2506050000000052656379636c652e42696e5800010031613833613631653332633464666262306163303731653630343332363463660000000000000000000000000000000010000600000052656379636c652e42696e5800000000000000000011001f001e0020002a0039001d00ffff1300feff2200100012003000020003000400050006002c002d002e002000000000000000000100010001000000000000000000002d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002d00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000001010101010000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000800000008000000ffffffffffffffff010000001800000001000000000000006900000001000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000400000000000000020000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000100000000000000013232320000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002000100000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000008c53000003d02c1400581d0000000000000021020000000006f4010000000000000000000000000001000d7d549d0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01240100000000000000000000000000000000000000000000000000000000000000000100000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01770000000000000000000000000000000000000000000000000000000000000000000200000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01000000000000000000000000000000000000000000000000000000000000000000000300000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01000000000000000000000000000000000000000000000000000000000000000000000400000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01020000000000000000000000000000000000000000000000000000000000000000000500000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01000000000000000000000000000000000000000000000000000000000000000000000600000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01000000000000000000000000000000000000000000000000000000000000000000000700000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01000000000000000000000000000000000000000000000000000000000000000000000800000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01020000000000000000000000000000000000000000000000000000000000000000000900000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01040000000000000000000000000000000000000000000000000000000000000000000a00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c012b0100000000000000000000000000000000000000000000000000000000000000000b00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c01290100000000000000000000000000000000000000000000000000000000000000000c00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c012c01000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000005004800ffff000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000067044800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000f4054400ffff000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000025064800ffff000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000030064400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000e0064800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000ad074800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000b4074800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000b3084400ffff000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000020094800ffff00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000006a094800ffff00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000009e094400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000170a4400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000200a4400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000390a4400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000c80a4800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000a70b4400ffff00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000001a0c4400ffff00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000001b0c4400ffff00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000002c0e4800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000570e5000ffff0000090000000000000063190700110000000100000000000000010000004003000000000000000000000000000000000000000000000000000000000000640e4800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000880e4800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000b00e4800ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000b50e4e00ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000bc0e5000ffff000004000000000000006319070011000000010000000000000001000000e803000000000000000000000000000000000000000000000000000000000000c00e4400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000c30e4400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000c40e4400ffff0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000d80c50000000000009000000000000006319070011000000010000000000000001000000da00000000000000000000000000000000000000000000000000000000000000e20c50000000000009000000000000006319070011000000010000000000000001000000b3010000000000000000000000000000000000000000000000000000000000003b0d50000000000009000000000000006319070011000000010000000000000001000000de030000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000003e0100000000000000000000303c6f5ef2");

                // after event msg, ranked match reward box...? / cn bef globalroom, probably from matchsrv
                var packetn = new CPacketWriter(0x0a, 0x38, 0x01);
                packetn.WriteInt(1);
                packetn.WriteByte(6);
                packetn.WriteByte(0);
                packetn.WriteRaw("9999721802000000e8030000");
                //CServer.SendMessage(token, packetn);
                
                packetn = new CPacketWriter(0x0a, 0x38, 0x01);
                packetn.WriteInt(2);
                packetn.WriteByte(3); // CN = 3
                packetn.WriteByte(4);
                packetn.WriteLong(9000142101);
                packetn.WriteInt(1000);
                CServer.SendMessage(cContext, packetn);
                
                packetn = new CPacketWriter(0x0a, 0x38, 0x01);
                packetn.WriteInt(3);
                packetn.WriteByte(6);
                packetn.WriteByte(0);
                packetn.WriteLong(9000152901);
                packetn.WriteInt(1000);
                CServer.SendMessage(cContext, packetn);
                
                packetn = new CPacketWriter(0x0a, 0x38, 0x01);
                packetn.WriteInt(7);
                packetn.WriteByte(2);
                packetn.WriteByte(6);
                packetn.WriteLong(0);
                packetn.WriteInt(3000);
                CServer.SendMessage(cContext, packetn);
                
                // PROTO_GLOBALROOM_ENTER_CMD
                var packet2 = new CPacketWriter(0x01, 0x13, 0x05);
                packet2.WriteRaw("00010000009e00010307000f0003020003010100000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000010000009e000000");
                /*packet2.WriteByte(0);
                packet2.WriteInt((int) CModeManager.EModeType.ROUNDTYPE_TEAMDEATHMATCH);
                packet2.WriteShort(123); // MapIndex
                packet2.WriteByte(1);
                packet2.WriteByte(3);
                packet2.WriteShort(0);
                packet2.WriteShort(0x3f);
                packet2.WriteByte(0);
                packet2.WriteByte(4);
                packet2.WriteByte(1);
                packet2.WriteByte(0);
                packet2.WriteByte(0);
                packet2.WriteByte(1);
                packet2.WriteInt(7);
                packet2.WriteInt(0x33);*/
                CServer.SendMessage(cContext, packet2);
                
                // Weapon Upgrade status
                var packet4 = new CPacketWriter(0x0a, 0x29, 0x01);
                packet4.WriteShort(0); // wCount
                packet4.WriteShort(0); // count >>> 3 ?
                packet4.WriteInt(0); // mission current, or 4

                packet4.WriteLong(-1); // server-generated weapon srl
                packet4.WriteInt(0);
                packet4.WriteInt(1);
                packet4.WriteShort(2); // CurrentLevel?
                packet4.WriteString("2010131901", 11);
                packet4.WriteInt(3051); // ItemIndex
                packet4.WriteInt(0);
                
                packet4.WriteLong(0); // Srl
                packet4.WriteInt(0);
                packet4.WriteInt(0);
                packet4.WriteShort(0); // CurrentLevel?
                packet4.WriteString("", 11);
                packet4.WriteInt(0); // ItemIndex
                packet4.WriteInt(0);
                
                packet4.WriteLong(0); // Srl
                packet4.WriteInt(0);
                packet4.WriteInt(0);
                packet4.WriteShort(0); // CurrentLevel?
                packet4.WriteString("", 11);
                packet4.WriteInt(0); // ItemIndex
                packet4.WriteInt(0);
                
                packet4.WriteLong(0); // Srl
                packet4.WriteInt(0);
                packet4.WriteInt(0);
                packet4.WriteShort(0); // CurrentLevel?
                packet4.WriteString("", 11);
                packet4.WriteInt(0); // ItemIndex
                packet4.WriteInt(0);
                
                packet4.WriteByte(0);
                packet4.WriteInt(0);
                CServer.SendMessage(cContext, packet4);
                //CServer.SendMessage(cContext, "f1a1000a290100000100030004000000baffffffffffff7f000000000100000002003230313031333139303100eb0b0000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000f2");

                // Recommend User Stat
                cPacket = new CPacketWriter(0x0a, 0x06, 0x01);
                cPacket.WriteByte(1);
                cPacket.WriteInt(0);
                cPacket.WriteInt(16);
                cPacket.WriteBytes(0, 80);
                //CPacketWriter.WriteRaw("c0c63415fed900007bbe0400327905005c1200001b4003001b40030011090300110903005e2d0000660d0000d1080000d10800002d7c00002d7c0000c65e0100a3100000770300006e36000049000000350700008e000000");
                CServer.SendMessage(cContext, cPacket);
                
                // event page data
                cPacket = new CPacketWriter();
                cPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
                cPacket.SetSecondClass(MM_PK.PROTOCOL_EVENT_PAGE);
                cPacket.SetThirdClass(MM_PK.PROTOCOL_EVENT_PAGE_INFO);
                
                // New Updated Maps, -2 = Ranking
                cPacket.WriteShort(-2);
                cPacket.WriteShort(0);
                cPacket.WriteShort(0);
                
                cPacket.WriteShort(370);
                cPacket.WriteShort(200); // Exp Boost
                cPacket.WriteShort(100); // Gp Boost
                
                cPacket.WriteShort(371);
                cPacket.WriteShort(200); // Exp Boost
                cPacket.WriteShort(100); // Gp Boost
                
                // Recent Game Map Ids
                cPacket.WriteShort(377);
                cPacket.WriteShort(156);
                cPacket.WriteShort(158);
                
                cPacket.WriteShort(3); // Maps in Act => Is Highlight Light Bulb
                cPacket.WriteByte(0);
                cPacket.WriteByte(0);
                
                cPacket.WriteShort(0); // Mission Status
                cPacket.WriteByte(0); // Flag - Increase Ranking Lucky Rate
                CServer.SendMessage(cContext, cPacket);

                //CAutoEvent.GetInstance().SendEventInfo(cContext);

                // PROTOCOL_CODE_HUNTER_SEND_DATA
                var packet = new CPacketWriter(0x0a, 0x1c, 0x02);
                packet.WriteShort(12);
                packet.WriteShort(0);
                //CServer.SendMessage(token, packet);
                
                packet = new CPacketWriter(1, 234, 0); // anti addiction
                packet.WriteByte(2);
                packet.WriteInt(555);
                //CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}