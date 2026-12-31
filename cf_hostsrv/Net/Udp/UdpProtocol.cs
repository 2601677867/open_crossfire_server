using System;
using System.Collections.Generic;
using System.Text;

namespace cf_hostsrv.Net.Udp
{
    /// <summary>
    ///     Bit-level definitions of the 1.0 CUDPDriver wire protocol (server.dll 0x10049000..0x10051c00).
    ///
    ///     Connected datagram (UDP payload):
    ///       [8 bits checksum8][frame bit stream]
    ///       checksum8 = xor-fold of the four bytes of CRC32(frameBytes), frameBytes zero padded to a byte.
    ///
    ///     Frame bit stream (LSB-first, written by CUDPDriver::Update 0x1004f7fb):
    ///       bit  hasAckBlock
    ///         if 1: bit kind (0 = ack+sack, 1 = 8-bit ctrl value)
    ///               kind 0: 13 bits ackSeq, 1 bit hasSack, if hasSack 8 bits sackMask
    ///               kind 1: 8 bits value
    ///       bit  hasGuaranteedBlock
    ///         if 1: 13 bits seq, 1 bit lastChunkIncomplete,
    ///               repeated chunks: varint len, len bytes, bit moreChunks(1 = another chunk follows),
    ///               terminated by a 0 bit (or varint 0 + bit 1)
    ///       bit  hasUnguaranteedBlock
    ///         if 1: repeated [varint len][len bytes], terminated by varint 0 or end of stream.
    ///
    ///     Unconnected datagram (no checksum, no frame wrapper):
    ///       32 bits magic 0x9919D9C7, 3 bits type, type specific body.
    ///         type 0 (client -> server, session confirm): 16-byte session key, 8-bit id
    ///                server reply: magic, 3 bits = 1, 1 bit ok, [NUL-terminated string][8-bit echo][1-bit flag0][8 bits flag1]
    ///         type 2 (client -> server, connect request): 16-byte session key, 32-bit client nonce
    ///                server reply: magic, 3 bits = 3, 1 bit accepted, [1 bit retry-later when refused]
    ///         type 4 (ping): 24-bit token
    ///                server reply: magic, 3 bits = 5, 24-bit echo
    ///         type 5 (ping reply / connect accepted received by a connecting peer)
    /// </summary>
    internal static class CUdpProtocol
    {
        public const uint MAGIC = 0x9919D9C7u;
        public const int DEFAULT_PORT = 0x6CF0; // 27888
        public const int MAX_FRAME_BITS = 0x2260; // 8800 bits = 1100 bytes, hard frame budget in 0x1004c087/0x1004f3a2
        public const int WINDOW = 8; // 8 out-of-order slots / sack bits
        public const int SEQ_MASK = 0x1FFF;

        // ---- checksum --------------------------------------------------------------

        private static uint[] s_pCrcTable;

        private static uint[] GetCrcTable()
        {
            if (s_pCrcTable != null) return s_pCrcTable;
            var pTable = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                var c = i;
                for (var k = 0; k < 8; k++)
                    c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                pTable[i] = c;
            }
            s_pCrcTable = pTable;
            return pTable;
        }

        /// <summary>0x10034877: table driven CRC32, init 0xFFFFFFFF, final xor.</summary>
        public static uint Crc32(byte[] pData, int nOffset, int nCount)
        {
            var pTable = GetCrcTable();
            var crc = 0xFFFFFFFFu;
            for (var i = 0; i < nCount; i++)
                crc = pTable[(crc ^ pData[nOffset + i]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        public static uint Crc32(byte[] pData)
        {
            return Crc32(pData, 0, pData.Length);
        }

        /// <summary>0x1004937d: xor of the four CRC32 bytes.</summary>
        public static byte Checksum8(byte[] pFrameBytes)
        {
            var crc = Crc32(pFrameBytes, 0, pFrameBytes.Length);
            return (byte)((crc & 0xFF) ^ ((crc >> 8) & 0xFF) ^ ((crc >> 16) & 0xFF) ^ ((crc >> 24) & 0xFF));
        }

        // ---- connected frame structures -------------------------------------------

        public sealed class CUdpFrame
        {
            public bool HasAckBlock;
            public int AckKind; // 0 = ack + sack, 1 = ctrl byte
            public int AckSeq;
            public bool HasSack;
            public int SackMask;
            public byte CtrlValue;

            public bool HasGuaranteed;
            public int GuarSeq;
            public bool GuarTailIncomplete;
            public List<byte[]> GuarChunks = new List<byte[]>();

            public bool HasUnguaranteed;
            public List<byte[]> UnguarMessages = new List<byte[]>();
        }

        /// <summary>Encode a frame into the full connected datagram (checksum byte + frame bits).</summary>
        public static byte[] EncodeDatagram(CUdpFrame pFrame)
        {
            var pBits = new BitWriter();
            pBits.WriteBit(pFrame.HasAckBlock);
            if (pFrame.HasAckBlock)
            {
                if (pFrame.AckKind == 1)
                {
                    pBits.WriteBit(true);
                    pBits.WriteBits(8, pFrame.CtrlValue);
                }
                else
                {
                    pBits.WriteBit(false);
                    pBits.WriteBits(13, (uint)(pFrame.AckSeq & SEQ_MASK));
                    pBits.WriteBit(pFrame.HasSack);
                    if (pFrame.HasSack) pBits.WriteBits(8, (uint)(pFrame.SackMask & 0xFF));
                }
            }

            pBits.WriteBit(pFrame.HasGuaranteed);
            if (pFrame.HasGuaranteed)
            {
                pBits.WriteBits(13, (uint)(pFrame.GuarSeq & SEQ_MASK));
                pBits.WriteBit(pFrame.GuarTailIncomplete);
                var n = pFrame.GuarChunks.Count;
                for (var i = 0; i < n; i++)
                {
                    var pChunk = pFrame.GuarChunks[i];
                    pBits.WriteVarInt((uint)pChunk.Length);
                    pBits.WriteBytes(pChunk);
                    pBits.WriteBit(i < n - 1); // 1 = another chunk follows in this frame
                }
                pBits.WriteBit(false); // terminator: last chunk of the frame
            }

            pBits.WriteBit(pFrame.HasUnguaranteed);
            if (pFrame.HasUnguaranteed)
            {
                foreach (var pMsg in pFrame.UnguarMessages)
                {
                    pBits.WriteVarInt((uint)pMsg.Length);
                    pBits.WriteBytes(pMsg);
                }
            }

            var pFrameBytes = pBits.ToArray();
            var pOut = new byte[pFrameBytes.Length + 1];
            pOut[0] = Checksum8(pFrameBytes);
            Buffer.BlockCopy(pFrameBytes, 0, pOut, 1, pFrameBytes.Length);
            return pOut;
        }

        /// <summary>Decode a connected datagram; returns null when the checksum does not match.</summary>
        public static CUdpFrame DecodeDatagram(byte[] pDatagram, int nLength)
        {
            if (pDatagram == null || nLength < 2) return null;
            var nPayload = nLength - 1;
            var nBits = nPayload * 8;
            var pReader = new BitReader(pDatagram, nLength * 8);
            var nChecksum = (byte)pReader.ReadBits(8);

            // checksum is computed over the payload bytes exactly as transmitted
            var pPayload = new byte[nPayload];
            Buffer.BlockCopy(pDatagram, 1, pPayload, 0, nPayload);
            if (Checksum8(pPayload) != nChecksum) return null;

            var nPayloadBits = nBits;
            var pR = new BitReader(pPayload, nPayloadBits);
            var pFrame = new CUdpFrame();

            pFrame.HasAckBlock = pR.ReadBit();
            if (pFrame.HasAckBlock)
            {
                pFrame.AckKind = (int)pR.ReadBits(1);
                if (pFrame.AckKind == 1)
                {
                    pFrame.CtrlValue = (byte)pR.ReadBits(8);
                }
                else
                {
                    pFrame.AckSeq = (int)pR.ReadBits(13);
                    pFrame.HasSack = pR.ReadBit();
                    if (pFrame.HasSack) pFrame.SackMask = (int)pR.ReadBits(8);
                }
            }

            pFrame.HasGuaranteed = pR.ReadBit();
            if (pFrame.HasGuaranteed)
            {
                pFrame.GuarSeq = (int)pR.ReadBits(13);
                pFrame.GuarTailIncomplete = pR.ReadBit();
                while (!pR.AtEnd)
                {
                    var nLen = (int)pR.ReadVarInt();
                    if (nLen == 0)
                    {
                        if (pR.ReadBit()) break; // varint 0 + bit 1 terminates
                        continue;
                    }
                    if (pR.RemainBits < nLen * 8) break;
                    var pChunk = pR.ReadBytes(nLen);
                    pFrame.GuarChunks.Add(pChunk);
                    if (!pR.ReadBit()) break; // 0 = last chunk of the frame
                }
            }

            pFrame.HasUnguaranteed = pR.ReadBit();
            if (pFrame.HasUnguaranteed)
            {
                while (!pR.AtEnd)
                {
                    var nLen = (int)pR.ReadVarInt();
                    if (nLen == 0) break;
                    if (pR.RemainBits < nLen * 8) break;
                    pFrame.UnguarMessages.Add(pR.ReadBytes(nLen));
                }
            }

            return pFrame;
        }

        // ---- unconnected (handshake) messages --------------------------------------

        public sealed class CHandshake
        {
            public int Type;
            public byte[] Key;      // type 0 / 2: 16-byte session key
            public int Id8;         // type 0: 8-bit id
            public uint Nonce;      // type 2: 32-bit client nonce
            public int Token24;     // type 4: 24-bit token
        }

        public static bool TryDecodeHandshake(byte[] pDatagram, int nLength, out CHandshake pHs)
        {
            pHs = null;
            if (pDatagram == null || nLength < 4) return false;
            // peek magic
            if (pDatagram.Length < nLength) nLength = pDatagram.Length;
            var pPeek = new byte[nLength];
            Buffer.BlockCopy(pDatagram, 0, pPeek, 0, nLength);
            var pR = new BitReader(pPeek);
            var nM = pR.ReadBits(32);
            if (nM != MAGIC) return false;

            var pMsg = new CHandshake();
            pMsg.Type = (int)pR.ReadBits(3);
            switch (pMsg.Type)
            {
                case 0:
                    if (pR.RemainBits < 128) return false;
                    pMsg.Key = pR.ReadBytes(16);
                    pMsg.Id8 = (int)pR.ReadBits(8);
                    break;
                case 2:
                    if (pR.RemainBits < 128) return false;
                    pMsg.Key = pR.ReadBytes(16);
                    pMsg.Nonce = pR.ReadBits(32);
                    break;
                case 4:
                    pMsg.Token24 = (int)pR.ReadBits(24);
                    break;
                case 5:
                    pMsg.Token24 = (int)pR.ReadBits(24);
                    break;
                default:
                    return false;
            }
            pHs = pMsg;
            return true;
        }

        private static byte[] FinishHandshake(BitWriter pBits)
        {
            // unconnected datagrams are the raw bits of the message, no checksum prefix
            return pBits.ToArray();
        }

        /// <summary>type 3: connect accepted (magic + 3 bits = 3 + 1 bit ok [+1 bit "retry" when refused]).</summary>
        public static byte[] BuildConnectReply(bool bAccepted, bool bBusy = false)
        {
            var p = new BitWriter();
            p.WriteBits(32, MAGIC);
            p.WriteBits(3, 3);
            p.WriteBit(bAccepted);
            if (!bAccepted) p.WriteBit(bBusy);
            return FinishHandshake(p);
        }

        /// <summary>type 1: session confirm reply (magic + 3 bits = 1 + 1 bit ok [+ string, echo, flags]).</summary>
        public static byte[] BuildSessionReply(bool bOk, string szQuery, int nEcho8, bool bFlag0, byte nFlag1)
        {
            var p = new BitWriter();
            p.WriteBits(32, MAGIC);
            p.WriteBits(3, 1);
            p.WriteBit(bOk);
            if (bOk)
            {
                p.WriteString(szQuery);
                p.WriteBits(8, (uint)(nEcho8 & 0xFF));
                p.WriteBit(bFlag0);
                p.WriteBits(8, nFlag1);
            }
            return FinishHandshake(p);
        }

        /// <summary>type 5: ping reply (magic + 3 bits = 5 + 24-bit echo).</summary>
        public static byte[] BuildPingReply(int nToken24)
        {
            var p = new BitWriter();
            p.WriteBits(32, MAGIC);
            p.WriteBits(3, 5);
            p.WriteBits(24, (uint)(nToken24 & 0xFFFFFF));
            return FinishHandshake(p);
        }

        public static string HexDump(byte[] pData, int nMax = 96)
        {
            if (pData == null) return "(null)";
            var n = Math.Min(pData.Length, nMax);
            var sb = new StringBuilder();
            for (var i = 0; i < n; i++) sb.Append(pData[i].ToString("x2")).Append(' ');
            if (pData.Length > n) sb.Append("...");
            return sb.ToString();
        }
    }
}
