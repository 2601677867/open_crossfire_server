using System;
using System.Collections.Generic;
using System.Text;
using cf_hostsrv.Net;

namespace cf_hostsrv.Manager
{
    /// <summary>
    ///     One user slot. Field layout is the 1.0 0x35C user record carried inside the 0x3AFC
    ///     GAMESTART block (records start at +0x3E, stride 0x35C) and inside 3/0B GAMEJOIN
    ///     (record at body+8):
    ///     +0x00 u32 USN | +0x04 boss | +0x05 bot | +0x06 observer | +0x07 supervisor |
    ///     +0x08 team | +0x09 i32 slot | +0x0D i32 clientKey | +0x11 szUserID[15] |
    ///     +0x21 szCharName[13] | +0x2E szStartDate[15] | +0x3D u32 startTime.
    /// </summary>
    internal sealed class CRoomUser
    {
        public uint Usn;
        public byte Boss;
        public byte Bot;
        public byte Observer;
        public byte Supervisor;
        public byte Team;
        public int Slot;
        public int ClientKey;
        public string UserId;
        public string CharName;
        public string StartDate;
        public uint StartTime;

        public const int USER_RECORD_SIZE = 0x35C;

        public static CRoomUser Parse(byte[] src, int offset)
        {
            if (src == null || offset < 0 || offset + USER_RECORD_SIZE > src.Length) return null;
            return new CRoomUser
            {
                Usn = CByteOrder.ReadU32(src, offset + 0x00),
                Boss = src[offset + 0x04],
                Bot = src[offset + 0x05],
                Observer = src[offset + 0x06],
                Supervisor = src[offset + 0x07],
                Team = src[offset + 0x08],
                Slot = CByteOrder.ReadI32(src, offset + 0x09),
                ClientKey = CByteOrder.ReadI32(src, offset + 0x0D),
                UserId = CAsciiString(src, offset + 0x11, 15),
                CharName = CAsciiString(src, offset + 0x21, 13),
                StartDate = CAsciiString(src, offset + 0x2E, 15),
                StartTime = CByteOrder.ReadU32(src, offset + 0x3D)
            };
        }

        private static string CAsciiString(byte[] b, int offset, int maxLen)
        {
            var nLen = 0;
            while (nLen < maxLen && offset + nLen < b.Length && b[offset + nLen] != 0) nLen++;
            return Encoding.ASCII.GetString(b, offset, nLen);
        }
    }

    /// <summary>One active room announced by cf_gms through 3/04 GAMESTART.</summary>
    internal sealed class CRoomEntry
    {
        public int HostSlot;            // game port = GameServerPortBase + HostSlot
        public uint MatchKey;           // MM server id carried in 3/04 body[0..4) (echoed in 3/05)
        public ushort Channel;
        public ushort Room;
        public uint Mode;               // eRoundType at block+0x28
        public byte[] StartBlock;       // full 0x3AFC block as forwarded by the GMS
        public int GamePort;
        public uint GameAddr;           // IPv4 in network byte order (as inet_addr)
        public readonly List<CRoomUser> Users = new List<CRoomUser>();
        public long CreatedTick;

        public const int START_BLOCK10_SIZE = 0x3AFC;

        // 0x3AFC block header offsets (1.0 layout, see cf_gms / GmsCompat10.BuildStartHeader10).
        public const int OFF_CHANNEL = 0x1C;
        public const int OFF_ROOM = 0x1E;
        public const int OFF_MAP = 0x20;
        public const int OFF_ROOM_MAX_USER = 0x22;
        public const int OFF_OBSERVER_MAX = 0x24;
        public const int OFF_MODE = 0x28;
        public const int OFF_USERS = 0x3E;
        public const int MAX_USERS = 16;

        public static CRoomEntry Parse(uint nMatchKey, byte[] block, int nHostSlot, int nGamePort, uint nGameAddr)
        {
            if (block == null || block.Length < START_BLOCK10_SIZE) return null;
            var e = new CRoomEntry
            {
                MatchKey = nMatchKey,
                HostSlot = nHostSlot,
                Channel = CByteOrder.ReadU16(block, OFF_CHANNEL),
                Room = CByteOrder.ReadU16(block, OFF_ROOM),
                Mode = CByteOrder.ReadU32(block, OFF_MODE),
                StartBlock = block,
                GamePort = nGamePort,
                GameAddr = nGameAddr,
                CreatedTick = Environment.TickCount
            };

            for (var i = 0; i < MAX_USERS; i++)
            {
                var u = CRoomUser.Parse(block, OFF_USERS + i * CRoomUser.USER_RECORD_SIZE);
                if (u == null || u.Usn == 0) continue;
                e.Users.Add(u);
            }

            return e;
        }

        public string Describe()
        {
            return $"ch={Channel} room={Room} map={CByteOrder.ReadU16(StartBlock, OFF_MAP)} mode=0x{Mode:X} " +
                   $"port={GamePort} addr=0x{GameAddr:X8} users={Users.Count}";
        }
    }

    /// <summary>
    ///     Thread-safe room table. Keys are (channel &lt;&lt; 16) | room, matching the 1.0 GSM
    ///     per-room addressing used by 3/04, 3/07, 3/0B, 3/0E and 3/18.
    /// </summary>
    internal sealed class CRoomTable
    {
        public const uint MODE_AI = 0x0B;
        public const uint MODE_WAVE = 0x0F;

        private readonly object m_pLock = new object();
        private readonly Dictionary<int, CRoomEntry> m_pRooms = new Dictionary<int, CRoomEntry>();

        private static int MakeKey(ushort nChannel, ushort nRoom)
        {
            return (nChannel << 16) | nRoom;
        }

        /// <summary>Add a room. An existing room with the same (channel, room) is replaced (1.0 churn).</summary>
        public bool TryAdd(CRoomEntry entry, out CRoomEntry replaced)
        {
            replaced = null;
            if (entry == null) return false;
            lock (m_pLock)
            {
                var key = MakeKey(entry.Channel, entry.Room);
                CRoomEntry old;
                if (m_pRooms.TryGetValue(key, out old))
                {
                    replaced = old;
                    m_pRooms.Remove(key);
                }

                m_pRooms[key] = entry;
                return true;
            }
        }

        public bool TryGet(ushort nChannel, ushort nRoom, out CRoomEntry entry)
        {
            lock (m_pLock)
            {
                return m_pRooms.TryGetValue(MakeKey(nChannel, nRoom), out entry);
            }
        }

        public bool Remove(ushort nChannel, ushort nRoom, out CRoomEntry removed)
        {
            lock (m_pLock)
            {
                var key = MakeKey(nChannel, nRoom);
                if (!m_pRooms.TryGetValue(key, out removed)) return false;
                m_pRooms.Remove(key);
                return true;
            }
        }

        public bool AddOrUpdateUser(ushort nChannel, ushort nRoom, CRoomUser user)
        {
            if (user == null) return false;
            lock (m_pLock)
            {
                CRoomEntry entry;
                if (!m_pRooms.TryGetValue(MakeKey(nChannel, nRoom), out entry)) return false;
                var nIndex = entry.Users.FindIndex(u => u.Usn == user.Usn);
                if (nIndex >= 0) entry.Users[nIndex] = user;
                else entry.Users.Add(user);
                return true;
            }
        }

        public bool RemoveUser(ushort nChannel, ushort nRoom, uint nUsn)
        {
            lock (m_pLock)
            {
                CRoomEntry entry;
                if (!m_pRooms.TryGetValue(MakeKey(nChannel, nRoom), out entry)) return false;
                return entry.Users.RemoveAll(u => u.Usn == nUsn) > 0;
            }
        }

        /// <summary>
        ///     Counters reported to the GMS. In the 1.0 selection rule (0x41E8D0) RoomCount is the
        ///     GSM's remaining free room capacity: selection rejects RoomCount &lt;= 0, and
        ///     0x41F190 additionally requires setting - normal - ai - wave &gt; 0.
        /// </summary>
        public void GetCounts(out int nFreeRoomCount, out int nNormal, out int nAi, out int nWave)
        {
            var nTotal = 0;
            var nNormalCount = 0;
            var nAiCount = 0;
            var nWaveCount = 0;
            lock (m_pLock)
            {
                foreach (var e in m_pRooms.Values)
                {
                    nTotal++;
                    if (e.Mode == MODE_AI) nAiCount++;
                    else if (e.Mode == MODE_WAVE) nWaveCount++;
                    else nNormalCount++;
                }
            }

            var nSetting = Config.CServerConfig.GetSettingRoomCount();
            var nFree = nSetting - nTotal;
            if (nFree < 0) nFree = 0;

            nFreeRoomCount = nFree;
            nNormal = nNormalCount;
            nAi = nAiCount;
            nWave = nWaveCount;
        }

        public int Count
        {
            get
            {
                lock (m_pLock) return m_pRooms.Count;
            }
        }

        /// <summary>Pick the host slot with the fewest active rooms (tie: lowest slot).</summary>
        public int ChooseHostSlot(int nNumSlots)
        {
            if (nNumSlots <= 0) return 0;
            var slots = new int[nNumSlots];
            lock (m_pLock)
            {
                foreach (var e in m_pRooms.Values)
                {
                    if (e.HostSlot >= 0 && e.HostSlot < nNumSlots) slots[e.HostSlot]++;
                }
            }

            var nBest = 0;
            for (var i = 1; i < nNumSlots; i++)
                if (slots[i] < slots[nBest]) nBest = i;
            return nBest;
        }

        public List<CRoomEntry> Snapshot()
        {
            lock (m_pLock) return new List<CRoomEntry>(m_pRooms.Values);
        }
    }
}
