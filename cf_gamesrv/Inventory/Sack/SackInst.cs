using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.Inventory.Sack
{
    public class SACK_INST
    {
        public string szID;
        public string szCode;
        public int nSackSRL; 
        public long[,] aaWeaponItemInvenSRL;
        public ITEM_TIME Time;
        public long lInvenSrl;

        public SACK_INST()
        {
            Time = new ITEM_TIME
            {
                wYear = 3000,
                wMonth = 12,
                wDay = 31,
                wHour = 23,
                wMinute = 59
            };

            szID = "";
            szCode = "";
            nSackSRL = -1;

            aaWeaponItemInvenSRL = new long[(int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY, P_SZ.MAX_WEAPON_SLOT];
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++)
            for (var j = 0; j < P_SZ.MAX_WEAPON_SLOT; j++)
                aaWeaponItemInvenSRL[i, j] = 0;
        }
    }
}