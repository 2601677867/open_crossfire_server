using System;

namespace cf_gms.Util
{
    /// <summary>
    ///     0-class packet block cipher of GameMgmtServer.exe (static model of 0x420800 / 0x4227F0)
    ///     plus the RFC 1071 Internet checksum used by the 0-class wrapper (0x407CD0).
    ///
    ///     0x420800 decrypt_block(ptr16, keyptr): 128-bit block, 16 alternating F-rounds.
    ///     0x4227F0 decrypt(buf, len, keyptr): loops 16-byte blocks, keyptr==0 selects 0x454158.
    ///     0x4206F0 init_key() writes KEY_SEEDS twice into 0x454158, but has NO caller in the image,
    ///     and 0x454158 lives in an uninitialised .data page, so the round keys are all zero at run
    ///     time. They are kept as a zero array here, exactly like the loaded process image.
    /// </summary>
    internal static class CGmsBlockCipher
    {
        // 0x4206F0 dword immediates (documentation only; never installed because 0x4206F0 has no caller).
        private static readonly uint[] s_KeySeeds =
        {
            0x00072125u, 0x00088E31u, 0x000A443Bu, 0x000C51EBu,
            0x000EC8C1u, 0x0011BDBFu, 0x00154A3Fu, 0x00198C4Fu,
            0x001EA867u, 0x0024CA19u, 0x002C25C1u, 0x0034FA1Bu,
            0x003F928Fu, 0x004C4987u, 0x005B8B6Fu, 0x006DDA89u
        };

        // Runtime content of 0x454158: 32 dwords, all zero. 0x4206F0 is the only writer of
        // this table and it has no caller anywhere in .text; the table sits in the zero-filled
        // tail of .data (raw size 0x4000 < virtual size 0xe048), so the loaded image holds 0.
        private static readonly uint[] s_RoundKeys = new uint[32];

        // What 0x4206F0 would have written (KEY_SEEDS twice). Only used by SelfTest to prove the
        // round function itself against the x86-emulated vectors; NOT active at runtime.
        private static readonly uint[] s_SeedRoundKeys = BuildSeedKeys();

        private static uint[] BuildSeedKeys()
        {
            var keys = new uint[32];
            for (var i = 0; i < 32; i++) keys[i] = s_KeySeeds[i % 16];
            return keys;
        }

        private static uint BSwap32(uint v)
        {
            return (v >> 24) | ((v >> 8) & 0x0000FF00u) | ((v << 8) & 0x00FF0000u) | (v << 24);
        }

        private static uint T(uint x)
        {
            return CGmsTables.T0[x & 0xFFu] ^
                   CGmsTables.T1[(x >> 8) & 0xFFu] ^
                   CGmsTables.T2[(x >> 16) & 0xFFu] ^
                   CGmsTables.T3[(x >> 24) & 0xFFu];
        }

        // One Feistel F-round: A = sa ^ rk0, B = sb ^ rk1, t = T(A^B), A += t,
        // t2 = T(A), t3 = T(t + t2), out = (t2 + t3, t3)  (all u32 modulo 2^32).
        private static void Round(uint sa, uint sb, uint rk0, uint rk1, out uint o0, out uint o1)
        {
            var a = sa ^ rk0;
            var b = sb ^ rk1;
            var t = T(a ^ b);
            a = unchecked(a + t);
            var t2 = T(a);
            var t3 = T(unchecked(t + t2));
            o0 = unchecked(t2 + t3);
            o1 = t3;
        }

        /// <summary>0x420800: decrypt one 16-byte block in place (runtime key table 0x454158).</summary>
        public static void DecryptBlock(byte[] buffer, int offset)
        {
            DecryptBlockWithKeys(buffer, offset, s_RoundKeys);
        }

        private static void DecryptBlockWithKeys(byte[] buffer, int offset, uint[] keys)
        {
            var s0 = BSwap32(BitConverter.ToUInt32(buffer, offset));
            var s1 = BSwap32(BitConverter.ToUInt32(buffer, offset + 4));
            var s2 = BSwap32(BitConverter.ToUInt32(buffer, offset + 8));
            var s3 = BSwap32(BitConverter.ToUInt32(buffer, offset + 12));

            for (var i = 0; i < 16; i++)
            {
                var rk = 30 - 2 * i;
                if ((i & 1) == 0)
                {
                    Round(s2, s3, keys[rk], keys[rk + 1], out var x, out var y);
                    s0 ^= x;
                    s1 ^= y;
                }
                else
                {
                    Round(s0, s1, keys[rk], keys[rk + 1], out var x, out var y);
                    s2 ^= x;
                    s3 ^= y;
                }
            }

            // Final half swap, byte-swapped back to little endian.
            var o0 = BSwap32(s2);
            var o1 = BSwap32(s3);
            var o2 = BSwap32(s0);
            var o3 = BSwap32(s1);
            Buffer.BlockCopy(BitConverter.GetBytes(o0), 0, buffer, offset, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(o1), 0, buffer, offset + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(o2), 0, buffer, offset + 8, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(o3), 0, buffer, offset + 12, 4);
        }

        /// <summary>0x4227F0: decrypt whole 16-byte blocks; a trailing partial block is left untouched.</summary>
        public static void Decrypt(byte[] buffer, int offset, int length)
        {
            var end = offset + length;
            for (var p = offset; p + 16 <= end; p += 16)
                DecryptBlock(buffer, p);
        }

        /// <summary>
        ///     0x407CD0: 16-bit Internet checksum (RFC 1071) over the buffer.
        ///     u16 LE words summed, odd trailing byte added as low byte, carry folded twice, complemented.
        /// </summary>
        public static ushort InternetChecksum(byte[] buffer, int offset, int length)
        {
            uint sum = 0;
            var i = 0;
            for (; i + 1 < length; i += 2)
                sum += (uint) (buffer[offset + i] | (buffer[offset + i + 1] << 8));
            if (i < length)
                sum += buffer[offset + i];

            while ((sum >> 16) != 0)
                sum = (sum & 0xFFFFu) + (sum >> 16);

            return (ushort) ~sum;
        }

        /// <summary>
        ///     Self test of the round function and tables.
        ///       - With the 0x4206F0 seed table: the three vectors produced by x86emu_blk.py
        ///         (an interpreter run of 0x420800 itself).
        ///       - With the runtime zero table: the same three inputs, whose outputs match
        ///         gms_block_cipher.py with rk = [0]*32.
        ///     Returns true when every vector matches.
        /// </summary>
        public static bool SelfTest(out string detail)
        {
            var ok = true;
            detail = "";

            var v1 = new byte[16];
            for (var i = 0; i < 16; i++) v1[i] = (byte) i;
            var v2 = new byte[16];
            var v3 = new byte[16];
            for (var i = 0; i < 16; i++) v3[i] = (byte) (0x10 + i);

            Check("seed:000102..0F", v1, "8eaea4a6af7c1913fa55b028a7163f8f", s_SeedRoundKeys, ref ok, ref detail);
            Check("seed:00x16", v2, "7bb72d134b19791dbcc8186e085fbe8e", s_SeedRoundKeys, ref ok, ref detail);
            Check("seed:101112..1F", v3, "897e6e49d94918aa67155c16c37a9ffd", s_SeedRoundKeys, ref ok, ref detail);

            Check("zero:000102..0F", v1, "ad3f3cd610c4f1fe451f92c8b3c8f8e5", s_RoundKeys, ref ok, ref detail);
            Check("zero:00x16", v2, "ab9b38cb8138c2d40ee8bb02bc54a1e3", s_RoundKeys, ref ok, ref detail);
            Check("zero:101112..1F", v3, "1fc0d5e4fe2db4022a5d21b4015e5874", s_RoundKeys, ref ok, ref detail);
            return ok;
        }

        private static void Check(string name, byte[] input, string expectHex, uint[] keys, ref bool ok, ref string detail)
        {
            var block = new byte[16];
            Buffer.BlockCopy(input, 0, block, 0, 16);
            DecryptBlockWithKeys(block, 0, keys);
            var got = BitConverter.ToString(block).Replace("-", "").ToLowerInvariant();
            var pass = got == expectHex;
            if (!pass) ok = false;
            detail += string.Format(" {0}:{1}", name, pass ? "OK" : "FAIL(got=" + got + ")");
        }
    }
}
