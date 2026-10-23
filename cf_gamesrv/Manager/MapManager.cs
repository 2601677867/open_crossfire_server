using System;
using System.Collections.Generic;
using cf_gamesrv.Log;
using Commons.Config;
using Network.ProtocolStruct;
using Network.SharedFolder;

using static Network.Protocol.P_SZ;
using static Network.ProtocolStruct.WEAPONTYPE;

namespace cf_gamesrv.Manager
{
    public static class CMapManager
    {
        private static readonly string sm_sMapInfoPath = AppDomain.CurrentDomain.BaseDirectory + "/MapInfo.ini";
        private static ROUNDTYPE[] sm_aMapGameRule;
        private static short[,] sm_aMapWeaponType;
        private static short[] sm_aAIMapExtendUserInfo;
        private static short[] sm_aAIMapMaxUserInfo;

        private static string GetIniValue(string szPath, string szSection, string szKey, string szDefaultValue)
        {
            var szValue = CIniFile.GetIniString(szSection, szKey, szPath);

            return string.IsNullOrEmpty(szValue) ? szDefaultValue : szValue;
        }
        private static bool InitMapInfo()
        {
            for (var i = 0; i < MAX_MAP_INDEX; i++)
            {
                var nGameRule = Convert.ToInt32(GetIniValue(sm_sMapInfoPath, "MapInfo", i.ToString(), "0"));

                sm_aMapGameRule[i] = (ROUNDTYPE) nGameRule;
                
                //var bParkourMap = Convert.ToInt32(__GetIniValue(sm_sMapInfoPath, "ParkourMapInfo", i.ToString(), "0")) == 1;
                //if (bParkourMap)
                //{
                //    sm_aParkourMaps.Add(i);
                //}
                
                //CLogger.GetLogger().trace($"----------- Map Index {i} eMapRule {sm_gMapSettings[i].m_eMapRule}");
                
                var szWeaponType = GetIniValue(sm_sMapInfoPath, "WeaponInfo", i.ToString(), null);
                if (!string.IsNullOrEmpty(szWeaponType))
                {
                    // 1.0 MapInfo.ini lists "0-E_NORMAL, 1-E_KNIFE, 2-E_PISTOL, 3-E_SRIFLE", i.e. only
                    // the first four columns; WT_HEADSHOT / WT_SHOTGUN stay 0 = that map sets no
                    // restriction on the weapon type.
                    var aWeaponTypes = szWeaponType.Split(',');
                    for (var nType = 0; nType < aWeaponTypes.Length && nType < (int) WT_MAX; nType++)
                    {
                        sm_aMapWeaponType[i, nType] = short.Parse(aWeaponTypes[nType].Trim());
                    }
                }

                //CLogger.GetLogger().trace($"----------- Map Index {i} gWeaponTypes [" +
                //                          $"{gWeaponTypes[0]}, {gWeaponTypes[1]}, {gWeaponTypes[2]}, " +
                //                          $"{gWeaponTypes[3]}, {gWeaponTypes[4]}, {gWeaponTypes[5]}" +
                //                          $"]");
                
                var szExtendUserAIMapInfo = GetIniValue(sm_sMapInfoPath, "ExtendUserAIMapInfo", i.ToString(), null);
                if (!string.IsNullOrEmpty(szExtendUserAIMapInfo))
                {
                    sm_aAIMapExtendUserInfo[i] = short.Parse(szExtendUserAIMapInfo);
                }

                var szMaxUserAIMapInfo = GetIniValue(sm_sMapInfoPath, "MaxUserAIMapInfo", i.ToString(), null);
                if (!string.IsNullOrEmpty(szMaxUserAIMapInfo))
                {
                    sm_aAIMapMaxUserInfo[i] = short.Parse(szMaxUserAIMapInfo);
                }
            }

            return true;
        }

        public static bool CheckValidate(int nMapIndex, ROUNDTYPE eMode, byte nMatchType)
        {
            return true;
            
            if (nMapIndex >= 1000)
            { // todo: random map validation check
                return true;
            }
            
            if (sm_aMapGameRule[nMapIndex] != eMode) // map rule type does not match
            {
                CServerLog.GetLogger().debug($"CMapManager::CheckValidate() map rule mismatch nMapIndex {nMapIndex} eMode {eMode} setting {sm_aMapGameRule[nMapIndex]}");
                return false;
            }

            if (sm_aMapWeaponType[nMapIndex, nMatchType] == 0) // map does not allow this type of weapon limitation
            {
                CServerLog.GetLogger().debug($"CMapManager::CheckValidate() map weapon type mismatch nMapIndex {nMapIndex} nMatchType {nMatchType}");
                return false;
            }
            
            return true;
        }

        public static byte GetMapWeaponType(short nMapIndex)
        {
            if (nMapIndex < 0 || nMapIndex >= MAX_MAP_INDEX) return unchecked((byte) -1);
            if (GetMapWeaponInfo(nMapIndex, (byte) WT_NORMAL))
                return 0;
            if (GetMapWeaponInfo(nMapIndex, (byte) WT_KNIFE))
                return 1;
            if (GetMapWeaponInfo(nMapIndex, (byte) WT_PISTOL))
                return 2;
            if (GetMapWeaponInfo(nMapIndex, (byte) WT_SNIPER))
                return 3;
            if (GetMapWeaponInfo(nMapIndex, (byte) WT_HEADSHOT))
                return 4;
            if (GetMapWeaponInfo(nMapIndex, (byte) WT_SHOTGUN))
                return 5;
            
            return unchecked((byte) -1);
        }
        
        public static bool GetMapWeaponInfo(short nMapIndex, byte eWeaponType)
        {
            if (nMapIndex < 0 || nMapIndex >= MAX_MAP_INDEX) return false;
            if (eWeaponType >= (byte) WT_MAX) return false;

            return sm_aMapWeaponType[nMapIndex, eWeaponType] > 0;
        }

        public static ROUNDTYPE GetMapGameRule(short nMapIndex)
        {
            return sm_aMapGameRule[nMapIndex];
        }
        
        public static bool IsExtendUserAIMap(short nMapIndex)
        {
            return sm_aAIMapExtendUserInfo[nMapIndex] > 0;
        }
        
        public static bool IsMaxUserAIMap(short nMapIndex)
        {
            return sm_aAIMapMaxUserInfo[nMapIndex] > 0;
        }

        public static bool Init()
        {
            try
            {
                // Allocate memory for structure
                sm_aMapGameRule = new ROUNDTYPE[MAX_MAP_INDEX];
                sm_aMapWeaponType = new short[MAX_MAP_INDEX, (int)WT_MAX];
                sm_aAIMapExtendUserInfo = new short[MAX_MAP_INDEX];
                sm_aAIMapMaxUserInfo = new short[MAX_MAP_INDEX];

                return InitMapInfo();
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                return false;
            }
        }
    }
}