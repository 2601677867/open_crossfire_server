using System;
using System.Collections.Generic;
using System.Text;

namespace cf_hostsrv.Net
{
    /// <summary>
    ///     Wire framing shared by the 1.0 GameMgmtServer link (cf_gms) and the 1.0 game host:
    ///     0xF1 | u16 bodyLen | first | second | third | body[bodyLen] | 0xF2  (total = bodyLen + 7).
    ///     All integers are little-endian.
    /// </summary>
    internal static class CPacketCodec
    {
        public const byte START_BYTE = 0xF1;
        public const byte END_BYTE = 0xF2;
        public const int HEADER_SIZE = 6;
        public const int OVERHEAD = 7;

        public static byte[] Build(byte first, byte second, byte third, byte[] body)
        {
            var nLen = body == null ? 0 : body.Length;
            var frame = new byte[nLen + OVERHEAD];
            frame[0] = START_BYTE;
            frame[1] = (byte) (nLen & 0xFF);
            frame[2] = (byte) ((nLen >> 8) & 0xFF);
            frame[3] = first;
            frame[4] = second;
            frame[5] = third;
            if (nLen > 0) Buffer.BlockCopy(body, 0, frame, HEADER_SIZE, nLen);
            frame[frame.Length - 1] = END_BYTE;
            return frame;
        }

        /// <summary>Pop every complete frame out of buf. Malformed bytes are skipped one at a time.</summary>
        public static List<CFrame> Extract(List<byte> buf)
        {
            var frames = new List<CFrame>();
            while (buf.Count >= OVERHEAD)
            {
                if (buf[0] != START_BYTE)
                {
                    buf.RemoveAt(0);
                    continue;
                }

                var nLen = buf[1] | (buf[2] << 8);
                if (buf.Count < nLen + OVERHEAD) break;

                var body = new byte[nLen];
                if (nLen > 0) buf.CopyTo(HEADER_SIZE, body, 0, nLen);
                frames.Add(new CFrame
                {
                    First = buf[3],
                    Second = buf[4],
                    Third = buf[5],
                    Body = body
                });
                buf.RemoveRange(0, nLen + OVERHEAD);
            }

            return frames;
        }

        public static string Hex(byte[] data, int count)
        {
            if (data == null) return "";
            var n = Math.Min(count, data.Length);
            var sb = new StringBuilder(n * 3);
            for (var i = 0; i < n; i++) sb.Append(data[i].ToString("X2")).Append(' ');
            return sb.ToString().TrimEnd();
        }
    }

    internal sealed class CFrame
    {
        public byte First;
        public byte Second;
        public byte Third;
        public byte[] Body;
    }

    /// <summary>Little-endian field accessors with bounds checks (return 0 when out of range).</summary>
    internal static class CByteOrder
    {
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

        public static void WriteU16(byte[] b, int o, int v)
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
    }
}
