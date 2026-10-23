using System.Collections.Generic;
using System.Diagnostics;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.ProtocolStruct;

using static Network.Protocol.P_SZ;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.Inventory.ItemInfo
{
    public class CItemSystem : CSingleton<CItemSystem>
    {
        private readonly CItemInfo[] m_aItems;
        private readonly Dictionary<long, CItemInfo> m_dicItemIdMap;
        private readonly Dictionary<string, CItemInfo> m_dicItemCodeMap;
        
        private int m_nCharacterCount;
        private int m_nPeriodCharacterCount;
        
        private readonly CCharacterItemInfo[] m_aCharacters;
        private readonly CDefaultFuncItemInfo[] m_aCharDefaultFuncItems;

        public CItemInfo m_cGachaCouponItemInfo;

        public CItemSystem()
        {
            m_aItems = new CItemInfo[MAX_ITEM];
            
            for (var i = 0; i < MAX_ITEM; i++)
            {
                m_aItems[i] = new CItemInfo();
            }
            
            m_dicItemIdMap = new Dictionary<long, CItemInfo>();
            m_dicItemCodeMap = new Dictionary<string, CItemInfo>();
            
            m_nCharacterCount = 0;
            m_aCharacters = new CCharacterItemInfo[MAX_CHARACTER_ITEM];
            m_aCharDefaultFuncItems = new CDefaultFuncItemInfo[MAX_CHARACTER_ITEM];
        }

        public static bool CopyDefaultDressInvenSrl(
            string szItemId, CMMUserContext cContext, ref long[] aDefaultDressInvenSrl)
        {
            if (string.IsNullOrEmpty(szItemId)) return false;
            aDefaultDressInvenSrl ??= new long[MAX_DRESS_PART];

            var cItemInfo = GetInstance().GetInfoByID(szItemId);
            if (cItemInfo == null) return false;

            var cCharItem = (CCharItem) cContext.cInven.GetItemByCode(ITEM_TYPE.IT_CHAR, cItemInfo.szItemCode);
            var cCharItemInfo = GetInstance().GetCharItemInfo(cItemInfo.szItemCode);
            if (cCharItemInfo == null) return false;
            for (var i = 0; i < MAX_DRESS_PART; i++)
            {
                if (string.IsNullOrEmpty(cItemInfo.aDressPartsItemId[i]) ||
                    cItemInfo.aDressPartsItemId[i] == "-") continue;

                if (cCharItem != null)
                {
                    // attach default parts if we have one
                    if (cItemInfo.aDressPartsItemId[i] == cCharItemInfo.aCharPartsItemId[i])
                    {
                        var cDressItem = cCharItem.GetDressItem(i, 0);
                        if (cDressItem != null)
                            aDefaultDressInvenSrl[i] = cDressItem.GetInvenSRL();
                    }
                }
                else
                {
                    aDefaultDressInvenSrl[i] = cContext.CreateVirtualInvenSrl();
                }
            }

            return true;
        }
        
        public static bool CopyDefaultFuncInvenSrl(
            string szItemId, CMMUserContext cContext, ref long[] aDefaultFuncInvenSrl)
        {
            if (string.IsNullOrEmpty(szItemId)) return false;
            aDefaultFuncInvenSrl ??= new long[MAX_PERIOD_CHAR_FUNC];

            var cItemInfo = GetInstance().GetInfoByID(szItemId);
            if (cItemInfo == null) return false;

            var cCharItem = (CCharItem) cContext.cInven.GetItemByCode(ITEM_TYPE.IT_CHAR, cItemInfo.szItemCode);
            var cDefaultFuncItemInfo = GetInstance().GetDefaultFuncItemInfo(cItemInfo.szItemCode);
            if (cDefaultFuncItemInfo == null) return true;
            for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
            {
                if (string.IsNullOrEmpty(cDefaultFuncItemInfo.aDefaultFuncItemId[i]) ||
                    cDefaultFuncItemInfo.aDefaultFuncItemId[i] == "-") continue;

                if (cCharItem != null)
                {
                    // attach default func items if we have one
                    if (cItemInfo.aDefaultFuncItems[i] == cDefaultFuncItemInfo.aDefaultFuncItemId[i])
                    {
                        var cDefaultFuncItem = cCharItem.GetDefaultFuncItem(i);
                        if (cDefaultFuncItem != null)
                            aDefaultFuncInvenSrl[i] = cDefaultFuncItem.GetInvenSRL();
                    }
                }
                else
                {
                    aDefaultFuncInvenSrl[i] = cContext.CreateVirtualInvenSrl();
                }
            }

            return true;
        }

        private void AddItem(string szItemId, ref CItemInfo pcItemInfo)
        {
            m_dicItemIdMap[long.Parse(szItemId)] = pcItemInfo;
            m_dicItemCodeMap[pcItemInfo.szItemCode] = pcItemInfo;
        }

        public CItemInfo GetItemInfo(string szItemId, string szItemCode)
        {
            if (!string.IsNullOrEmpty(szItemCode))
                return GetInfoByCode(szItemCode);
            if (!string.IsNullOrEmpty(szItemId))
                return GetInfoByID(szItemId);
            return null;
        }
        
        public ITEM_TYPE GetItemTypeByID(string szID)
        {
            Debug.Assert(!string.IsNullOrEmpty(szID));
            if (string.IsNullOrEmpty(szID)) return ITEM_TYPE.IT_NULL;
            if (szID == "-") return ITEM_TYPE.IT_NULL;
            
            return m_dicItemIdMap.TryGetValue(long.Parse(szID), out var cItemInfo) ? cItemInfo.eType : ITEM_TYPE.IT_NULL;
        }

        public CItemInfo GetInfoByID(string szID)
        {
            Debug.Assert(!string.IsNullOrEmpty(szID));
            if (string.IsNullOrEmpty(szID)) return null;
            if (szID == "-") return null;
            
            return m_dicItemIdMap.TryGetValue(long.Parse(szID), out var cItemInfo) ? cItemInfo : null;
        }
        
        public CItemInfo GetInfoByCode(string szCode)
        {
            Debug.Assert(!string.IsNullOrEmpty(szCode));
            if (string.IsNullOrEmpty(szCode)) return null;
            
            return m_dicItemCodeMap.TryGetValue(szCode, out var cItemInfo) ? cItemInfo : null;
        }
        
        public CItemInfo GetItemInfo(int nIndex)
        {
            if (nIndex < 0 || nIndex >= MAX_ITEM) return null;

            // The catalogue is keyed on the 1.0 ITEM_INDEX column, which is sparse, so most slots
            // still hold the placeholder CItemInfo from the constructor and legitimately fail to
            // match. Both former Debug.Asserts fired on that normal case, which in an interactive
            // Debug run means a modal assertion dialog on the packet thread.
            var cItemInfo = m_aItems[nIndex];
            if (cItemInfo.nIndex != nIndex) return null;

            return cItemInfo;
        }

        public CCharacterItemInfo GetCharItemInfo(string szItemCode)
        {
            if (string.IsNullOrEmpty(szItemCode)) return null;
            
            for (var i = 0; i < m_nCharacterCount; i++)
            {
                if (m_aCharacters[i].szItemCode == szItemCode)
                    return m_aCharacters[i];
            }

            return null;
        }
        
        public CDefaultFuncItemInfo GetDefaultFuncItemInfo(string szItemCode)
        {
            for (var i = 0; i < m_nPeriodCharacterCount; i++)
            {
                if (m_aCharDefaultFuncItems[i].szItemCode == szItemCode)
                    return m_aCharDefaultFuncItems[i];
            }

            return null;
        }

        public bool IsCharacterBasicDressItem(string szItemCode)
        {
            if (string.IsNullOrEmpty(szItemCode)) return false;

            for (var i = 0; i < m_nCharacterCount; i++)
            {
                for (var j = 0; j < MAX_DRESS_PART; j++)
                {
                    if (m_aCharacters[i].aCharPartsItemCode[j] == szItemCode)
                        return true;
                }
            }

            return false;
        }

        public bool LoadSetPeriodCharInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_SET_PERIOD_CHAR_INFO, out var cParser);

            if (!bSuccess) return false;

            m_nPeriodCharacterCount = 0;
            while (cParser.Peek())
            {
                var szItemCode = cParser.GetString(1);
                
                m_aCharDefaultFuncItems[m_nPeriodCharacterCount] = new CDefaultFuncItemInfo();
                m_aCharDefaultFuncItems[m_nPeriodCharacterCount].szItemCode = szItemCode;
                m_aCharDefaultFuncItems[m_nPeriodCharacterCount].aDefaultFuncItemId = new string[MAX_PERIOD_CHAR_FUNC];

                var cItemInfo = GetInfoByCode(szItemCode);
                if (cItemInfo == null) return false;
                
                for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                {
                    var szDefaultFuncItemId = cParser.GetString(2 + i);

                    m_aCharDefaultFuncItems[m_nPeriodCharacterCount].aDefaultFuncItemId[i] = szDefaultFuncItemId;
                    cItemInfo.aDefaultFuncItems[i] = szDefaultFuncItemId;
                }

                m_nPeriodCharacterCount++;
            }

            return true;
        }
        
        public bool LoadAllItemInfo(E_GDBGW_DEFS eQueryId)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(eQueryId, out var cParser);

            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var nIndex = cParser.GetInt(1);

                if (nIndex >= MAX_ITEM)
                {
                    CServerLog.GetLogger().error(
                        "LoadAllItemInfo : [WARNING] item_index exceeded (index={0} > MAX_ITEM={1})",
                        nIndex, MAX_ITEM);
                    break;
                }

                if (nIndex < 0)
                {
                    CServerLog.GetLogger().error(
                        "LoadAllItemInfo : [WARNING] invalid nIndex (index={0})",
                        nIndex);
                    break;
                }

                m_aItems[nIndex].nIndex = nIndex;
                if (m_aItems[nIndex].byPeriodCount >= MAX_BUY_ITEM_COUNT)
                {
                    CServerLog.GetLogger().error(
                        "LoadAllItemInfo : [WARNING] buy item count exceeded (index={0}, nItemCount={1} >= MAX_BUY_ITEM_COUNT={2})",
                        nIndex, m_aItems[nIndex].byPeriodCount, MAX_BUY_ITEM_COUNT);
                    break;
                }
                
                var szItemId = cParser.GetString(2);
                
                m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount] = new CItemSaleInfo();

                m_aItems[nIndex].szItemId = szItemId;
                m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].szItemId = szItemId;
                
                m_aItems[nIndex].szItemCode = cParser.GetString(3);
                
                var szName = cParser.GetString(4);
                m_aItems[nIndex].szName = szName;
                m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].szName = szName;

                var szItemType = cParser.GetString(11);
                var szItemCategory1 = cParser.GetString(12);
                var szItemCategory2 = cParser.GetString(13);
                
                switch (szItemType)
                {
                    case "C":
                        m_aItems[nIndex].eType = ITEM_TYPE.IT_CHAR;
                        break;
                    case "D":
                        m_aItems[nIndex].eType = ITEM_TYPE.IT_DRESS;

                        if (szItemCategory1 == "H") m_aItems[nIndex].nItemCategory1 = 0;
                        else if (szItemCategory1 == "B") m_aItems[nIndex].nItemCategory1 = 1;
                        else if (szItemCategory1 == "L") m_aItems[nIndex].nItemCategory1 = 2;
                        
                        if (szItemCategory2 == "SH") m_aItems[nIndex].nItemCategory2 = 0;
                        else if (szItemCategory2 == "TF") m_aItems[nIndex].nItemCategory2 = 1;
                        else if (szItemCategory2 == "SF") m_aItems[nIndex].nItemCategory2 = 2;
                        else if (szItemCategory2 == "SS") m_aItems[nIndex].nItemCategory2 = 3;
                        else if (szItemCategory2 == "SB") m_aItems[nIndex].nItemCategory2 = 4;
                        else if (szItemCategory2 == "SW") m_aItems[nIndex].nItemCategory2 = 5;
                        else if (szItemCategory2 == "STL") m_aItems[nIndex].nItemCategory2 = 6;
                        
                        if (szItemCategory2 == "SHTP") m_aItems[nIndex].nItemCategory2 = 7;
                        else if (szItemCategory2 == "TFTP") m_aItems[nIndex].nItemCategory2 = 8;
                        else if (szItemCategory2 == "SFTP") m_aItems[nIndex].nItemCategory2 = 9;
                        else if (szItemCategory2 == "SSTP") m_aItems[nIndex].nItemCategory2 = 10;
                        else if (szItemCategory2 == "SBTP") m_aItems[nIndex].nItemCategory2 = 11;
                        else if (szItemCategory2 == "SWTP") m_aItems[nIndex].nItemCategory2 = 12;
                        else if (szItemCategory2 == "STLTP") m_aItems[nIndex].nItemCategory2 = 13;

                        if (m_aItems[nIndex].nItemCategory2 >= 7)
                            m_aItems[nIndex].byDressItemLayer = 1;
                        
                        break;
                    case "W":
                        m_aItems[nIndex].eType = ITEM_TYPE.IT_WEAPON;
                        
                        if (szItemCategory1 == "M") m_aItems[nIndex].nItemCategory1 = (int)WEAPON_CATEGORY.WC_MAIN;
                        else if (szItemCategory1 == "S") m_aItems[nIndex].nItemCategory1 = (int)WEAPON_CATEGORY.WC_SUB;
                        else if (szItemCategory1 == "K") m_aItems[nIndex].nItemCategory1 = (int)WEAPON_CATEGORY.WC_KNIFE;
                        else if (szItemCategory1 == "D") m_aItems[nIndex].nItemCategory1 = (int)WEAPON_CATEGORY.WC_THROW;
                        
                        if (szItemCategory2 == "SM") m_aItems[nIndex].nItemCategory2 = 0;
                        else if (szItemCategory2 == "S") m_aItems[nIndex].nItemCategory2 = 1;
                        else if (szItemCategory2 == "R") m_aItems[nIndex].nItemCategory2 = 2;
                        else if (szItemCategory2 == "SR") m_aItems[nIndex].nItemCategory2 = 3;
                        else if (szItemCategory2 == "M") m_aItems[nIndex].nItemCategory2 = 4;
                        else if (szItemCategory2 == "P") m_aItems[nIndex].nItemCategory2 = 5;
                        else if (szItemCategory2 == "K") m_aItems[nIndex].nItemCategory2 = 6;
                        else if (szItemCategory2 == "HE") m_aItems[nIndex].nItemCategory2 = 7;
                        else if (szItemCategory2 == "FB") m_aItems[nIndex].nItemCategory2 = 8;
                        else if (szItemCategory2 == "SG") m_aItems[nIndex].nItemCategory2 = 9;
                        else if (szItemCategory2 == "WT") m_aItems[nIndex].nItemCategory2 = 11;
                        
                        break;
                    case "S":
                        m_aItems[nIndex].eType = ITEM_TYPE.IT_SACK;
                        break;
                    case "F":
                        m_aItems[nIndex].eType = ITEM_TYPE.IT_FUNC;
                        
                        if (int.TryParse(szItemCategory1, out var nItemCategory1))
                            m_aItems[nIndex].nItemCategory1 = nItemCategory1;
                        
                        if (int.TryParse(szItemCategory2, out var nItemCategory2))
                            m_aItems[nIndex].nItemCategory2 = nItemCategory2;
                        
                        break;
                    case "P":
                        m_aItems[nIndex].eType = ITEM_TYPE.IT_PACKAGE;
                        break;
                }

                var szSalePlace = cParser.GetString(14);
                m_aItems[nIndex].bOnSale = szSalePlace == "C" || szSalePlace == "A";
                
                var szSaleType = cParser.GetString(15);
                if (szSaleType == "M")
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].bMileagePointItem = true;
                else if (szSaleType == "F")
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].bFriendPointItem = true;
                else if (szSaleType == "C")
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].bCashItem = true;

                if (!int.TryParse(cParser.GetString(17),
                    out m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].nPrice))
                {
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].nPrice = 999999999;
                }
                
                m_aItems[nIndex].szCharItemId = cParser.GetString(18);
                
                var szUseType1 = cParser.GetString(19);
                if (szUseType1 == "E") 
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].wDayPeriod = 0;
                else if (szUseType1 == "T") 
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].wMinutePeriod = cParser.GetShort(20);
                else 
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].wDayPeriod = cParser.GetShort(20);
                
                var szUseType2 = cParser.GetString(21);
                if (szUseType2 == "F") 
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].nAdditionalFP = cParser.GetInt(22);
                else if (szUseType2 == "N") 
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].nAdditionalGP = 0;
                else 
                    m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].nAdditionalGP = cParser.GetInt(22);
                
                var szUseType3 = cParser.GetString(23);
                m_aItems[nIndex].szUseType = szUseType3;
                
                var nUseEffect3 = cParser.GetInt(24);
                m_aItems[nIndex].nUseCount = nUseEffect3;
                m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].nUseCount = nUseEffect3;
                
                m_aItems[nIndex].bGiftYN = cParser.GetString(28) == "Y";
                
                var szRepairYN = cParser.GetString(29);
                m_aItems[nIndex].bRepairYN = szRepairYN == "Y";

                m_aItems[nIndex].szFunction1 = cParser.GetString(33);
                m_aItems[nIndex].szFunction2 = cParser.GetString(34);
                m_aItems[nIndex].szFunction3 = cParser.GetString(35);
                m_aItems[nIndex].szFunction4 = cParser.GetString(36);
                m_aItems[nIndex].szFunction5 = cParser.GetString(37);
                
                if (int.TryParse(m_aItems[nIndex].szFunction4, out var nFunction4) &&
                    (ITEM_PROPERTY) nFunction4 == IP_INTRUSION_COIN) // AI Intrusion Coin
                {
                    CAIMode.GetInstance().SetIntrusionCoinItemCode(m_aItems[nIndex].szItemCode);
                }
                
                if (m_aItems[nIndex].GetPropertyVal() == IP_GACHA_COUPON)
                {
                    m_cGachaCouponItemInfo = m_aItems[nIndex];
                }

                for (var i = 0; i < MAX_DRESS_PART; i++)
                {
                    m_aItems[nIndex].aDressPartsItemId[i] = cParser.GetString(38 + i);
                }

                short.TryParse(m_aItems[nIndex].aDressPartsItemId[0], out m_aItems[nIndex].wBagNo);
                int.TryParse(m_aItems[nIndex].aDressPartsItemId[0], out m_aItems[nIndex].nCharItemId);
                
                cParser.GetString(49); // regDate
                m_aItems[nIndex].nDefaultPosition = cParser.GetInt(50);

                var szUseType5 = cParser.GetString(51);
                m_aItems[nIndex].aPeriodItem[m_aItems[nIndex].byPeriodCount].bManualEquip = szUseType5 != "A";
                
                m_aItems[nIndex].dRepairRate = (double)cParser.GetInt(52) / 100;
                
                m_aItems[nIndex].szFunction6 = cParser.GetString(53);
                m_aItems[nIndex].nTeamEffect = cParser.GetInt(54);
                m_aItems[nIndex].bySetDressId = cParser.GetByte(55);
                m_aItems[nIndex].bDeleteYN = cParser.GetString(56) == "Y";

                m_aItems[nIndex].byPeriodCount++;
                
                AddItem(m_aItems[nIndex].szItemId, ref m_aItems[nIndex]);

            }

            // Character Basic Dress Items
            
            for (var i = 0; i < MAX_ITEM; i++)
            {
                if (m_aItems[i].eType != ITEM_TYPE.IT_CHAR) continue;

                var aDressPartsItemId = (string[])m_aItems[i].aDressPartsItemId.Clone();

                for (var j = 0; j < MAX_DRESS_PART; j++)
                    m_aItems[i].aDressPartsItemId[j] = "-";

                m_aCharacters[m_nCharacterCount] = new CCharacterItemInfo();

                for (var j = 0; j < MAX_DRESS_PART; j++)
                {
                    if (aDressPartsItemId[j] == "-") continue;

                    var cItemInfo = GetInfoByID(aDressPartsItemId[j]);
                    if (cItemInfo == null)
                    {
                        CServerLog.GetLogger().warn("LoadAllItemInfo : [WARNING] cannot find dress part id {0}", aDressPartsItemId[j]);
                        continue;
                    }

                    m_aItems[i].aDressPartsItemId[cItemInfo.nItemCategory2] = aDressPartsItemId[j];
                    m_aCharacters[m_nCharacterCount].nItemIndex = i;
                    m_aCharacters[m_nCharacterCount].szItemCode = m_aItems[i].szItemCode;
                    m_aCharacters[m_nCharacterCount].aCharPartsItemId[cItemInfo.nItemCategory2] = aDressPartsItemId[j];
                    m_aCharacters[m_nCharacterCount].aCharPartsItemCode[cItemInfo.nItemCategory2] = cItemInfo.szItemCode;
                }

                m_nCharacterCount++;
            }

            return true;
        }
    }
}