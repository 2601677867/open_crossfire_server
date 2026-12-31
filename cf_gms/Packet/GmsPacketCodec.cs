using System;
using cf_gms.Log;
using cf_gms.Socket;
using cf_gms.Util;
using Network.Packet;
using Network.Server;

namespace cf_gms.Packet
{
    internal sealed class CZeroClassInfo
    {
        public bool Valid;
        public int CipherLength;
        public ushort InnerLength;
        public ushort Checksum;
        public ushort CalcChecksum;
        public byte[] Plain;
    }

    /// <summary>
    ///     Wire framing helper: replacement for CPacket validator 0x407FC0, the 0-class unwrap
    ///     0x407C20 and the send helper 0x404650.
    /// </summary>
    internal static class CGmsPacketCodec
    {
        /// <summary>
        ///     0x407FC0: validate a wire frame.
        ///     Returns 1 = valid, 0 = too short / truncated (Gutless), -1 = invalid (bad start byte,
        ///     oversized length, bad end byte on a non-zero class packet).
        /// </summary>
        public static int ValidateFrame(byte[] frame)
        {
            if (frame == null || frame.Length < 1) return -1;
            if (frame[0] != 0xF1) return -1;

            if (frame.Length < 3) return 0;

            var wSize = BitConverter.ToUInt16(frame, 1);
            if (wSize > CGmsProtocol.MAX_BODY_SIZE) return -1;

            if (frame.Length < CGmsProtocol.OVERHEAD) return 0;
            if (wSize + CGmsProtocol.OVERHEAD > frame.Length) return 0;

            var first = frame[3];
            var second = frame[4];
            // 0-class / second==0 frames are allowed to carry a non-F2 trailer (encrypted wrapper).
            if (frame[6 + wSize] != 0xF2 && first != 0 && second != 0)
                return 0;

            return 1;
        }

        public static bool TryParse(byte[] frame, out CGmsPacket packet, out int validState)
        {
            packet = null;
            validState = ValidateFrame(frame);
            if (validState != 1) return false;

            var wSize = BitConverter.ToUInt16(frame, 1);
            var body = new byte[wSize];
            Buffer.BlockCopy(frame, CGmsProtocol.HEADER_SIZE, body, 0, wSize);

            packet = new CGmsPacket
            {
                Frame = frame,
                First = frame[3],
                Second = frame[4],
                Third = frame[5],
                Body = body
            };
            return true;
        }

        /// <summary>
        ///     0x407C20: unwrap a First=0 Second=0 encrypted frame.
        ///     Layout: F1 | outer_len(2) | 00 00 00 | cipher[total-10] | inner_len(2) | checksum(2)
        ///       - cipher is decrypted with the fixed-key 128-bit block cipher (0x4227F0)
        ///       - checksum is RFC 1071 over decrypt(cipher) ++ inner_len (total-8 bytes from obj+0xA)
        ///       - on success the binary copies inner_len into the header length field and clears the
        ///         4 trailer bytes; the frame never reaches a business handler (OnNetworkMsg returns
        ///         len+7 from its default branch for First=0).
        /// </summary>
        public static CZeroClassInfo UnwrapZeroClass(byte[] frame)
        {
            var info = new CZeroClassInfo();
            var total = frame.Length;
            var cipherLen = total - 10;
            if (cipherLen < 0 || (cipherLen % 16) != 0)
                return info;

            var plain = new byte[cipherLen];
            Buffer.BlockCopy(frame, CGmsProtocol.HEADER_SIZE, plain, 0, cipherLen);
            CGmsBlockCipher.Decrypt(plain, 0, cipherLen);
            info.Plain = plain;
            info.CipherLength = cipherLen;

            info.InnerLength = BitConverter.ToUInt16(frame, total - 4);
            info.Checksum = BitConverter.ToUInt16(frame, total - 2);

            var checkBuf = new byte[cipherLen + 2];
            Buffer.BlockCopy(plain, 0, checkBuf, 0, cipherLen);
            checkBuf[cipherLen] = frame[total - 4];
            checkBuf[cipherLen + 1] = frame[total - 3];
            info.CalcChecksum = CGmsBlockCipher.InternetChecksum(checkBuf, 0, checkBuf.Length);
            info.Valid = info.CalcChecksum == info.Checksum;
            return info;
        }

        /// <summary>
        ///     0x404650: build a CPacket with the given classes/body and send it to a user context.
        /// </summary>
        public static unsafe bool Send(IUserTokenBase token, byte first, byte second, byte third, byte[] body)
        {
            if (token == null) return false;

            var packet = new CPacket();
            packet.SetFirstClass(first);
            packet.SetSecondClass(second);
            packet.SetThirdClass(third);

            if (body == null || body.Length == 0)
            {
                packet.CopyToUserDataArea(null);
            }
            else
            {
                fixed (byte* p = body)
                {
                    packet.CopyToUserDataArea((IntPtr) p, (ushort) body.Length);
                }
            }

            var result = CServer.SendMessage(token, packet);
            if (!result)
                CServerLog.GetLogger().debug(
                    "[CGmsPacketCodec::Send] SendMessage failed cls={0}/{1}/{2} len={3}",
                    first, second, third, body == null ? 0 : body.Length);
            return result;
        }

        public static byte[] BuildBody(int size)
        {
            return new byte[size];
        }

        public static void WriteUInt16(byte[] buffer, int offset, ushort value)
        {
            buffer[offset] = (byte) (value & 0xFF);
            buffer[offset + 1] = (byte) (value >> 8);
        }

        public static void WriteInt16(byte[] buffer, int offset, short value)
        {
            WriteUInt16(buffer, offset, unchecked((ushort) value));
        }

        public static void WriteUInt32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte) (value & 0xFF);
            buffer[offset + 1] = (byte) ((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte) ((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte) ((value >> 24) & 0xFF);
        }

        public static void WriteInt32(byte[] buffer, int offset, int value)
        {
            WriteUInt32(buffer, offset, unchecked((uint) value));
        }
    }
}
