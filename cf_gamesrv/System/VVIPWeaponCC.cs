using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Protocol;

namespace cf_gamesrv.System
{
    public class CVVIPWeaponCCInfo
    {
        public readonly MM_PK.PROTO_VVIP_WEAPON_CC tWeaponCCInfo;

        private void SetColor(int nIndex, string szColor)
        {
            var aColor = szColor.Split('/');
            if (aColor.Length != P_SZ.MAX_VVIP_WEAPON_CC_PART_COLOR_NUM + 1) return;

            tWeaponCCInfo.aColorInfo[nIndex].aColor = new byte[P_SZ.MAX_VVIP_WEAPON_CC_PART_COLOR_NUM];

            for (var i = 0; i < P_SZ.MAX_VVIP_WEAPON_CC_PART_COLOR_NUM - 1; i++)
            {
                byte.TryParse(aColor[i], out tWeaponCCInfo.aColorInfo[nIndex].aColor[i]);
            }

            int.TryParse(aColor[aColor.Length - 1], out tWeaponCCInfo.aColorInfo[nIndex].iPreset);
        }

        public CVVIPWeaponCCInfo(long lInvenSRL, 
            string szPart1, string szPart2, string szPart3, string szPart4, string szPart5,
            byte byUnlockedA, byte byUnlockedB)
        {
            tWeaponCCInfo.lInvenSRL = lInvenSRL;
            
            tWeaponCCInfo.aColorInfo =
                new MM_PK.PROTO_VVIP_WEAPON_CC_COLOR_INFO[P_SZ.MAX_VVIP_WEAPON_CC_PART_NUM];
            SetColor(0, szPart1);
            SetColor(1, szPart2);
            SetColor(2, szPart3);
            SetColor(3, szPart4);
            SetColor(4, szPart5);
            
            tWeaponCCInfo.aUnlockedColorSet = new byte[P_SZ.MAX_VVIP_WEAPON_CC_EX_PALETTE_NUM];
            tWeaponCCInfo.aUnlockedColorSet[0] = byUnlockedA;
            tWeaponCCInfo.aUnlockedColorSet[1] = byUnlockedB;
        }
    }
    
    public class CVVIPWeaponCC : CSingleton<CVVIPWeaponCC>
    {
        public bool LoadUserVVIPWeaponCCInfoFromDBServer(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_LOAD_USER_VVIP_WEAPON_CC_INFO, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                CServerLog.PrintPrimaryError(
                    "LoadUserVVIPWeaponCCInfoFromDBServer dbexecutequery failed | usn {0}", 
                    cContext.tStatInfo.nUserID);
                return false;
            }

            while (cParser.Peek())
            {
                var lInvenSRL = cParser.GetLong(1);
                var szPart1 = cParser.GetString(2);
                var szPart2 = cParser.GetString(3);
                var szPart3 = cParser.GetString(4);
                var szPart4 = cParser.GetString(5);
                var szPart5 = cParser.GetString(6);
                var byUnlockedA = cParser.GetByte(7);
                var byUnlockedB = cParser.GetByte(8);

                var cVVIPWeaponCCInfo = new CVVIPWeaponCCInfo(
                    lInvenSRL, 
                    szPart1, szPart2, szPart3, szPart4, szPart5, 
                    byUnlockedA, byUnlockedB);

                cContext.tStatInfo.dicWeaponCC.Add(lInvenSRL, cVVIPWeaponCCInfo);
            }

            return true;
        }

        public bool UpdateUserVVIPWeaponCC(CMMUserContext cContext)
        {
            
            
            return true;
        }
    }
}