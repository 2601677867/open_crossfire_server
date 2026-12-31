using System;
using System.Collections.Generic;

namespace cf_hostsrv.Net.Udp.GameProto
{
    // Hand-written Read + symmetric Write for the 8 loop-containing GAMEPROTO parse functions.
    // Every field offset / loop bound / branch below was verified line-by-line against Object.dll 1.0.
    // Field names use decimal byte offsets (F_<off>) matching GameProtoMessages.g.cs convention.

    // ------------------------------------------------------------------
    // 1) MSG 119 MSG_CS_CLIENT_RESUME_INFO  (parse 0x1006d2c0, write 0x1006d390)
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_CLIENT_RESUME_INFO : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 119; } }
        public uint F_24, F_25; // +0x18 byte, +0x19 byte
        public readonly uint[] A_20 = new uint[8];  // u16 at +0x20 + 2*i
        public readonly uint[] A_30 = new uint[8];  // bool at +0x30 + i
        public readonly uint[] A_38 = new uint[8];  // u32 at +0x38 + 4*i
        public readonly uint[] A_58 = new uint[8];  // u32 at +0x58 + 4*i
        public readonly uint[] A_78 = new uint[8];  // u32 at +0x78 + 4*i

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            F_25 = r.ReadBits(8) & 0xFFu;
            for (int i = 0; i < 8; i++)
            {
                A_20[i] = r.ReadBits(16) & 0xFFFFu;
                A_30[i] = r.ReadBits(1) != 0 ? 1u : 0u;
                A_38[i] = r.ReadBits(32);
                A_58[i] = r.ReadBits(32);
                A_78[i] = r.ReadBits(32);
            }
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            w.WriteBits(8, F_25);
            for (int i = 0; i < 8; i++)
            {
                w.WriteBits(16, A_20[i]);
                w.WriteBits(1, A_30[i] != 0 ? 1u : 0u);
                w.WriteBits(32, A_38[i]);
                w.WriteBits(32, A_58[i]);
                w.WriteBits(32, A_78[i]);
            }
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }
    }

    // ------------------------------------------------------------------
    // 2) MSG 120 MSG_CS_WEAR_SACK_REQ  (parse 0x1006d500, write 0x1006d580)
    //    F_19 = count of NUL strings (maxLen=16 each), starting at +0x1A stride 16.
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_WEAR_SACK_REQ : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 120; } }
        public uint F_24, F_25;
        public readonly List<string> S_1A = new List<string>();

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            F_25 = r.ReadBits(8) & 0xFFu;
            S_1A.Clear();
            for (int i = 0; i < F_25; i++)
                S_1A.Add(r.ReadString(16));
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            w.WriteBits(8, F_25);
            for (int i = 0; i < F_25; i++)
                w.WriteString(i < S_1A.Count ? S_1A[i] : string.Empty);
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }
    }

    // ------------------------------------------------------------------
    // 3) MSG 157 MSG_CS_DAMAGE_CALCULATION_RESULT  (parse 0x1006db40)
    //    count = F_25; inner counts at +0x1A (8 max); u16 table at +0x22 indexed (j + 4*i).
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_DAMAGE_CALCULATION_RESULT : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 157; } }
        public uint F_24, F_25;
        public readonly uint[] B_1A = new uint[8];
        public readonly uint[] U_22 = new uint[32];

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            F_25 = r.ReadBits(8) & 0xFFu;
            for (int i = 0; i < F_25 && i < 8; i++)
                B_1A[i] = r.ReadBits(8) & 0xFFu;
            for (int i = 0; i < F_25 && i < 8; i++)
            {
                for (int j = 0; j < B_1A[i] && j < 4; j++)
                    U_22[j + i * 4] = r.ReadBits(16) & 0xFFFFu;
            }
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            w.WriteBits(8, F_25);
            for (int i = 0; i < F_25 && i < 8; i++)
                w.WriteBits(8, B_1A[i]);
            for (int i = 0; i < F_25 && i < 8; i++)
            {
                for (int j = 0; j < B_1A[i] && j < 4; j++)
                    w.WriteBits(16, U_22[j + i * 4]);
            }
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }
    }

    // ------------------------------------------------------------------
    // 4) MSG 290 MSG_CS_HACK_PARAM  (parse 0x1006ed50, write 0x1006edd0)
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_HACK_PARAM : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 290; } }
        public uint F_24;
        public readonly uint[] A_28 = new uint[2]; // 2 dwords at +0x1C, +0x20

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            for (int i = 0; i < 2; i++) A_28[i] = r.ReadBits(32);
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            for (int i = 0; i < 2; i++) w.WriteBits(32, A_28[i]);
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }
    }

    // ------------------------------------------------------------------
    // 5) MSG 321 MSG_CS_EDITHACK_CHECK  (parse 0x1006fdf0, write 0x1006ff30)
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_EDITHACK_CHECK : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 321; } }
        public uint F_24, F_26, F_28, F_157; // F_157 = byte at +0x9D (157)
        public readonly List<string> S_1D = new List<string>();
        public readonly uint[] W_9E = new uint[256];
        public readonly uint[] W_DA = new uint[7];

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            F_26 = r.ReadBits(16) & 0xFFFFu;
            F_28 = r.ReadBits(8) & 0xFFu;
            S_1D.Clear();
            for (int i = 0; i < F_28; i++)
                S_1D.Add(r.ReadString(16));
            F_157 = r.ReadBits(8) & 0xFFu;
            for (int i = 0; i < F_157; i++)
                W_9E[i] = r.ReadBits(16) & 0xFFFFu;
            for (int i = 0; i < 7; i++)
                W_DA[i] = r.ReadBits(16) & 0xFFFFu;
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            w.WriteBits(16, F_26);
            w.WriteBits(8, F_28);
            for (int i = 0; i < F_28; i++)
                w.WriteString(i < S_1D.Count ? S_1D[i] : string.Empty);
            w.WriteBits(8, F_157);
            for (int i = 0; i < F_157; i++)
                w.WriteBits(16, W_9E[i]);
            for (int i = 0; i < 7; i++)
                w.WriteBits(16, W_DA[i]);
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }
    }

    // ------------------------------------------------------------------
    // 6) MSG 27 MSG_CS_CLIENTFIRE  (parse 0x100735a0)
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_CLIENTFIRE : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 27; } }
        public uint F_24, F_26;
        public uint F_28, F_32, F_36;       // +0x1C..+0x24 raw 3-float (96b ReadBytes)
        public uint F_40, F_44, F_48;       // +0x28..+0x30 vecA
        public readonly uint[] B_34 = new uint[8]; // per-group counts at +0x34 + i
        public readonly uint[] V_B = new uint[96]; // byte offset 12*(j + 4*i + 5)  -> (k*3 + c)
        public readonly uint[] V_A = new uint[96]; // byte offset 12*(j + 4*i + 37) -> (k*3 + c)
        public readonly uint[] B_828 = new uint[32];  // byte at 0x33C + 4*i + j (use flat 4*i+j below)
        public readonly uint[] B_33C_idx = new uint[32];
        public readonly uint[] U_35C = new uint[32];
        public readonly uint[] U_3DC = new uint[32];
        public readonly uint[] U_41C = new uint[32];

        public uint F_49C, F_49D, F_49E, F_4A2, F_4A4, F_4A8, F_4A0, F_4A9;
        public uint F_4AC, F_4B0, F_4B4, F_4B8, F_4BC, F_4C0, F_4C4, F_4C8, F_4CC, F_4D0, F_4D4, F_4D8, F_4DC;
        public readonly uint[] Q_4E0 = new uint[48]; // 16 x vec3 from ReadBytes(96) at +0x4E0
        public uint F_5A0, F_5A1, F_5A4, F_5A8, F_5AC, F_5B0;

        private const int K_VEC_RAW_BASE = 50000; // unique RawVec keys for inner vectors

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            F_26 = r.ReadBits(16) & 0xFFFFu;
            var raw = r.ReadRawDwords(0x60);
            F_28 = raw[0]; F_32 = raw[1]; F_36 = raw[2];
            var va = r.ReadVecA(); RawVec[1] = r.LastRawVec;
            F_40 = va[0]; F_44 = va[1]; F_48 = va[2];

            for (int i = 0; i < F_24 && i < 8; i++)
            {
                B_34[i] = r.ReadBits(8) & 0xFFu;
                for (int j = 0; j < B_34[i] && j < 4; j++)
                {
                    int k = j + 4 * i;
                    var vb = r.ReadVecB(); RawVec[K_VEC_RAW_BASE + k * 2] = r.LastRawVec;
                    V_B[k * 3] = vb[0]; V_B[k * 3 + 1] = vb[1]; V_B[k * 3 + 2] = vb[2];
                    var va2 = r.ReadVecA(); RawVec[K_VEC_RAW_BASE + k * 2 + 1] = r.LastRawVec;
                    V_A[k * 3] = va2[0]; V_A[k * 3 + 1] = va2[1]; V_A[k * 3 + 2] = va2[2];
                    B_33C_idx[k] = r.ReadBits(8) & 0xFFu;
                    U_35C[k] = r.ReadObjRef();
                    U_3DC[k] = r.ReadBits(16) & 0xFFFFu;
                    U_41C[k] = r.ReadBits(8) & 0xFFu;
                }
            }

            F_49C = r.ReadBits(1) != 0 ? 1u : 0u;
            F_49D = r.ReadBits(8) & 0xFFu;
            F_49E = r.ReadBits(1) != 0 ? 1u : 0u;
            F_4A2 = r.ReadBits(16) & 0xFFFFu;
            F_4A4 = r.ReadBits(32);
            if (F_49C != 0u)
                F_4A8 = r.ReadBits(1) != 0 ? 1u : 0u;
            F_4A0 = r.ReadBits(16) & 0xFFFFu;
            F_4A9 = r.ReadBits(1) != 0 ? 1u : 0u;
            if (F_4A9 != 0u)
            {
                var q = r.ReadRawDwords(0x80);
                F_4AC = q[0]; F_4B0 = q[1]; F_4B4 = q[2]; F_4B8 = q[3];
                F_4BC = r.ReadBits(32);
                F_4C0 = r.ReadBits(32);
                F_4C4 = r.ReadBits(16) & 0xFFFFu;
                F_4C8 = r.ReadBits(32);
                F_4CC = r.ReadBits(8) & 0xFFu;
                F_4D0 = r.ReadBits(32);
                F_4D4 = r.ReadBits(32);
                F_4D8 = r.ReadBits(1) != 0 ? 1u : 0u;
                F_4DC = r.ReadBits(32);
                for (int i = 0; i < 16; i++)
                {
                    var t = r.ReadRawDwords(0x60);
                    Q_4E0[i * 3] = t[0]; Q_4E0[i * 3 + 1] = t[1]; Q_4E0[i * 3 + 2] = t[2];
                }
            }

            F_5A0 = r.ReadBits(8) & 0xFFu;
            F_5A1 = r.ReadBits(8) & 0xFFu;
            F_5A4 = r.ReadBits(32);
            F_5A8 = r.ReadBits(32);
            F_5AC = r.ReadBits(32);
            F_5B0 = r.ReadBits(32);

            F_9 = F_26 & 0xFFu; // byte [F1A] -> byte [F9]
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            w.WriteBits(16, F_26);
            w.WriteBits(32, F_28); w.WriteBits(32, F_32); w.WriteBits(32, F_36);
            WriteCachedVec(w, 1, true);

            for (int i = 0; i < F_24 && i < 8; i++)
            {
                w.WriteBits(8, B_34[i]);
                for (int j = 0; j < B_34[i] && j < 4; j++)
                {
                    int k = j + 4 * i;
                    WriteCachedVec(w, K_VEC_RAW_BASE + k * 2, false);
                    WriteCachedVec(w, K_VEC_RAW_BASE + k * 2 + 1, true);
                    w.WriteBits(8, B_33C_idx[k]);
                    w.WriteObjRef(U_35C[k]);
                    w.WriteBits(16, U_3DC[k]);
                    w.WriteBits(8, U_41C[k]);
                }
            }

            w.WriteBits(1, F_49C != 0 ? 1u : 0u);
            w.WriteBits(8, F_49D);
            w.WriteBits(1, F_49E != 0 ? 1u : 0u);
            w.WriteBits(16, F_4A2);
            w.WriteBits(32, F_4A4);
            if (F_49C != 0u) w.WriteBits(1, F_4A8 != 0 ? 1u : 0u);
            w.WriteBits(16, F_4A0);
            w.WriteBits(1, F_4A9 != 0 ? 1u : 0u);
            if (F_4A9 != 0u)
            {
                w.WriteBits(32, F_4AC); w.WriteBits(32, F_4B0); w.WriteBits(32, F_4B4); w.WriteBits(32, F_4B8);
                w.WriteBits(32, F_4BC);
                w.WriteBits(32, F_4C0);
                w.WriteBits(16, F_4C4);
                w.WriteBits(32, F_4C8);
                w.WriteBits(8, F_4CC);
                w.WriteBits(32, F_4D0);
                w.WriteBits(32, F_4D4);
                w.WriteBits(1, F_4D8 != 0 ? 1u : 0u);
                w.WriteBits(32, F_4DC);
                for (int i = 0; i < 16; i++)
                {
                    w.WriteBits(32, Q_4E0[i * 3]);
                    w.WriteBits(32, Q_4E0[i * 3 + 1]);
                    w.WriteBits(32, Q_4E0[i * 3 + 2]);
                }
            }

            w.WriteBits(8, F_5A0);
            w.WriteBits(8, F_5A1);
            w.WriteBits(32, F_5A4);
            w.WriteBits(32, F_5A8);
            w.WriteBits(32, F_5AC);
            w.WriteBits(32, F_5B0);
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }

        private void WriteCachedVec(GpBitWriter w, int key, bool isA)
        {
            uint[] raw;
            w.WriteRawVec(RawVec.TryGetValue(key, out raw) ? raw : null, isA);
        }
    }

    // ------------------------------------------------------------------
    // 7) MSG 84 MSG_CS_AI_CLIENTFIRE  (parse 0x100747d0)
    //    Outer loop bound is F_19 (byte 0x19 = 25), NOT F_18.
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_AI_CLIENTFIRE : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 84; } }
        public uint F_24, F_25, F_26;
        public uint F_28, F_32, F_36;
        public uint F_40, F_44, F_48;
        public readonly uint[] B_34 = new uint[8];
        public readonly uint[] V_B = new uint[96];
        public readonly uint[] V_A = new uint[96];
        public readonly uint[] B_33C_idx = new uint[32];
        public readonly uint[] U_35C = new uint[32];
        public readonly uint[] U_3DC = new uint[32];
        public readonly uint[] U_41C = new uint[32];
        public uint F_49C;

        private const int K_VEC_RAW_BASE = 80000;

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            F_25 = r.ReadBits(8) & 0xFFu;
            F_26 = r.ReadBits(16) & 0xFFFFu;
            var vb0 = r.ReadVecB(); RawVec[2] = r.LastRawVec;
            F_28 = vb0[0]; F_32 = vb0[1]; F_36 = vb0[2];
            var va0 = r.ReadVecA(); RawVec[3] = r.LastRawVec;
            F_40 = va0[0]; F_44 = va0[1]; F_48 = va0[2];

            for (int i = 0; i < F_25 && i < 8; i++)
            {
                B_34[i] = r.ReadBits(8) & 0xFFu;
                for (int j = 0; j < B_34[i] && j < 4; j++)
                {
                    int k = j + 4 * i;
                    var vb = r.ReadVecB(); RawVec[K_VEC_RAW_BASE + k * 2] = r.LastRawVec;
                    V_B[k * 3] = vb[0]; V_B[k * 3 + 1] = vb[1]; V_B[k * 3 + 2] = vb[2];
                    var va = r.ReadVecA(); RawVec[K_VEC_RAW_BASE + k * 2 + 1] = r.LastRawVec;
                    V_A[k * 3] = va[0]; V_A[k * 3 + 1] = va[1]; V_A[k * 3 + 2] = va[2];
                    B_33C_idx[k] = r.ReadBits(8) & 0xFFu;
                    U_35C[k] = r.ReadObjRef();
                    U_3DC[k] = r.ReadBits(16) & 0xFFFFu;
                    U_41C[k] = r.ReadBits(8) & 0xFFu;
                }
            }

            F_49C = r.ReadBits(1) != 0 ? 1u : 0u;
            F_9 = ((F_26 & 0xFFu) + (F_24 & 0xFFu)) & 0xFFu; // F9 = low(F1A) + F18
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            w.WriteBits(8, F_25);
            w.WriteBits(16, F_26);
            WriteCachedVec(w, 2, false);
            WriteCachedVec(w, 3, true);

            for (int i = 0; i < F_25 && i < 8; i++)
            {
                w.WriteBits(8, B_34[i]);
                for (int j = 0; j < B_34[i] && j < 4; j++)
                {
                    int k = j + 4 * i;
                    WriteCachedVec(w, K_VEC_RAW_BASE + k * 2, false);
                    WriteCachedVec(w, K_VEC_RAW_BASE + k * 2 + 1, true);
                    w.WriteBits(8, B_33C_idx[k]);
                    w.WriteObjRef(U_35C[k]);
                    w.WriteBits(16, U_3DC[k]);
                    w.WriteBits(8, U_41C[k]);
                }
            }

            w.WriteBits(1, F_49C != 0 ? 1u : 0u);
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }

        private void WriteCachedVec(GpBitWriter w, int key, bool isA)
        {
            uint[] raw;
            w.WriteRawVec(RawVec.TryGetValue(key, out raw) ? raw : null, isA);
        }
    }

    // ------------------------------------------------------------------
    // 8) MSG 285 MSG_CS_DAMAGE_AI  (parse 0x100753b0)
    //    Loop count uses signed char interpretation of byte F_19 (n > 0 && i < (sbyte)n).
    // ------------------------------------------------------------------
    internal sealed partial class Gp_MSG_CS_DAMAGE_AI : GpMessageBase
    {
        public override ushort PrimaryMsgId { get { return 285; } }
        public uint F_24, F_25, F_148;
        public readonly uint[] U_1C = new uint[128]; // objref u16 handles at +0x1C + 4*i
        public readonly uint[] W_E4 = new uint[128]; // u16 at +0xE4 + 2*i
        public uint F_14C, F_150, F_154;

        public override bool Read(GpBitReader r)
        {
            F_20 = r.ReadBits(5);
            F_8 = GpBitWriter.Swap4(r.ReadBits(8)) & 0xFFu;
            F_24 = r.ReadBits(8) & 0xFFu;
            F_25 = r.ReadBits(8) & 0xFFu;
            sbyte n = unchecked((sbyte)(int)(F_25 & 0xFFu));
            for (int i = 0; n > 0 && i < n && i < 128; i++)
            {
                U_1C[i] = r.ReadObjRef();
                W_E4[i] = r.ReadBits(16) & 0xFFFFu;
            }
            F_148 = r.ReadBits(16) & 0xFFFFu;
            var va = r.ReadVecA(); RawVec[4] = r.LastRawVec;
            F_14C = va[0]; F_150 = va[1]; F_154 = va[2];
            DoReadTailChecksum(r);
            return F_4 != 0u;
        }

        public override void Write(GpBitWriter w)
        {
            w.WriteBits(5, F_20);
            w.WriteBits(8, GpBitWriter.Swap4(F_8) & 0xFFu);
            w.WriteBits(8, F_24);
            w.WriteBits(8, F_25);
            sbyte n = unchecked((sbyte)(int)(F_25 & 0xFFu));
            for (int i = 0; n > 0 && i < n && i < 128; i++)
            {
                w.WriteObjRef(U_1C[i]);
                w.WriteBits(16, W_E4[i]);
            }
            w.WriteBits(16, F_148);
            uint[] raw;
            w.WriteRawVec(RawVec.TryGetValue(4, out raw) ? raw : null, true);
            w.WritePosChecksum(F_8, F_9, F_12 != 0u);
        }
    }
}
