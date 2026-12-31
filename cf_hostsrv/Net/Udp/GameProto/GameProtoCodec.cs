using System;
using System.Collections.Generic;
using System.Text;

namespace cf_hostsrv.Net.Udp.GameProto
{
    /// <summary>
    ///     Base class for decoded GAMEPROTO messages (Object.dll 1.0 CPlayerObj::OnMessage payloads).
    ///     Member offsets mirror the native message object layout:
    ///       F_4  (+0x04) validity flag, default 1 (ctor)
    ///       F_8  (+0x08) 8-bit key byte stored nibble-swapped, default 0
    ///       F_9  (+0x09) auxiliary checksum factor byte, default 0
    ///       F_12 (+0x0C) position-check enable flag, default 1 (ctor)
    ///       F_16 (+0x10) checksum match flag, default 1 (ctor)
    ///       F_20 (+0x14) protocol/header tag, default 0xB27AD5F7 (first 5 bits overwrite it on wire)
    ///     RawVec caches exact on-wire bits of compressed vectors (vecA=72b, vecB=48b) keyed by AST vid
    ///     so Write() reproduces the wire stream losslessly even before float dequantization is attached.
    /// </summary>
    internal abstract class GpMessageBase
    {
        public uint F_4 = 1u;
        public uint F_8;
        public uint F_9;
        public uint F_12 = 1u;
        public uint F_16 = 1u;
        public uint F_20 = 0xB27AD5F7u;

        public readonly Dictionary<int, uint[]> RawVec = new Dictionary<int, uint[]>();

        public abstract ushort PrimaryMsgId { get; }
        public abstract bool Read(GpBitReader r);
        public abstract void Write(GpBitWriter w);

        /// <summary>
        ///     Inline position-check tail (0x10025aa0): if F_12 != 0, reads 8-bit check byte and compares
        ///     against ((Swap4(F_8) + F_9) &amp; 0xFF) * (Pos &amp; 0xFF) &amp; 0xFF; on mismatch clears F_16 then F_4.
        /// </summary>
        protected void DoReadTailChecksum(GpBitReader r)
        {
            if (F_12 != 0u)
            {
                var posB = r.Pos & 0xFFu;
                var chk = r.ReadBits(8) & 0xFFu;
                var exp = (((GpBitWriter.Swap4(F_8 & 0xFFu) + (F_9 & 0xFFu)) & 0xFFu) * posB) & 0xFFu;
                if (exp != chk) F_16 = 0u;
                if (F_16 == 0u) F_4 = 0u;
            }
        }

        public static readonly Encoding ByteEncoding = Encoding.GetEncoding("ISO-8859-1");
    }

    /// <summary>
    ///     Reader adapter matching ILTMessage_Read (vtable 0x100b7138 in server.dll).
    ///     Pos is the current bit position relative to the start of the CNetMgr packet, which matches
    ///     the native reader's GetPos() (+0x30 slot, 0x100151a2) used by the inline position checksum.
    /// </summary>
    internal sealed class GpBitReader
    {
        private readonly BitReader m_br;

        public GpBitReader(BitReader br)
        {
            m_br = br ?? throw new ArgumentNullException(nameof(br));
        }

        public uint Pos => (uint)m_br.Position;
        public int TotalBits => m_br.TotalBits;
        public int RemBits => m_br.RemainBits;

        public uint[] LastRawVec { get; private set; }

        /// <summary>+0x3c ReadBits(n): n bits LSB-first.</summary>
        public uint ReadBits(int n)
        {
            if (n <= 0) return 0u;
            if (n > 32) n = 32;
            return m_br.ReadBits(n);
        }

        /// <summary>
        ///     +0x44 ReadBytes(buf, nbits) (0x100343e2): consumes nbits (NOT byte count!).
        ///     Reads full 32-bit chunks as dwords, then remaining bits in min(8, rem) slices.
        /// </summary>
        public uint[] ReadRawDwords(int nbits)
        {
            if (nbits < 0) nbits = 0;
            var nWords = (nbits + 31) / 32;
            var res = new uint[nWords];
            var remaining = nbits;
            var idx = 0;
            while (remaining >= 32)
            {
                res[idx++] = m_br.ReadBits(32);
                remaining -= 32;
            }
            if (remaining > 0)
            {
                uint tail = 0;
                var shift = 0;
                while (remaining > 0)
                {
                    var take = Math.Min(8, remaining);
                    tail |= m_br.ReadBits(take) << shift;
                    shift += take;
                    remaining -= take;
                }
                res[idx] = tail;
            }
            return res;
        }

        /// <summary>
        ///     +0x4c ReadString(buf, maxLen) (0x10034651): always consumes bytes on wire until NUL (0x00),
        ///     even if maxLen is reached. At most maxLen non-NUL bytes are stored in the value.
        /// </summary>
        public string ReadString(int maxLen)
        {
            var chars = new List<byte>();
            while (true)
            {
                var b = (byte)m_br.ReadBits(8);
                if (b == 0) break;
                if (maxLen > 0 && chars.Count < maxLen) chars.Add(b);
            }
            return GpMessageBase.ByteEncoding.GetString(chars.ToArray());
        }

        /// <summary>
        ///     +0x54 compressed vector A (0x1001c1fa): 32-bit float + u16 + u16 + u8 = 72 bits on wire.
        ///     Decompressed through ICompress.Default vtable +8 in the original engine.
        ///     Returns raw components; exact wire words saved in LastRawVec for lossless round-trip.
        /// </summary>
        public uint[] ReadVecA()
        {
            var w0 = m_br.ReadBits(32);
            var w1 = m_br.ReadBits(16);
            var w2 = m_br.ReadBits(16);
            var w3 = m_br.ReadBits(8);
            LastRawVec = new[] { w0, w1, w2, w3 };
            return new[] { w0, w1, w2 };
        }

        /// <summary>
        ///     +0x58 compressed vector B (0x1001c85e): 3 x u16 = 48 bits on wire.
        ///     Decompressed through IWorldServerBSP.Default vtable +8 in the original engine.
        /// </summary>
        public uint[] ReadVecB()
        {
            var w0 = m_br.ReadBits(16);
            var w1 = m_br.ReadBits(16);
            var w2 = m_br.ReadBits(16);
            LastRawVec = new[] { w0, w1, w2 };
            return new[] { w0, w1, w2 };
        }

        /// <summary>+0x64 object reference (0x100157eb): 16-bit handle on wire (0xFFFF = null object).</summary>
        public uint ReadObjRef()
        {
            return m_br.ReadBits(16);
        }
    }

    /// <summary>
    ///     Writer adapter matching ILTMessage_Write (vtable 0x100b7058/0x100b6f50 in server.dll).
    ///     Slots verified against Write() neighbors of the 66 Read parsers:
    ///       +0x20 GetPos, +0x24 WriteBits(val, nbits), +0x2c WriteBytes(buf, nbits),
    ///       +0x38 WriteString(str), +0x40 WriteVecA(ptr) [72 bits], +0x58 WriteObjRef [16 bits].
    /// </summary>
    internal sealed class GpBitWriter
    {
        private readonly BitWriter m_bw;

        public GpBitWriter(BitWriter bw)
        {
            m_bw = bw ?? throw new ArgumentNullException(nameof(bw));
        }

        public uint Pos => (uint)m_bw.BitLength;

        public void WriteBits(int n, uint value)
        {
            if (n <= 0) return;
            if (n > 32) n = 32;
            m_bw.WriteBits(n, value);
        }

        public void WriteRawDwords(uint[] words, int nbits)
        {
            if (nbits < 0) nbits = 0;
            var remaining = nbits;
            var idx = 0;
            while (remaining >= 32)
            {
                WriteBits(32, idx < words.Length ? words[idx] : 0u);
                idx++;
                remaining -= 32;
            }
            if (remaining > 0)
            {
                var tail = idx < words.Length ? words[idx] : 0u;
                var shift = 0;
                while (remaining > 0)
                {
                    var take = Math.Min(8, remaining);
                    WriteBits(take, (tail >> shift) & (uint)((1 << take) - 1));
                    shift += take;
                    remaining -= take;
                }
            }
        }

        public void WriteString(string s)
        {
            if (!string.IsNullOrEmpty(s))
            {
                for (var i = 0; i < s.Length; i++)
                    WriteBits(8, (byte)(s[i] & 0xFF));
            }
            WriteBits(8, 0);
        }

        /// <summary>Writes back the exact 72-bit (vecA) or 48-bit (vecB) compressed packet read earlier.</summary>
        public void WriteRawVec(uint[] raw, bool isVecA)
        {
            if (isVecA)
            {
                WriteBits(32, raw != null && raw.Length > 0 ? raw[0] : 0u);
                WriteBits(16, raw != null && raw.Length > 1 ? raw[1] : 0u);
                WriteBits(16, raw != null && raw.Length > 2 ? raw[2] : 0u);
                WriteBits(8, raw != null && raw.Length > 3 ? raw[3] : 0u);
            }
            else
            {
                WriteBits(16, raw != null && raw.Length > 0 ? raw[0] : 0u);
                WriteBits(16, raw != null && raw.Length > 1 ? raw[1] : 0u);
                WriteBits(16, raw != null && raw.Length > 2 ? raw[2] : 0u);
            }
        }

        public void WriteObjRef(uint handle)
        {
            WriteBits(16, handle & 0xFFFFu);
        }

        /// <summary>
        ///     Symmetric counterpart of the inline 0x10025aa0 position checksum write tail found in every
        ///     native Write() serializer (e.g. 0x1006d464): if F_12 != 0, writes
        ///     (byte)(((Swap4(F_8) + F_9) &amp; 0xFF) * (GetPos() &amp; 0xFF)).
        /// </summary>
        public void WritePosChecksum(uint f8, uint f9, bool enabled = true)
        {
            if (!enabled) return;
            var v8 = Swap4(f8 & 0xFFu);
            var sum = (v8 + (f9 & 0xFFu)) & 0xFFu;
            var chk = (sum * (Pos & 0xFFu)) & 0xFFu;
            WriteBits(8, chk);
        }

        /// <summary>Nibble swap used by the 8-bit key byte (sar 4 &amp; 0xF | shl 4).</summary>
        public static uint Swap4(uint v)
        {
            return ((v >> 4) & 0xFu) | ((v << 4) & 0xF0u);
        }

        /// <summary>0x10145420 (__ftol): convert 32-bit IEEE754 float bits to truncated signed integer.</summary>
        public static uint FtollToUInt(uint fbits)
        {
            var f = BitConverter.ToSingle(BitConverter.GetBytes(fbits), 0);
            return unchecked((uint)(int)f);
        }
    }
}
