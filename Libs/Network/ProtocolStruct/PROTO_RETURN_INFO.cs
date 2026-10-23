using System.Runtime.InteropServices;

namespace Network.ProtocolStruct
{
    // 1.0 layout, 200 bytes. Offsets are the slots the reference binaries read and write:
    // cf_loginsrv.exe 0x40cafb..0x40cc9d fills PROTO_REQUEST_SERVER_CONNECT_RESULT + 8 with
    // +0 lTimeStamp, +8 lLoginTime, +12 szLoginDate, +28/+30/+32 the clan shorts, +34/+45 the
    // two clan serials, +56 szClanID, +78 nSuperVisor, +80/+84/+88 level/kill/death and
    // +176 dConnectTime, +184 ClanKey, +192 ClanGrade, +193 ClanUnitInfo, +197 byWaveLevel;
    // cf_gamesrv.exe reads the same block from MMCONNECT + 0x58 at those offsets
    // (0x108 = +176, 0x110 = +184, 0x118 = +192, 0x11d = +197).
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct PROTO_RETURN_INFO
    {
        public int lTimeStamp;                                              // +0x00
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 4)]
        public string szPartKeyDay;                                         // +0x04
        public int lLoginTime;                                              // +0x08
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)]
        public string szLoginDate;                                          // +0x0C
        public short nClanUser;                                             // +0x1C
        public short nClanSuperVisor;                                       // +0x1E
        public short nClanLLevel;                                           // +0x20
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 11)]
        public string szClanSrl;                                            // +0x22
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 11)]
        public string szClanUserSrl;                                        // +0x2D
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 22)]
        public string szClanID;                                             // +0x38
        public short nSuperVisor;                                           // +0x4E
        public int nLev;                                                    // +0x50
        public int nKill;                                                   // +0x54
        public int nDeath;                                                  // +0x58
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 36)]
        public string szHashedValue;                                        // +0x5C
        public long lEP;                                                    // +0x80
        public int nGP;                                                     // +0x88
        public int nTodayEPAmount;                                          // +0x8C
        public int nTodayGP;                                                // +0x90
        public int nTodayPlayCnt;                                           // +0x94
        public int nTodayKillCnt;                                           // +0x98
        public int nTodayDeathCnt;                                          // +0x9C
        public int nTodayHeadShotCnt;                                       // +0xA0
        public int nTodayWin;                                               // +0xA4
        public int nTodayLose;                                              // +0xA8
        public int nTodayDraw;                                              // +0xAC
        public double dConnectTime;                                         // +0xB0
        public long ClanKey;                                                // +0xB8
        public byte ClanGrade;                                              // +0xC0
        public CLAN_UNIT_INFO ClanUnitInfo;                                 // +0xC1
        public byte byWaveLevel;                                            // +0xC5
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2)]
        public byte[] aDummy;                                               // +0xC6
    }
}
