using System.Runtime.InteropServices;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.System;
using Network.Protocol;

namespace cf_gamesrv.Inventory.Common
{
    [StructLayout(LayoutKind.Sequential, Pack = 8)]
    public struct WAVECARD_INST
    {
        public byte bFavorite;
        public byte nWaveCardEnchant;

        [MarshalAs(UnmanagedType.ByValArray, SizeConst = P_SZ.MAX_WAVE_SLOT_COUNT)]
        public short[] aSlots;

        public short sWaveCardType;
    }
}