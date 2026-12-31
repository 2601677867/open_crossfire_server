using System;
using System.Runtime.InteropServices;
using System.Text;
using cf_gamesrv.Util;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct.Host;

using static Network.Protocol.GMS_PK;

namespace cf_gamesrv.MgmtNetworkHandler
{
    /// <summary>
    ///     1.0 wire layout of the link between cf_gamesrv (match-making side) and the 1.0
    ///     GameMgmtServer (cf_gms, First = 2). cf_gamesrv is a 1.0 server, so packets are
    ///     built and read directly in the 1.0 layout (no 3.0 wire struct is serialized).
    ///
    ///       send 2/02 GAMESTART      0x3AFC  header 0x3E | 16 x 0x35C user records at +0x3E
    ///                                       | tail +0x35FE clan1[21] | +0x3613 clan2[21]
    ///                                       | +0x3628/+0x362C int[2] clan index
    ///       send 2/09 GAMEJOIN       0x368   { gsmIP u32, gsmKey u16, pad u16, ch u16, room u16,
    ///                                        user record 0x35C at +0x0C }
    ///       send 2/0D IAMMMSERVER    2       { serverNumber i16 }               (pass-through)
    ///       send 2/0E HEARTBEAT      0
    ///       send 2/05 DESTROY_ROOM   0x0C    { ch u16, room u16, gsmIP u32, gsmKey u16, pad }
    ///
    ///       recv 2/03 GMSTART_RESULT 0x18    { gsmIP u32, gsmID i16, pad u16, ch u16, room u16,
    ///                                        gamePort u32, gameAddr u32, eResult u32 }
    ///       recv 2/10 BAN_USER       0x08    { ch u16, room u16, usn u32 }
    ///       recv 2/11 ROUND_CHANGE   0x06    { ch u16, room u16, round u8, pad }
    ///       recv 2/12 MAPLOADING     0x0C    { ch u16, room u16, u32, u8, pad3 }
    ///       recv 2/15 KICK_USER      0x14    { ch u16, room u16, usnLo u32, usnHi u32,
    ///                                        team u8, slot u8, pad u16, u32 }
    ///
    ///     Header offsets follow the 1.0 cf_gamesrv.exe builder (0x4789de..0x478c99):
    ///     +0x0C gameLogSerial[16], +0x1C ch, +0x1E room, +0x20 map, +0x22 roomMaxUser,
    ///     +0x24 observerMax, +0x26 0 (u16), +0x28 eRoundType, +0x2C weapon, +0x2D itemDrop,
    ///     +0x2E elite, +0x30 clan type, +0x34 rounds per level, +0x38 death match type,
    ///     +0x3C death match goal (u16, 0x478c8e: mov cx,[room+0xbc]; mov [edx+0x3c],cx).
    ///     User record offsets follow 0x475490 / 0x475b50: +0x00 USN, +0x04 boss, +0x05 bot,
    ///     +0x06 observer, +0x07 supervisor, +0x08 team, +0x09 slot, +0x0D clientKey,
    ///     +0x11 szUserID[15], +0x21 callName[13], +0x2E startDate[15], +0x3D startTime.
    /// </summary>
    internal static class CGmsLink10
    {
        public const int START_BLOCK10_SIZE = 0x3AFC;
        public const int START_HEADER10_SIZE = 0x3E;
        public const int USER10_SIZE = 0x35C;
        public const int MAX_USER10 = 16;
        public const int JOIN10_SIZE = 0x368;
        public const int TAIL_CLAN1 = 0x35FE;
        public const int TAIL_CLAN2 = 0x3613;
        public const int TAIL_CLANINDEX = 0x3628;

        #region Send

        /// <summary>Send one First=2 frame with a raw 1.0 body.</summary>
        public static bool Send2(byte nSecond, byte nThird, byte[] body)
        {
            if (body == null) body = new byte[0];

            var cPacket = new CSirPacket();
            cPacket.SetFirstClass((byte) GMS_PK.PROTOCOL_MM);
            cPacket.SetSecondClass(nSecond);
            cPacket.SetThirdClass(nThird);

            var h = GCHandle.Alloc(body, GCHandleType.Pinned);
            try
            {
                if (!cPacket.CopyToUserDataArea(h.AddrOfPinnedObject(), (ushort) body.Length)) return false;
            }
            finally
            {
                h.Free();
            }

            return CGMSConnHandlerList.GetInstance().Send(cPacket);
        }

        /// <summary>2/02 GAMESTART: the whole 0x3AFC start block, built from the room's start struct.</summary>
        public static byte[] BuildStartHost10(ref PROTO_START_HOST tStartHost)
        {
            var block = new byte[START_BLOCK10_SIZE];
            var h = tStartHost.tStartHeader;

            WriteFixedString(block, 0x0C, h.szGameLogSerial, 16);
            WriteU16(block, 0x1C, (ushort) h.nChannelNumber);
            WriteU16(block, 0x1E, (ushort) h.nRoomNumber);
            WriteU16(block, 0x20, (ushort) h.nMapIndex);
            WriteU16(block, 0x22, (ushort) h.nRoomMaxUser);
            WriteU16(block, 0x24, (ushort) h.nRoomObserverMaxUser);
            WriteU16(block, 0x26, 0);
            WriteU32(block, 0x28, (uint) h.eRoundType);
            block[0x2C] = h.eWeaponType;
            block[0x2D] = h.eItemDropType;
            block[0x2E] = h.bEliteMode ? (byte) 1 : (byte) 0;
            WriteU32(block, 0x30, (uint) h.eClanGameType);
            WriteU16(block, 0x34, (ushort) h.nRoundsPerLevel);
            WriteU32(block, 0x38, (uint) h.eDeathMatchType);
            WriteU16(block, 0x3C, (ushort) h.nDeathMatchGoal);

            WriteFixedString(block, TAIL_CLAN1, h.szTeamClanID1, 21);
            WriteFixedString(block, TAIL_CLAN2, h.szTeamClanID2, 21);
            var aIndex = h.nTeamClanIndex;
            WriteU32(block, TAIL_CLANINDEX, (uint) (aIndex != null && aIndex.Length > 0 ? aIndex[0] : -1));
            WriteU32(block, TAIL_CLANINDEX + 4, (uint) (aIndex != null && aIndex.Length > 1 ? aIndex[1] : -1));

            // The valid users are packed at the front of pProtoMgmtGameStartUserInfo; the 1.0
            // block has room for 16 of them at +0x3E, stride 0x35C.
            var aUser = tStartHost.pProtoMgmtGameStartUserInfo;
            if (aUser != null)
            {
                var nUser = (int) h.nUserCount;
                if (nUser > aUser.Length) nUser = aUser.Length;
                if (nUser > MAX_USER10) nUser = MAX_USER10;
                for (var i = 0; i < nUser; i++)
                    WriteUser10(block, START_HEADER10_SIZE + i * USER10_SIZE, ref aUser[i]);
            }

            return block;
        }

        public static bool SendStartHost10(ref PROTO_START_HOST tStartHost)
        {
            var body = BuildStartHost10(ref tStartHost);
            return Send2((byte) GMS_PK.PROTOCOL_GMGMT_GAMESTART, 0, body);
        }

        /// <summary>2/09 GAMEJOIN: 0x368 body carrying the 1.0 0x35C user record.</summary>
        public static byte[] BuildGameJoin10(ref PROTO_GMGMT_GAMEJOIN tResult)
        {
            var body = new byte[JOIN10_SIZE];
            WriteU32(body, 0x00, tResult.dwGameServerManagerKeyIP);
            WriteU16(body, 0x04, (ushort) (tResult.nGameServerManagerKey & 0xFFFF));
            WriteU16(body, 0x06, 0);
            WriteU16(body, 0x08, (ushort) tResult.nChannelNumber);
            WriteU16(body, 0x0A, (ushort) tResult.nRoomNumber);
            WriteUser10(body, 0x0C, ref tResult.tProtoJoinHost.sUserInfo);
            return body;
        }

        public static bool SendGameJoin10(ref PROTO_GMGMT_GAMEJOIN tResult)
        {
            return Send2((byte) GMS_PK.PROTOCOL_GMGMT_GAMEJOIN, 0, BuildGameJoin10(ref tResult));
        }

        /// <summary>Write one 1.0 0x35C user record from the room's in-memory user info.</summary>
        public static void WriteUser10(byte[] dst, int nOffset, ref PROTO_GAME_USER_INFO u)
        {
            if (dst == null || nOffset < 0 || nOffset + USER10_SIZE > dst.Length) return;

            WriteU32(dst, nOffset + 0x00, (uint) u.iUserID);
            dst[nOffset + 0x04] = u.bIsBoss ? (byte) 1 : (byte) 0;
            dst[nOffset + 0x05] = u.bIsBots ? (byte) 1 : (byte) 0;
            dst[nOffset + 0x06] = u.bIsObserver ? (byte) 1 : (byte) 0;
            dst[nOffset + 0x07] = u.bIsSupervisor ? (byte) 1 : (byte) 0;
            dst[nOffset + 0x08] = u.tTeamIndex;
            WriteU32(dst, nOffset + 0x09, (uint) u.iSlotIndex);
            WriteU32(dst, nOffset + 0x0D, (uint) u.nClientKey);
            WriteFixedString(dst, nOffset + 0x11, u.szUserID, 15);
            WriteFixedBytes(dst, nOffset + 0x21, u.aszUserCharname, 13);
            WriteFixedString(dst, nOffset + 0x2E, u.szStartDate, 15);
            WriteU32(dst, nOffset + 0x3D, (uint) u.nStartTime);
        }

        #endregion

        #region Helpers

        /// <summary>Raw body of a received frame (F1 | u16 len | 3 class bytes | body | F2).</summary>
        public static byte[] GetBody(CPacket cPacket)
        {
            if (cPacket == null) return null;
            try
            {
                var data = cPacket.GetPacketData();
                if (data == null || data.Length < 7) return null;
                var nSize = (int) ReadU16(data, 1);
                if (nSize + 7 > data.Length) nSize = data.Length - 7;
                var body = new byte[nSize];
                if (nSize > 0) Buffer.BlockCopy(data, 6, body, 0, nSize);
                return body;
            }
            catch
            {
                return null;
            }
        }

        private static void WriteFixedString(byte[] dst, int nOffset, string szValue, int nMaxLen)
        {
            if (string.IsNullOrEmpty(szValue) || nMaxLen <= 0) return;
            var src = Encoding.ASCII.GetBytes(szValue);
            var nCopy = Math.Min(src.Length, nMaxLen - 1);
            Buffer.BlockCopy(src, 0, dst, nOffset, nCopy);
        }

        private static void WriteFixedBytes(byte[] dst, int nOffset, byte[] src, int nMaxLen)
        {
            if (src == null || nMaxLen <= 0 || dst == null) return;
            var nCopy = Math.Min(src.Length, nMaxLen);
            Buffer.BlockCopy(src, 0, dst, nOffset, nCopy);
        }

        public static ushort ReadU16(byte[] b, int o)
        {
            if (b == null || o < 0 || o + 2 > b.Length) return 0;
            return (ushort) (b[o] | (b[o + 1] << 8));
        }

        public static short ReadI16(byte[] b, int o)
        {
            return (short) ReadU16(b, o);
        }

        public static uint ReadU32(byte[] b, int o)
        {
            if (b == null || o < 0 || o + 4 > b.Length) return 0;
            return (uint) (b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
        }

        public static int ReadI32(byte[] b, int o)
        {
            return (int) ReadU32(b, o);
        }

        public static void WriteU16(byte[] b, int o, ushort v)
        {
            b[o] = (byte) (v & 0xFF);
            b[o + 1] = (byte) ((v >> 8) & 0xFF);
        }

        public static void WriteU32(byte[] b, int o, uint v)
        {
            b[o] = (byte) (v & 0xFF);
            b[o + 1] = (byte) ((v >> 8) & 0xFF);
            b[o + 2] = (byte) ((v >> 16) & 0xFF);
            b[o + 3] = (byte) ((v >> 24) & 0xFF);
        }

        #endregion
    }
}
