using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.Inventory.ItemInfo
{
    public class CCharacterItemInfo
    {
        public int nItemIndex;
        public string szItemCode;
        public string[] aCharPartsItemCode;
        public string[] aCharPartsItemId;

        public CCharacterItemInfo()
        {
            aCharPartsItemId = new string[P_SZ.MAX_DRESS_PART];
            aCharPartsItemCode = new string[P_SZ.MAX_DRESS_PART];
        }
    }

    public class CDefaultFuncItemInfo
    {
        public string szItemCode;
        public string[] aDefaultFuncItemId;
        
        public CDefaultFuncItemInfo()
        {
            aDefaultFuncItemId = new string[P_SZ.MAX_PERIOD_CHAR_FUNC];
        }
    }
    
    public class CItemSaleInfo
    {
        public string szItemId;
        public short wDayPeriod;
        public short wMinutePeriod;
        public int nPrice;
        public int nAdditionalGP;
        public bool bManualEquip;
        public int nUseCount;
        public int nAdditionalFP;
        public string szName;
        public bool bMileagePointItem;
        public bool bFriendPointItem;
        public bool bCashItem;
    }
    
    public class CItemInfo
    {
        public int nIndex;
        public string szItemId;
        public string szItemCode;
        public string szName;
        public string szFunction1;
        public string szFunction2;
        public string szFunction3;
        public string szFunction4;
        public string szFunction5;
        public string szFunction6;
        public string szUseType; // E/ETERNAL/(99999) | C/COUNTABLE/(COUNT)
        public ITEM_TYPE eType;
        public int nItemCategory1;
        public int nItemCategory2;
        public byte byDressItemLayer;
        
        public bool bOnSale;
        public bool bGiftYN;
        public bool bRepairYN;
        public bool bDeleteYN;

        public byte byPeriodCount;
        public CItemSaleInfo[] aPeriodItem;
        public int nUseCount;
        public double dRepairRate;
        public string[] aDressPartsItemId;
        public string[] aDefaultFuncItems;
        public string szCharItemId;
        public short wBagNo;
        public int nSortIndex;
        public int nCharItemId;
        public int nCharItemIndex;
        public int nDefaultPosition;
        
        public short wModeFlag;
        private short wFunction1;
        private short wFunction2;
        private short wFunction3;
        private short wFunction4;
        private int nFunction5;
        private int nFunction6;
        
        public int nTeamEffect;
        public byte bySetDressId;

        public CItemInfo()
        {
            aPeriodItem = new CItemSaleInfo[P_SZ.MAX_BUY_ITEM_COUNT];
            aDressPartsItemId = new string[P_SZ.MAX_DRESS_PART];
            aDefaultFuncItems = new string[P_SZ.MAX_PERIOD_CHAR_FUNC];

            wFunction1 = -1;
            wFunction2 = -1;
            wFunction3 = -1;
            wFunction4 = -1;
            nFunction5 = -1;
            nFunction6 = -1;
        }

        public CItemSaleInfo GetSaleInfo(string item_id)
        {
            for (var i = 0; i < byPeriodCount; i++)
            {
                if (aPeriodItem[i].szItemId == item_id)
                    return aPeriodItem[i];
            }

            return null;
        }
        
        public string GetItemTypeString()
        {
            switch (eType)
            {
                case ITEM_TYPE.IT_WEAPON:
                    return "W";
                case ITEM_TYPE.IT_DRESS:
                    return "D";
                case ITEM_TYPE.IT_CHAR:
                    return "C";
                case ITEM_TYPE.IT_FUNC:
                    return "F";
                case ITEM_TYPE.IT_SACK:
                    return "S";
                case ITEM_TYPE.IT_PACKAGE:
                    return "P";
                default:
                    return null;
            }
        }
        
        public short GetFunction1()
        {
            if (wFunction1 == -1 && !string.IsNullOrEmpty(szFunction1))
                short.TryParse(szFunction1, out wFunction1);
            return wFunction1;
        }
        
        public short GetFunction2()
        {
            if (wFunction2 == -1 && !string.IsNullOrEmpty(szFunction2))
                short.TryParse(szFunction2, out wFunction2);
            return wFunction2;
        }
        
        public short GetModeFlag()
        {
            if (wFunction3 == -1 && !string.IsNullOrEmpty(szFunction3))
                short.TryParse(szFunction3, out wFunction3);
            return wFunction3;
        }

        public ITEM_PROPERTY GetPropertyVal()
        {
            if (wFunction4 == -1 && !string.IsNullOrEmpty(szFunction4))
                short.TryParse(szFunction4, out wFunction4);
            return (ITEM_PROPERTY) wFunction4;
        }
        
        public int GetExtraVal()
        {
            if (nFunction5 == -1 && !string.IsNullOrEmpty(szFunction5))
                int.TryParse(szFunction5, out nFunction5);
            return nFunction5;
        }
        
        public int GetFuncVal()
        {
            if (nFunction6 == -1 && !string.IsNullOrEmpty(szFunction6))
                int.TryParse(szFunction6, out nFunction6);
            return nFunction6;
        }
    }
}