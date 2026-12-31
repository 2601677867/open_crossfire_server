using System;
using System.Collections.Generic;

namespace cf_hostsrv.Net.Udp
{
    /// <summary>
    ///     LSB-first bit writer, mirroring server.dll CUDPDriver primitive
    ///     0x100350aa WriteBits (bit 0 of value goes to the lowest free bit of the stream).
    ///     A "bit stream" is a list of 32-bit words where bit N lives at word[N/32] bit (N%32);
    ///     the wire image appends whole bytes little-endian, which is what ToArray() produces.
    /// </summary>
    internal sealed class BitWriter
    {
        private readonly List<byte> m_pBytes = new List<byte>();
        private int m_nBits;

        public int BitLength => m_nBits;

        public void WriteBits(int nCount, uint nValue)
        {
            for (var i = 0; i < nCount; i++)
            {
                var nByte = m_nBits >> 3;
                var nBit = m_nBits & 7;
                if (nByte >= m_pBytes.Count) m_pBytes.Add(0);
                if (((nValue >> i) & 1u) != 0) m_pBytes[nByte] |= (byte)(1 << nBit);
                m_nBits++;
            }
        }

        public void WriteBit(bool bValue)
        {
            WriteBits(1, bValue ? 1u : 0u);
        }

        /// <summary>0x100351f8 WriteBytes: 8 bits per byte, LSB-first.</summary>
        public void WriteBytes(byte[] pData, int nOffset, int nCount)
        {
            for (var i = 0; i < nCount; i++)
                WriteBits(8, pData[nOffset + i]);
        }

        public void WriteBytes(byte[] pData)
        {
            if (pData != null) WriteBytes(pData, 0, pData.Length);
        }

        /// <summary>0x10049271 WriteVarInt: 7 bits, 1 cont, 3 bits, 1 cont, then 1+1 per bit.</summary>
        public void WriteVarInt(uint nValue)
        {
            WriteBits(7, nValue & 0x7Fu);
            var bMore = nValue > 0x7Fu;
            WriteBits(1, bMore ? 1u : 0u);
            if (!bMore) return;

            nValue >>= 7;
            WriteBits(3, nValue & 7u);
            bMore = nValue > 7u;
            WriteBits(1, bMore ? 1u : 0u);
            if (!bMore) return;

            nValue >>= 3;
            do
            {
                WriteBits(1, nValue & 1u);
                nValue >>= 1;
                WriteBits(1, nValue != 0 ? 1u : 0u);
            } while (nValue != 0);
        }

        /// <summary>0x100352d2 WriteString: raw 8-bit chars, NUL terminated (NULL -> single 0 byte).</summary>
        public void WriteString(string szText)
        {
            if (!string.IsNullOrEmpty(szText))
            {
                for (var i = 0; i < szText.Length; i++)
                    WriteBits(8, (byte)(szText[i] & 0xFF));
            }
            WriteBits(8, 0);
        }

        /// <summary>Bit-exact append of another writer's stream (0x100351f8(bs, block)).</summary>
        public void AppendBitStream(BitWriter pOther)
        {
            if (pOther == null) return;
            var pRaw = pOther.ToArray();
            // Re-emit exactly pOther.m_nBits bits; trailing padding bits of the last byte are dropped.
            var nRemain = pOther.m_nBits;
            for (var i = 0; i < pRaw.Length && nRemain > 0; i++)
            {
                var nTake = Math.Min(8, nRemain);
                WriteBits(nTake, pRaw[i]);
                nRemain -= nTake;
            }
        }

        /// <summary>Byte image (little-endian, zero padded to the next byte).</summary>
        public byte[] ToArray()
        {
            return m_pBytes.ToArray();
        }
    }

    /// <summary>
    ///     LSB-first bit reader, mirroring 0x10034314 ReadBits. Reads past the end yield 0 bits
    ///     (the original truncates the last word and returns 0 for bits beyond the length).
    /// </summary>
    internal sealed class BitReader
    {
        private readonly byte[] m_pData;
        private readonly int m_nTotalBits;
        public int Position;

        public BitReader(byte[] pData, int nBitLength)
        {
            m_pData = pData ?? new byte[0];
            m_nTotalBits = nBitLength < 0 ? m_pData.Length * 8 : nBitLength;
            Position = 0;
        }

        public BitReader(byte[] pData)
            : this(pData, pData == null ? 0 : pData.Length * 8)
        {
        }

        public int TotalBits => m_nTotalBits;
        public int RemainBits => m_nTotalBits - Position;

        public bool AtEnd => Position >= m_nTotalBits;

        public uint ReadBits(int nCount)
        {
            uint nValue = 0;
            for (var i = 0; i < nCount; i++)
            {
                if (Position < m_nTotalBits)
                {
                    var nByte = Position >> 3;
                    var nBit = Position & 7;
                    if (nByte < m_pData.Length && ((m_pData[nByte] >> nBit) & 1) != 0)
                        nValue |= 1u << i;
                }
                Position++;
            }
            return nValue;
        }

        public bool ReadBit()
        {
            return ReadBits(1) != 0;
        }

        /// <summary>0x100343e2 ReadBytes(n bits).</summary>
        public byte[] ReadBytes(int nBytes)
        {
            if (nBytes <= 0) return new byte[0];
            var pOut = new byte[nBytes];
            for (var i = 0; i < nBytes; i++)
                pOut[i] = (byte)ReadBits(8);
            return pOut;
        }

        public uint ReadVarInt()
        {
            uint nValue = ReadBits(7);
            if (ReadBits(1) == 0) return nValue;

            nValue |= ReadBits(3) << 7;
            if (ReadBits(1) == 0) return nValue;

            uint nBit = 0x400;
            while (true)
            {
                if (ReadBits(1) != 0) nValue |= nBit;
                nBit <<= 1;
                if (ReadBits(1) == 0) break;
            }
            return nValue;
        }

        /// <summary>0x10034651 ReadString: 8-bit chars until NUL; maxLen includes the NUL slot.</summary>
        public string ReadString(int nMaxLen = 1024)
        {
            var pChars = new List<byte>();
            for (var i = 0; i < nMaxLen; i++)
            {
                var b = (byte)ReadBits(8);
                if (b == 0) break;
                pChars.Add(b);
            }
            var pArr = pChars.ToArray();
            return System.Text.Encoding.Default.GetString(pArr);
        }
    }
}
