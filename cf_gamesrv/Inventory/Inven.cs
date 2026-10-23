using System.Diagnostics;
using cf_gamesrv.Inventory.Common;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Inventory.Sack;
using Network.ProtocolStruct;

using static Network.Protocol.P_SZ;
using static Network.ProtocolStruct.ITEM_TYPE;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.Inventory
{
    public abstract class CInven
    {
        private CStaticList<CItem>[] m_aItemList;
        private CStaticList<CItem> m_cFoundItemList;
        private CStaticList<CSack>[] m_aSackList;
        private int m_nSelectedBagSet;
        private bool m_bHasNameCard;
        private bool m_bHasSpray;

        protected CInven()
        {
            m_aItemList = new CStaticList<CItem>[(int)MAX_ITEM_TYPE];
            for (var i = 0; i < (int)MAX_ITEM_TYPE; i ++)
                m_aItemList[i] = new CStaticList<CItem>();
            m_cFoundItemList = new CStaticList<CItem>();
            m_aSackList = new CStaticList<CSack>[MAX_BAG_SET_COUNT];
            for (var i = 0; i < MAX_BAG_SET_COUNT; i++)
                m_aSackList[i] = new CStaticList<CSack>();
        }

        public void Clear()
        {
            //for (var i = 0; i < (int)ITEM_TYPE.MAX_ITEM_TYPE; i ++)
            //    for (var j = 0; j < m_aItemList[i].GetItemCount(); j ++)
            //        m_aItemList[i].GetItem(j).
            //m_cSackList.Clear();
            for (var i = 0; i < MAX_BAG_SET_COUNT; i++)
                m_aSackList[i].Clear();
        }
        
        public uint GetTeamEffectCount(int nTeamEffect)
        {
            for (var i = 0; i < (int) MAX_ITEM_TYPE; i++)
            {
                for (var j = 0; j < m_aItemList[i].Size(); j++)
                {
                    var cItem = m_aItemList[i].Get(j);
                    if (cItem != null && cItem.GetTeamEffect() != -1 && cItem.GetTeamEffect() == nTeamEffect)
                        return 1;
                }
            }

            return 0;
        }
        
        private bool DeleteDress(int nCharIndex, int nDressSlot, int nDressLayer)
        {
            var cCharItem = (CCharItem) GetItem(IT_CHAR, nCharIndex);
            if (cCharItem.GetInfo().aDressPartsItemId[nDressSlot] != "-")
            {
                // check if this is basic dress, cannot be removed
                var cDressItem = cCharItem.GetDressItem(nDressSlot, nDressLayer);
                if (cDressItem != null &&
                    cDressItem.IsSameItem(cCharItem.GetInfo().aDressPartsItemId[nDressSlot], null))
                    return false;
            }

            if (cCharItem.TakeOffDress(nDressSlot, nDressLayer))
                return false;

            if (cCharItem.GetInfo().aDressPartsItemId[nDressSlot] != "-")
            {
                for (var i = 0; i < GetItemCount(IT_DRESS); i++)
                {
                    // put on basic dress (which have not been attached to other characters)
                    var cDressItem = (CDressItem) GetItem(IT_DRESS, i);
                    if (cDressItem != null &&
                        cDressItem.IsSameItem(cCharItem.GetInfo().aDressPartsItemId[nDressSlot], null) &&
                        cDressItem.GetCharacterItem() == null)
                    {
                        cCharItem.PutOnDress(cDressItem, out _);
                        return true;
                    }
                }
            }

            return true;
        }
        
        protected bool DeleteItem(ITEM_TYPE eItemType, int nInvenIndex)
        {
            var cItem = GetItem(eItemType, nInvenIndex);
            Debug.Assert(cItem != null);
            if (cItem == null) return false;

            switch (eItemType)
            {
                case IT_DRESS:
                {
                    var cDressItem = (CDressItem) cItem;
                    if (cDressItem.GetCharacterItem() != null)
                    {
                        var bResult = DeleteDress(cDressItem.GetCharacterItem().m_nInvenIndex,
                            cDressItem.GetInfo().nItemCategory2, cDressItem.GetInfo().byDressItemLayer);
                        Debug.Assert(bResult);
                        if (!bResult) return false;
                    }

                    break;
                }
                case IT_CHAR:
                {
                    var cCharItem = (CCharItem) cItem;
                    if (cCharItem.IsPeriodCharacter())
                    {
                        for (var i = 0; i < MAX_DRESS_PART; i++)
                        for (var j = 0; j < MAX_DRESS_LAYER; j++)
                        {
                            var cDressItem = cCharItem.GetDressItem(i, j);
                            if (cDressItem == null) continue;

                            if (cDressItem.IsDefaultFuncItem())
                            {
                                for (var n = 0; n < GetItemCount(IT_DRESS); n++)
                                {
                                    if (cDressItem != GetItem(IT_DRESS, n)) continue;
                                    
                                    cDressItem = null;
                                    m_aItemList[(int) IT_DRESS].Delete(n);
                                }

                                m_aItemList[(int) IT_DRESS].Sort();
                            }
                            else
                            {
                                // detach from character
                                cDressItem.m_cCharacterItem = null;
                            }
                        }

                        for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                        {
                            var cDefaultFuncItem = cCharItem.GetDefaultFuncItem(i);
                            if (cDefaultFuncItem == null || !cDefaultFuncItem.IsDefaultFuncItem()) continue;
                            for (var j = 0; j < GetItemCount(IT_FUNC); j++)
                            {
                                if (cDefaultFuncItem != GetItem(IT_FUNC, j)) continue;
                                
                                cDefaultFuncItem = null;
                                m_aItemList[(int) IT_FUNC].Delete(j);
                            }

                            m_aItemList[(int) IT_FUNC].Sort();
                        }
                    }

                    break;
                }
                case IT_WEAPON:
                {
                    var cWeaponItem = (CWeaponItem) cItem;
                    if (cWeaponItem.GetSack() != null)
                    {
                        var bResult = TakeOutWeapon(cWeaponItem.GetSack().GetInvenIndex(),
                            (WEAPON_CATEGORY) cWeaponItem.GetInfo().nItemCategory1, cWeaponItem.GetSlotIndex());
                        Debug.Assert(bResult);
                        if (!bResult) return false;
                    }
                    
                    break;
                }
            }

            cItem = null;
            m_aItemList[(int) eItemType].Delete(nInvenIndex);
            for (var i = nInvenIndex; i < m_aItemList[(int) eItemType].Size(); i++)
            {
                m_aItemList[(int) eItemType].Get(i).m_nInvenIndex--;
            }

            return true;
        }
        
        protected bool DeleteItemBySrl(ITEM_TYPE eItemType, long nInvenSRL)
        {
            var cItem = GetItemBySrl(eItemType, nInvenSRL);
            Debug.Assert(cItem != null);
            if (cItem == null) return false;

            switch (eItemType)
            {
                case IT_DRESS:
                {
                    var cDressItem = (CDressItem) cItem;
                    if (cDressItem.GetCharacterItem() != null)
                    {
                        var bResult = DeleteDress(cDressItem.GetCharacterItem().m_nInvenIndex,
                            cDressItem.GetInfo().nItemCategory2, cDressItem.GetInfo().byDressItemLayer);
                        Debug.Assert(bResult);
                        if (!bResult) return false;
                    }

                    break;
                }
                case IT_CHAR:
                {
                    var cCharItem = (CCharItem) cItem;
                    if (cCharItem.IsPeriodCharacter())
                    {
                        for (var i = 0; i < MAX_DRESS_PART; i++)
                        for (var j = 0; j < MAX_DRESS_LAYER; j++)
                        {
                            var cDressItem = cCharItem.GetDressItem(i, j);
                            if (cDressItem == null) continue;

                            if (cDressItem.IsDefaultFuncItem())
                            {
                                for (var n = 0; n < GetItemCount(IT_DRESS); n++)
                                {
                                    if (cDressItem != GetItem(IT_DRESS, n)) continue;
                                    
                                    cDressItem = null;
                                    m_aItemList[(int) IT_DRESS].Delete(n);
                                }

                                m_aItemList[(int) IT_DRESS].Sort();
                            }
                            else
                            {
                                // detach from character
                                cDressItem.m_cCharacterItem = null;
                            }
                        }

                        for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                        {
                            var cDefaultFuncItem = cCharItem.GetDefaultFuncItem(i);
                            if (cDefaultFuncItem == null || !cDefaultFuncItem.IsDefaultFuncItem()) continue;
                            for (var j = 0; j < GetItemCount(IT_FUNC); j++)
                            {
                                if (cDefaultFuncItem != GetItem(IT_FUNC, j)) continue;
                                
                                cDefaultFuncItem = null;
                                m_aItemList[(int) IT_FUNC].Delete(j);
                            }

                            m_aItemList[(int) IT_FUNC].Sort();
                        }
                    }

                    break;
                }
                case IT_WEAPON:
                {
                    var cWeaponItem = (CWeaponItem) cItem;
                    if (cWeaponItem.GetSack() != null)
                    {
                        var bResult = TakeOutWeapon(cWeaponItem.GetSack().GetInvenIndex(),
                            (WEAPON_CATEGORY) cWeaponItem.GetInfo().nItemCategory1, cWeaponItem.GetSlotIndex());
                        Debug.Assert(bResult);
                        if (!bResult) return false;
                    }
                    
                    break;
                }
            }

            cItem = null;
            /*m_aItemList[(int) eItemType].Delete();
            for (var i = nInvenIndex; i < m_aItemList[(int) eItemType].Size(); i++)
            {
                m_aItemList[(int) eItemType].Get(i).m_nInvenIndex--;
            }*/

            return true;
        }

        public bool SetFuncItemUseOn(int nFuncItemIndex, bool bUseOn, out int[] aItems, out int nItemCount)
        {
            aItems = new int [MAX_LIST_ITEM];
            nItemCount = 0;

            if (!CanSetFuncItemUseOn(nFuncItemIndex, bUseOn))
                return false;

            var cFuncItem = (CFuncItem) GetItem(IT_FUNC, nFuncItemIndex);
            if (cFuncItem == null)
                return false;

            if (cFuncItem.GetUseOn() != bUseOn)
            {
                cFuncItem.SetUseOn(bUseOn);

                aItems[0] = nFuncItemIndex;
                nItemCount = 1;
            }

            if (bUseOn)
            {
                switch (cFuncItem.GetInfo().nItemCategory1)
                {
                    case 0:
                    case 1:
                    {
                        for (var i = 0; i < GetItemCount(IT_FUNC); i++)
                        {
                            if (i == nFuncItemIndex) continue;

                            var cOtherFuncItem = (CFuncItem) GetItem(IT_FUNC, i);
                            if (cOtherFuncItem.GetPropertyVal() == cFuncItem.GetPropertyVal() &&
                                cOtherFuncItem.GetUseOn())
                            {
                                cOtherFuncItem.SetUseOn(false);
                                aItems[nItemCount++] = i;
                            }
                            else if (
                                (cOtherFuncItem.GetPropertyVal() == IP_SPRAY ||
                                 cOtherFuncItem.GetPropertyVal() == IP_UCC_SPRAY) &&
                                (cFuncItem.GetPropertyVal() == IP_SPRAY||
                                 cFuncItem.GetPropertyVal() == IP_UCC_SPRAY))
                            {
                                cOtherFuncItem.SetUseOn(false);
                                aItems[nItemCount++] = i;
                            }
                        }
                        
                        break;
                    }

                    case 2:
                    case 3:
                    {
                        for (var i = 0; i < GetItemCount(IT_FUNC); i++)
                        {
                            if (i == nFuncItemIndex) continue;

                            var cOtherFuncItem = (CFuncItem) GetItem(IT_FUNC, i);
                            if (cOtherFuncItem.GetPropertyVal() == cFuncItem.GetPropertyVal() &&
                                cOtherFuncItem.GetInfo().nItemCategory2 == cFuncItem.GetInfo().nItemCategory2 &&
                                cOtherFuncItem.GetUseOn())
                            {
                                cOtherFuncItem.SetUseOn(false);
                                aItems[nItemCount++] = i;
                            }
                        }
                        
                        break;
                    }
                }
            }

            if (cFuncItem.GetInfo().nItemCategory1 == 6 && 
                cFuncItem.GetPropertyVal() == IP_AI_FARMING_CARD)
            {
                for (var i = 0; i < GetItemCount(IT_FUNC); i++)
                {
                    var cAIFarmingCardItem = (CFuncItem) GetItem(IT_FUNC, i);
                    if (cAIFarmingCardItem == null) continue;

                    if (cAIFarmingCardItem.GetPropertyVal() != IP_AI_FARMING_CARD) continue;
                    if (cFuncItem.GetExtraVal() == cAIFarmingCardItem.GetExtraVal())
                    {
                        cAIFarmingCardItem.SetUseOn(bUseOn);
                        aItems[nItemCount++] = i;
                    }
                }
            }

            return true;
        }

        public bool CanSetFuncItemUseOn(int nFuncItemIndex, bool bUseOn)
        {
            var cFuncItem = GetItem(IT_FUNC, nFuncItemIndex);
            if (cFuncItem == null)
                return false;

            return bUseOn || cFuncItem.GetInfo().nItemCategory1 % 2 != 1;
        }

        public bool PutInWeapon(int nSackIndex, int nWeaponIndex)
        {
            var cSack = GetSack(nSackIndex);
            if (cSack == null) return false;

            var cItem = (CWeaponItem) GetItem(IT_WEAPON, nWeaponIndex);
            if (cItem == null) return false;
            
            return cSack.PutInWeapon(cItem);
        }

        public bool TakeOutWeapon(int nSackIndex, WEAPON_CATEGORY eWeaponCategory, int nWeaponIndex)
        {
            var cSack = GetSack(nSackIndex);
            if (cSack == null) return false;

            // Knife is default item, cannot be unquipped.
            if (eWeaponCategory == WEAPON_CATEGORY.WC_KNIFE)
            {
                var cItem = cSack.GetWeaponItem(eWeaponCategory, nWeaponIndex);
                if (cItem.IsSameItem(g_szDefaultKnife, null)) return false;
            }

            if (!cSack.TakeOutWeapon((int) eWeaponCategory, nWeaponIndex, 0)) return false;

            // If user is trying to unequip a knife, ensure there is a default knife in the bag
            if (eWeaponCategory == WEAPON_CATEGORY.WC_KNIFE)
            {
                for (var i = 0; i < GetItemCount(IT_WEAPON); i++)
                {
                    var cItem = (CWeaponItem) GetItem(IT_WEAPON, i);
                    if (cItem.IsSameItem(g_szDefaultKnife, null) &&
                        cItem.GetSack() == null)
                    {
                        cSack.PutInWeapon(cItem);
                        return true;
                    }
                }
            }

            return true;
        }

        protected void SetMainChar(CCharItem cMainCharItem)
        {
            for (var i = 0; i < GetItemCount(IT_CHAR); i++)
            {
                var cCharItem = (CCharItem) GetItem(IT_CHAR, i);
                if (cCharItem == null) continue;

                if (cMainCharItem.GetItemCode() == cCharItem.GetItemCode() &&
                    cCharItem.HaveDefaultFuncItem())
                    cCharItem.SetDefaultFuncItemUseOn(true);
                else
                    cCharItem.SetDefaultFuncItemUseOn(false);
            }
        }

        public void SortSack()
        {
            for (var i = 0; i < m_aSackList[m_nSelectedBagSet].Size() - 1; i++)
            {
                var cSack = m_aSackList[m_nSelectedBagSet].Get(i);
                for (var j = i + 1; j < m_aSackList[m_nSelectedBagSet].Size(); j++)
                {
                    var cSack2 = m_aSackList[m_nSelectedBagSet].Get(j);
                    if (cSack2.GetSrl() > cSack.GetSrl())
                        m_aSackList[m_nSelectedBagSet].Move(i, j);
                }
            }
        }
        
        public void SortSack(int nBagSet)
        {
            for (var i = 0; i < m_aSackList[nBagSet].Size() - 1; i++)
            {
                var cSack = m_aSackList[nBagSet].Get(i);
                for (var j = i + 1; j < m_aSackList[nBagSet].Size(); j++)
                {
                    var cSack2 = m_aSackList[nBagSet].Get(j);
                    if (cSack2.GetSrl() > cSack.GetSrl())
                        m_aSackList[nBagSet].Move(i, j);
                }
            }
        }

        public CSack GetSackByBagIndex(int nSrl)
        {
            for (var i = 0; i < m_aSackList[m_nSelectedBagSet].Size(); i++)
            {
                var cSack = m_aSackList[m_nSelectedBagSet].Get(i);
                if (cSack.GetSrl() == nSrl)
                    return cSack;
            }

            return null;
        }
        
        public CSack GetSackByBagIndex(int nBagSet, int nSrl)
        {
            for (var i = 0; i < m_aSackList[nBagSet].Size(); i++)
            {
                var cSack = m_aSackList[nBagSet].Get(i);
                if (cSack.GetSrl() == nSrl)
                    return cSack;
            }

            return null;
        }
        
        public uint GetSackCount()
        {
            return m_aSackList[m_nSelectedBagSet].Size();
        }
        
        public uint GetSackCount(int nBagSet)
        {
            return m_aSackList[nBagSet].Size();
        }

        protected uint GetSelItemCount()
        {
            return m_cFoundItemList.Size();
        }
        
        protected CItem GetSelItemByIndex(int index)
        {
            return m_cFoundItemList.Get(index);
        }
        
        public uint GetItemCount(ITEM_TYPE eItemType)
        {
            return m_aItemList[(int) eItemType].Size();
        }

        public CItem GetItem(ITEM_TYPE eItemType, int nIndex)
        {
            return m_aItemList[(int) eItemType].Get(nIndex);
        }
        
        public CItem GetItemByPropertyVal(ITEM_TYPE eItemType, ITEM_PROPERTY nPropertyVal)
        {
            for (var i = 0; i < m_aItemList[(int) eItemType].Size(); i++)
            {
                var cItem = m_aItemList[(int) eItemType].Get(i);
                if (cItem != null && cItem.GetPropertyVal() == nPropertyVal)
                    return cItem;
            }

            return null;
        }
        
        public CItem GetItemByItemIndex(ITEM_TYPE eItemType, int nItemIndex)
        {
            for (var i = 0; i < GetItemCount(eItemType); i++)
            {
                var cItem = GetItem(eItemType, i);
                if (cItem.GetIndex() == nItemIndex)
                    return cItem;
            }

            return null;
        }
        
        public CSack GetSack(int index)
        {
            return m_aSackList[m_nSelectedBagSet].Get(index);
        }
        
        public CSack GetSack(int nBagSet, int index)
        {
            return m_aSackList[nBagSet].Get(index);
        }

        private static bool IsLocalInvenSrl(long lInvenSrl)
        {
            return lInvenSrl > long.MaxValue - MAX_ITEM;
        }
        
        public CItem GetItemBySrl(ITEM_TYPE eItemType, long lInvenSrl)
        {
            //if (IsLocalInvenSrl(lInvenSrl)) return null;
            
            for (var i = 0; i < m_aItemList[(int) eItemType].Size(); i++)
            {
                var cInvenItem = m_aItemList[(int) eItemType].Get(i);
                if (cInvenItem != null && cInvenItem.GetInvenSRL() == lInvenSrl)
                    return cInvenItem;
            }

            return null;
        }
        
        public CItem GetItemByCode(ITEM_TYPE eItemType, string szItemCode)
        {
            for (var i = 0; i < m_aItemList[(int) eItemType].Size(); i++)
            {
                var cInvenItem = m_aItemList[(int) eItemType].Get(i);
                if (cInvenItem != null && cInvenItem.GetItemCode() == szItemCode)
                    return cInvenItem;
            }

            return null;
        }

        protected void SelectItem(string szItemId, string szItemCode, int nItemIndex, ITEM_TYPE eItemType, bool bSort = false)
        {
            m_cFoundItemList.Clear();
            if (string.IsNullOrEmpty(szItemId) && string.IsNullOrEmpty(szItemCode) && nItemIndex < 0) return;

            if (nItemIndex != -1)
            {
                for (var i = 0; i < m_aItemList[(int) eItemType].Size(); i++)
                {
                    var cItem = m_aItemList[(int) eItemType].Get(i);
                    if (cItem.GetIndex() == nItemIndex)
                        m_cFoundItemList.Add(cItem);
                }
            }
            else if (eItemType == MAX_ITEM_TYPE)
            {
                for (var i = 0; i < (int) MAX_ITEM_TYPE; i ++)
                for (var j = 0; j < m_aItemList[i].Size(); j++)
                {
                    var cItem = m_aItemList[i].Get(j);
                    if (cItem.IsSameItem(szItemId, szItemCode))
                        m_cFoundItemList.Add(cItem);
                }
            }
            else
            {
                for (var i = 0; i < m_aItemList[(int) eItemType].Size(); i++)
                {
                    var cItem = m_aItemList[(int) eItemType].Get(i);
                    if (cItem.IsSameItem(szItemId, szItemCode))
                        m_cFoundItemList.Add(cItem);
                }
            }

            if (bSort) m_cFoundItemList.Sort();
        }
        
        /* =========================================================================================== */
        /* ==================================== Virtual Functions ==================================== */
        /* =========================================================================================== */

        protected virtual CItem CreateItemObj(ITEM_INST ptItem)
        {
            return CItemSystem.GetInstance().GetItemInfo(ptItem.szItemId, ptItem.szItemCode).eType switch
            {
                IT_WEAPON => ptItem is WEAPONITEM_INST weaponitem ? new CWeaponItem(weaponitem) : null,
                IT_DRESS => ptItem is DRESSITEM_INST dressitem ? new CDressItem(dressitem) : null,
                IT_CHAR => ptItem is CHARITEM_INST charitem ? new CCharItem(charitem) : null,
                IT_FUNC => ptItem is FUNCITEM_INST funcitem ? new CFuncItem(funcitem) : null,
                IT_SACK => ptItem is SACKITEM_INST sackitem ? new CSackItem(sackitem) : null,
                _ => null
            };
        }
        
        protected virtual CSack CreateSackObj(SACK_INST ptSackInst)
        {
            return new CSack(ptSackInst);
        }
        
        public virtual bool IsInvenFull(ITEM_TYPE eItemType)
        {
            return m_aItemList[(int) eItemType].Size() >= MAX_LIST_ITEM;
        }
        
        public virtual CItem AddItem(ITEM_INST ptItem, bool bSort = false, bool bPeriodItem = false)
        {
            short wDayPeriod = -1;
            short wMinutePeriod = -1;
            
            Debug.Assert(ptItem != null);
            if (ptItem == null) return null;

            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(ptItem.szItemId, ptItem.szItemCode);
            Debug.Assert(cItemInfo != null);
            if (cItemInfo == null) return null;

            if (!string.IsNullOrEmpty(ptItem.szItemId))
            {
                var bFound = false;
                
                for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                {
                    if (cItemInfo.aPeriodItem[i].szItemId == ptItem.szItemId)
                    {
                        wDayPeriod = cItemInfo.aPeriodItem[i].wDayPeriod;
                        wMinutePeriod = cItemInfo.aPeriodItem[i].wMinutePeriod;
                        bFound = true;
                        break;
                    }
                }

                if (!bFound) return null;
            }

            for (var i = 0; i < GetItemCount(cItemInfo.eType); i++)
            {
                var cInvenItem = GetItem(cItemInfo.eType, i);
                
                // same item already exists
                if (!cInvenItem.IsSameItem(ptItem.szItemId, ptItem.szItemCode) ||
                    cInvenItem.GetInvenSRL() != ptItem.lInvenSrl) continue;
                
                if (!cInvenItem.GetItemTime().IsEternal() && (wDayPeriod != -1 || wMinutePeriod != -1))
                {
                    if (cItemInfo.eType == IT_WEAPON)
                    {
                        if (wDayPeriod != 0)
                            cInvenItem.GetItemTime().IncreaseTime(wDayPeriod, wMinutePeriod);
                        else
                            cInvenItem.GetItemTime().SetToEternity();

                        return cInvenItem;
                    }
                    
                    if (bPeriodItem)
                    {
                        if (wDayPeriod != 0 || wMinutePeriod != 0)
                            cInvenItem.GetItemTime().IncreaseTime(wDayPeriod, wMinutePeriod);
                        else 
                            cInvenItem.GetItemTime().SetToEternity();

                        return cInvenItem;
                    }

                    for (var j = 0; j < cItemInfo.byPeriodCount; j++)
                    {
                        if (cItemInfo.aPeriodItem[j].szItemId == ptItem.szItemId &&
                            !cItemInfo.aPeriodItem[j].bManualEquip)
                        {
                            if (wDayPeriod != 0 || wMinutePeriod != 0)
                                cInvenItem.GetItemTime().IncreaseTime(wDayPeriod, wMinutePeriod);
                            else 
                                cInvenItem.GetItemTime().SetToEternity();

                            return cInvenItem;
                        }
                    }
                }
                    
                if (cInvenItem.GetInfo().eType == IT_FUNC &&
                    cInvenItem.GetGauge() != MAX_ITEM_GAUGE)
                {
                    // Awaken Jewel
                    if (cInvenItem.GetPropertyVal() == IP_AWAKEN_JEWEL)
                    {
                        if (ptItem.nCurrentGauge <= 0)
                            cInvenItem.SetGauge(ptItem.nGaugeBar + cInvenItem.GetGauge());
                        else
                            cInvenItem.SetGauge(ptItem.nCurrentGauge + cInvenItem.GetGauge());
                    }
                    else
                    {
                        cInvenItem.SetGauge(ptItem.nGaugeBar + cInvenItem.GetGauge());
                    }
                    
                    return cInvenItem;
                }
            }

            var pcInvenItemInstance = CreateItemObj(ptItem);

            Debug.Assert(pcInvenItemInstance != null);
            if (pcInvenItemInstance == null) return null;

            if (cItemInfo.eType != IT_WEAPON ||
                cItemInfo.bRepairYN ||
                pcInvenItemInstance.GetGauge() != 0)
            {
                if (cItemInfo.eType == IT_CHAR)
                {
                    var pcCharItem = (CCharItem) pcInvenItemInstance;
                    var ptCharItem = (CHARITEM_INST) ptItem;
                    
                    if (!pcInvenItemInstance.GetItemTime().IsEternal())
                        pcCharItem.SetPeriodCharacter(true);

                    for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                    {
                        // 0x7FFFFFFF FFFFFFCB
                        //   HIDWORD   LODWORD
                        // 0x00000000 00000001
                        //  if ( SHIDWORD(ptCharItem->aCharFuncItemSrl[a3b]) > 0
                        //  || ptCharItem->aCharFuncItemSrl[a3b] >= 0 && LODWORD(ptCharItem->aCharFuncItemSrl[a3b]) != 0 )

                        if (ptCharItem.nDefaultFuncInvenSrl[i] == 0 ||
                            IsLocalInvenSrl(ptCharItem.nDefaultFuncInvenSrl[i])) continue;
                        var cDefaultFuncItem = 
                            (CFuncItem) GetItemBySrl(IT_FUNC, ptCharItem.nDefaultFuncInvenSrl[i]);

                        if (cDefaultFuncItem == null) continue;
                        cDefaultFuncItem.SetDefaultFuncItem(true);
                        pcCharItem.AddDefaultFuncItem(cDefaultFuncItem, i);
                    }

                    for (var i = 0; i < MAX_DRESS_PART; i++)
                    {
                        for (var layer = 0; layer < MAX_DRESS_LAYER; layer++)
                        {
                            if (ptCharItem.nDefaultDressInvenSrl[i, layer] != 0)
                            {
                                for (var j = 0; j < GetItemCount(IT_DRESS); j++)
                                {
                                    var cDressItem = (CDressItem) GetItem(IT_DRESS, j);
                                    if (cDressItem.GetInvenSRL() == ptCharItem.nDefaultDressInvenSrl[i, layer])
                                    {
                                        pcCharItem.PutOnDress(cDressItem, out _);
                                        break;
                                    }
                                }
                            }
                        }
                        
                        if (pcCharItem.GetDressItem(i, 0) == null)
                        {
                            var cCharItemInfo = pcCharItem.GetInfo();
                            if (cCharItemInfo.aDressPartsItemId[i] != "-")
                            {
                                var bFound = false;
                                for (var j = 0; j < GetItemCount(IT_DRESS); j++)
                                {
                                    var cDressItem = (CDressItem) GetItem(IT_DRESS, j);
                                    if (cDressItem.IsSameItem(cCharItemInfo.aDressPartsItemId[i], null) &&
                                        cDressItem.GetCharacterItem() == null)
                                    {
                                        pcCharItem.PutOnDress(cDressItem, out _);
                                        bFound = true;
                                        break;
                                    }
                                }

                                if (!bFound)
                                    return null;
                            }
                        }
                    }
                }

                var nInvenItemCount = m_aItemList[(int) cItemInfo.eType].Size();
                if (!IsInvenFull(cItemInfo.eType))
                {
                    pcInvenItemInstance.m_nInvenIndex = (int)nInvenItemCount;
                    m_aItemList[(int) cItemInfo.eType].Add(pcInvenItemInstance);
                    
                    if (bSort) m_aItemList[(int) cItemInfo.eType].Sort();
                    
                    return pcInvenItemInstance;
                }
            }

            return null;
        }
        
        public virtual CItem ExtendItem(ITEM_INST ptItem, bool bSort = false, bool bPeriodItem = false)
        {
            short wDayPeriod = -1;
            short wMinutePeriod = -1;
            
            if (ptItem == null) return null;

            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(ptItem.szItemId, ptItem.szItemCode);
            if (cItemInfo == null) return null;

            if (!string.IsNullOrEmpty(ptItem.szItemId))
            {
                var bFound = false;
                
                for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                {
                    if (cItemInfo.aPeriodItem[i].szItemId == ptItem.szItemId)
                    {
                        wDayPeriod = cItemInfo.aPeriodItem[i].wDayPeriod;
                        wMinutePeriod = cItemInfo.aPeriodItem[i].wMinutePeriod;
                        bFound = true;
                        break;
                    }
                }

                if (!bFound) return null;
            }

            for (var i = 0; i < GetItemCount(cItemInfo.eType); i++)
            {
                var cInvenItem = GetItem(cItemInfo.eType, i);
                
                // same item already exists
                if (!cInvenItem.IsSameItem(ptItem.szItemId, ptItem.szItemCode) ||
                    cInvenItem.GetInvenSRL() != ptItem.lInvenSrl) continue;
                
                if (!cInvenItem.GetItemTime().IsEternal() && (wDayPeriod != -1 || wMinutePeriod != -1))
                {
                    if (cItemInfo.eType == IT_WEAPON)
                    {
                        if (wDayPeriod != 0)
                            cInvenItem.GetItemTime().SetItemTime(ref ptItem.tItemTime);
                        else
                            cInvenItem.GetItemTime().SetToEternity();

                        return cInvenItem;
                    }
                        
                    if (bPeriodItem)
                    {
                        if (wDayPeriod != 0 || wMinutePeriod != 0)
                            cInvenItem.GetItemTime().SetItemTime(ref ptItem.tItemTime);
                        else 
                            cInvenItem.GetItemTime().SetToEternity();

                        return cInvenItem;
                    }

                    for (var j = 0; j < cItemInfo.byPeriodCount; j++)
                    {
                        if (cItemInfo.aPeriodItem[j].szItemId == ptItem.szItemId &&
                            !cItemInfo.aPeriodItem[j].bManualEquip)
                        {
                            if (wDayPeriod != 0 || wMinutePeriod != 0)
                                cInvenItem.GetItemTime().SetItemTime(ref ptItem.tItemTime);
                            else 
                                cInvenItem.GetItemTime().SetToEternity();

                            return cInvenItem;
                        }
                    }
                }
                    
                if (cInvenItem.GetInfo().eType == IT_FUNC &&
                    cInvenItem.GetGauge() != MAX_ITEM_GAUGE)
                {
                    // Awaken Jewel
                    if (cInvenItem.GetPropertyVal() == IP_AWAKEN_JEWEL)
                    {
                        if (ptItem.nCurrentGauge <= 0)
                            cInvenItem.SetGauge(ptItem.nGaugeBar + cInvenItem.GetGauge());
                        else
                            cInvenItem.SetGauge(ptItem.nCurrentGauge + cInvenItem.GetGauge());
                    }
                    else
                    {
                        cInvenItem.SetGauge(ptItem.nGaugeBar + cInvenItem.GetGauge());
                    }
                }
            }

            var pcInvenItemInstance = CreateItemObj(ptItem);

            if (pcInvenItemInstance == null) return null;

            if (cItemInfo.GetPropertyVal() == IP_NAMECARD && ((FUNCITEM_INST) ptItem).bFuncUse)
                m_bHasNameCard = true;
            else if ((cItemInfo.GetPropertyVal() == IP_SPRAY || 
                      cItemInfo.GetPropertyVal() == IP_UCC_SPRAY) &&
                     ((FUNCITEM_INST) ptItem).bFuncUse)
                m_bHasSpray = true;
            
            // Awaken jewel
            if (cItemInfo.GetPropertyVal() == IP_AWAKEN_JEWEL)
            {
                if (ptItem.nCurrentGauge > 0 && ptItem.nGaugeBar > 0)
                    pcInvenItemInstance.SetGauge(ptItem.nCurrentGauge);
            }

            if (cItemInfo.eType == IT_WEAPON && 
                !cItemInfo.bRepairYN &&
                pcInvenItemInstance.GetGauge() == 0) return null;
            
            if (cItemInfo.eType == IT_CHAR)
            {
                var pcCharItem = (CCharItem) pcInvenItemInstance;
                var ptCharItem = (CHARITEM_INST) ptItem;
                
                if (!pcInvenItemInstance.GetItemTime().IsEternal())
                    pcCharItem.SetPeriodCharacter(true);

                for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                {
                    // 0x7FFFFFFF FFFFFFCB
                    //   HIDWORD   LODWORD
                    // 0x00000000 00000001
                    //  if ( SHIDWORD(ptCharItem->aCharFuncItemSrl[a3b]) > 0
                    //  || ptCharItem->aCharFuncItemSrl[a3b] >= 0 && LODWORD(ptCharItem->aCharFuncItemSrl[a3b]) != 0 )

                    //if (pcCharItem.GetDefaultFuncItemSrl(i) == 0) continue;
                    if (ptCharItem.nDefaultFuncInvenSrl[i] == 0) continue;
                    var cDefaultFuncItem = 
                        (CFuncItem) GetItemBySrl(IT_FUNC, ptCharItem.nDefaultFuncInvenSrl[i]);

                    if (cDefaultFuncItem == null) continue;
                    cDefaultFuncItem.SetDefaultFuncItem(true);
                    pcCharItem.AddDefaultFuncItem(cDefaultFuncItem, i);
                }

                for (var i = 0; i < MAX_DRESS_PART; i++)
                {
                    for (var layer = 0; layer < MAX_DRESS_LAYER; layer++)
                    {
                        if (ptCharItem.nDefaultDressInvenSrl[i, layer] != 0)
                        {
                            for (var j = 0; j < GetItemCount(IT_DRESS); j++)
                            {
                                var cDressItem = (CDressItem) GetItem(IT_DRESS, j);
                                if (cDressItem.GetInvenSRL() == ptCharItem.nDefaultDressInvenSrl[i, layer])
                                {
                                    pcCharItem.PutOnDress(cDressItem, out _);
                                    break;
                                }
                            }
                        }
                    }
                    
                    if (pcCharItem.GetDressItem(i, 0) == null)
                    {
                        var cCharItemInfo = pcCharItem.GetInfo();
                        if (cCharItemInfo.aDressPartsItemId[i] != "-")
                        {
                            var bFound = false;
                            for (var j = 0; j < GetItemCount(IT_DRESS); j++)
                            {
                                var cDressItem = (CDressItem) GetItem(IT_DRESS, j);
                                if (cDressItem.IsSameItem(cCharItemInfo.aDressPartsItemId[i], null) &&
                                    cDressItem.GetCharacterItem() == null)
                                {
                                    pcCharItem.PutOnDress(cDressItem, out _);
                                    bFound = true;
                                    break;
                                }
                            }

                            if (!bFound)
                                return null;
                        }
                    }
                }
            }

            var nInvenItemCount = m_aItemList[(int) cItemInfo.eType].Size();
            if (nInvenItemCount < MAX_LIST_ITEM)
            {
                pcInvenItemInstance.m_nInvenIndex = (int)nInvenItemCount;
                m_aItemList[(int) cItemInfo.eType].Add(pcInvenItemInstance);
                
                if (bSort) m_aItemList[(int) cItemInfo.eType].Sort();
                
                return pcInvenItemInstance;
            }

            return null;
        }
        
        public virtual void SetBagSet(int nBagSet)
        {
            m_nSelectedBagSet = nBagSet;
        }

        public virtual int GetBagSet()
        {
            return m_nSelectedBagSet;
        }

        public virtual CSack AddSack(SACK_INST ptSackInst)
        {
            if (ptSackInst.aaWeaponItemInvenSRL == null) return null;
            
            var cSack = CreateSackObj(ptSackInst);
            
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++) 
            for (var j = 0; j < g_aWeaponSlotCount[i]; j++)
            {
                if (ptSackInst.aaWeaponItemInvenSRL[i, j] == 0) continue;
                for (var k = 0; k < GetItemCount(IT_WEAPON); k++)
                {
                    var cWeaponItem = (CWeaponItem) GetItem(IT_WEAPON, k);
                    if (cWeaponItem.GetInvenSRL() == ptSackInst.aaWeaponItemInvenSRL[i, j])
                    {
                        cSack.PutInWeapon(cWeaponItem);
                        break;
                    }
                }
            }
            
            var cFuncItem = (CFuncItem) GetItemBySrl(IT_FUNC, ptSackInst.lInvenSrl);
            if (cFuncItem != null)
            {
                cSack.SetBagSetFuncItem(cFuncItem);
                cFuncItem.GetSpecialData().SetSack(cSack);
            }

            cSack.SetInvenIndex((int) m_aSackList[m_nSelectedBagSet].Size());
            m_aSackList[m_nSelectedBagSet].Add(cSack);
            return cSack;
        }
        
        public virtual CSack AddSack(int nBagSet, SACK_INST ptSackInst)
        {
            if (ptSackInst.aaWeaponItemInvenSRL == null) return null;
            
            var cSack = CreateSackObj(ptSackInst);
            
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++) 
            for (var j = 0; j < g_aWeaponSlotCount[i]; j++)
            {
                if (ptSackInst.aaWeaponItemInvenSRL[i, j] == 0) continue;
                for (var k = 0; k < GetItemCount(IT_WEAPON); k++)
                {
                    var cWeaponItem = (CWeaponItem) GetItem(IT_WEAPON, k);
                    if (cWeaponItem.GetInvenSRL() == ptSackInst.aaWeaponItemInvenSRL[i, j])
                    {
                        cSack.PutInWeapon(cWeaponItem);
                        break;
                    }
                }
            }

            var cFuncItem = (CFuncItem) GetItemBySrl(IT_FUNC, ptSackInst.lInvenSrl);
            if (cFuncItem != null)
            {
                cSack.SetBagSetFuncItem(cFuncItem);
                cFuncItem.GetSpecialData().SetSack(cSack);
            }

            cSack.SetInvenIndex((int) m_aSackList[nBagSet].Size());
            m_aSackList[nBagSet].Add(cSack);
            return cSack;
        }

        public virtual int BuyItem(
            string szItemId, long lInvenSrl, long[] aDressItem, long[] aFuncItem,
            int nItemIndex, bool bPeriodItem)
        {
            return BuyItem(szItemId, lInvenSrl, aDressItem, aFuncItem, nItemIndex, 0, bPeriodItem);
        }
        
        public virtual int BuyItem(
            string szItemId, long lInvenSrl, long[] aDressItem, long[] aFuncItem,
            int nItemIndex, int nCurrentGauge, bool bPeriodItem)
        {
            var nPrice = 0;
            
            CItemInfo cItemInfo;
            if (nItemIndex < 0 || nItemIndex > MAX_ITEM)
                cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
            else
                cItemInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);

            if (cItemInfo == null) return -1;

            ITEM_INST tItemInst;
            switch (cItemInfo.eType)
            {
                case IT_WEAPON:
                    tItemInst = new WEAPONITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;
                    
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;
                    AddItem(tItemInst, false, bPeriodItem);

                    return nPrice;
                
                case IT_DRESS:
                    tItemInst = new DRESSITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;

                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;
                    var cDressItem = (CDressItem) AddItem(tItemInst);
                    if (aDressItem == null && cDressItem != null) cDressItem.SetDefaultFuncItem(true);

                    return nPrice;
                
                case IT_CHAR:
                    if (aDressItem == null) return -1;
                    
                    tItemInst = new CHARITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    //tItemInst.lInvenSrl = lInvenSrl;
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;
                    for (var i = 0; i < MAX_DRESS_PART; i++)
                    {
                        if (cItemInfo.aDressPartsItemId[i] == "-" || aDressItem[i] == 0) continue;

                        if (GetItemBySrl(IT_DRESS, aDressItem[i]) == null)
                            BuyItem(cItemInfo.aDressPartsItemId[i], aDressItem[i], null, null, -1, false);

                        ((CHARITEM_INST) tItemInst).nDefaultDressInvenSrl[i, 0] = aDressItem[i];
                    }
                    
                    for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                    {
                        if (cItemInfo.aDefaultFuncItems[i] == "-" || aFuncItem[i] == 0) continue;

                        if (GetItemBySrl(IT_FUNC, aFuncItem[i]) == null)
                            BuyItem(cItemInfo.aDefaultFuncItems[i], aFuncItem[i], null, null, -1, false);

                        ((CHARITEM_INST) tItemInst).nDefaultFuncInvenSrl[i] = aFuncItem[i];
                    }

                    AddItem(tItemInst);

                    return nPrice;
                    
                case IT_FUNC:
                    tItemInst = new FUNCITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;
                    
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        tItemInst.nGaugeBar = cItemInfo.aPeriodItem[i].nUseCount;
                        tItemInst.nCurrentGauge = nCurrentGauge;
                        break;
                    }
                    
                    var cFuncItem = (CFuncItem) AddItem(tItemInst);
                    if (cFuncItem == null) return nPrice;

                    // AI Medical Gun & Intrusion Coin, max. = 999, new version = 99000
                    if (cFuncItem.GetPropertyVal() == IP_MEDICAL_GUN || 
                        cFuncItem.GetPropertyVal() == IP_INTRUSION_COIN)
                    {
                        if (cFuncItem.GetGauge() > MAX_AI_INTRUSION_COIN)
                        {
                            cFuncItem.SetGauge(MAX_AI_INTRUSION_COIN);
                            return 821023;
                        }
                    }
                    
                    // AI Farming Card can only exist in one group
                    if (cFuncItem.GetPropertyVal() == IP_AI_FARMING_CARD)
                    {
                        var nGauge = 0;
                        for (var i = 0; i < GetItemCount(IT_FUNC); i++)
                        {
                            var cExistFuncItem = GetItem(IT_FUNC, i);
                            if (cExistFuncItem == null || 
                                cExistFuncItem.GetPropertyVal() != IP_AI_FARMING_CARD) continue;
                            if (cExistFuncItem.GetExtraVal() != cFuncItem.GetExtraVal()) continue;

                            nGauge += cExistFuncItem.GetGauge();
                        }

                        if (nGauge > 100)
                        {
                            cFuncItem.SetGauge(cFuncItem.GetGauge() - (nGauge - 100));
                        }
                    }
                    
                    // Ring accessory enchant item max. 999
                    if (cFuncItem.GetPropertyVal() == IP_ACCESSORY_ENCHANT ||
                        cFuncItem.GetPropertyVal() == IP_ACCESSORY_BASIC_ENCHANT)
                    {
                        if (cFuncItem.GetGauge() > MAX_ACCESSORY_ENCHANT_ITEM)
                        {
                            cFuncItem.SetGauge(MAX_ACCESSORY_ENCHANT_ITEM);
                            return 821023;
                        }
                    }

                    return nPrice;
                
                case IT_SACK:
                    var cSack = GetSack(cItemInfo.nCharItemId);
                    if (cSack != null)
                    {
                        for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                        {
                            if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                            if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                                cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                            {
                                cSack.GetSackTime().IncreaseTime(
                                    cItemInfo.aPeriodItem[i].wDayPeriod,
                                    cItemInfo.aPeriodItem[i].wMinutePeriod);
                            }
                            else
                            {
                                cSack.GetSackTime().SetToEternity();
                            }

                            nPrice = cItemInfo.aPeriodItem[i].nPrice;
                            break;
                        }
                        
                        cSack.SetEnabled(true);
                    }
                    
                    tItemInst = new SACKITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;
                    
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;

                    AddItem(tItemInst);

                    return nPrice;
                    
                default:
                    return nPrice;
            }
        }
        
        public unsafe long StorageInvenMovement(
            string szItemId, long lInvenSrl, long[] aDressItem, long[] aFuncItem,
            int nItemIndex, int nCurrentGauge, bool bPeriodItem, ITEM_TIME* ptItemTime)
        {
            long nPrice = 0;
            
            CItemInfo cItemInfo;
            if (nItemIndex < 0 || nItemIndex >= MAX_ITEM)
                cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
            else
                cItemInfo = CItemSystem.GetInstance().GetItemInfo(nItemIndex);

            if (cItemInfo == null) return -1;

            ITEM_INST tItemInst;
            switch (cItemInfo.eType)
            {
                case IT_WEAPON:
                    tItemInst = new WEAPONITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;
                    
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }

                        if (ptItemTime != null)
                            tItemInst.tItemTime = *ptItemTime;

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;
                    if (ptItemTime != null)
                        ExtendItem(tItemInst, false, bPeriodItem);
                    else
                        AddItem(tItemInst, false, bPeriodItem);

                    return nPrice;
                
                case IT_DRESS:
                    tItemInst = new DRESSITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;

                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }
                        
                        if (ptItemTime != null)
                            tItemInst.tItemTime = *ptItemTime;

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;

                    CDressItem cDressItem;
                    if (ptItemTime != null)
                        cDressItem = (CDressItem) ExtendItem(tItemInst);
                    else
                        cDressItem = (CDressItem) AddItem(tItemInst);
                    if (aDressItem == null && cDressItem != null) cDressItem.SetDefaultFuncItem(true);

                    return nPrice;
                
                case IT_CHAR:
                    if (aDressItem == null) return -1;
                    
                    tItemInst = new CHARITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    //tItemInst.lInvenSrl = lInvenSrl;
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }
                        
                        if (ptItemTime != null)
                            tItemInst.tItemTime = *ptItemTime;

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;
                    for (var i = 0; i < MAX_DRESS_PART; i++)
                    {
                        if (cItemInfo.aDressPartsItemId[i] == "-" || aDressItem[i] == 0) continue;

                        if (GetItemBySrl(IT_DRESS, aDressItem[i]) == null)
                        {
                            if (ptItemTime != null)
                                StorageInvenMovement(cItemInfo.aDressPartsItemId[i], aDressItem[i], null, null, -1, 0, false, ptItemTime);
                            else
                                BuyItem(cItemInfo.aDressPartsItemId[i], aDressItem[i], null, null, -1, false);
                        }

                        ((CHARITEM_INST) tItemInst).nDefaultDressInvenSrl[i, 0] = aDressItem[i];
                    }
                    
                    for (var i = 0; i < MAX_PERIOD_CHAR_FUNC; i++)
                    {
                        if (cItemInfo.aDefaultFuncItems[i] == "-" || aFuncItem[i] == 0) continue;

                        if (GetItemBySrl(IT_FUNC, aFuncItem[i]) == null)
                        {
                            if (ptItemTime != null)
                                StorageInvenMovement(cItemInfo.aDefaultFuncItems[i], aFuncItem[i], null, null, -1, 0, false, ptItemTime);
                            else
                                BuyItem(cItemInfo.aDefaultFuncItems[i], aFuncItem[i], null, null, -1, false);
                        }

                        ((CHARITEM_INST) tItemInst).nDefaultFuncInvenSrl[i] = aFuncItem[i];
                    }

                    if (ptItemTime != null)
                        ExtendItem(tItemInst);
                    else
                        AddItem(tItemInst);

                    return nPrice;
                    
                case IT_FUNC:
                    tItemInst = new FUNCITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;
                    
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }
                        
                        if (ptItemTime != null)
                            tItemInst.tItemTime = *ptItemTime;

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        tItemInst.nGaugeBar = cItemInfo.aPeriodItem[i].nUseCount;
                        tItemInst.nCurrentGauge = nCurrentGauge;
                        break;
                    }

                    CFuncItem cFuncItem;
                    if (ptItemTime != null)
                        cFuncItem = (CFuncItem) ExtendItem(tItemInst);
                    else
                        cFuncItem = (CFuncItem) AddItem(tItemInst);
                   
                    if (cFuncItem == null) return nPrice;

                    // AI Medical Gun & Intrusion Coin, max. = 999, new version = 99000
                    if (cFuncItem.GetPropertyVal() == IP_MEDICAL_GUN || 
                        cFuncItem.GetPropertyVal() == IP_INTRUSION_COIN)
                    {
                        if (cFuncItem.GetGauge() > MAX_AI_INTRUSION_COIN)
                        {
                            cFuncItem.SetGauge(MAX_AI_INTRUSION_COIN);
                            return 821053;
                        }
                    }
                    
                    // AI Farming Card can only exist in one group
                    if (cFuncItem.GetPropertyVal() == IP_AI_FARMING_CARD)
                    {
                        var nGauge = 0;
                        for (var i = 0; i < GetItemCount(IT_FUNC); i++)
                        {
                            var cExistFuncItem = GetItem(IT_FUNC, i);
                            if (cExistFuncItem == null ||
                                cExistFuncItem.GetPropertyVal() != IP_AI_FARMING_CARD) continue;
                            if (cExistFuncItem.GetExtraVal() != cFuncItem.GetExtraVal()) continue;

                            nGauge += cExistFuncItem.GetGauge();
                        }

                        if (nGauge > 100)
                        {
                            cFuncItem.SetGauge(cFuncItem.GetGauge() - (nGauge - 100));
                        }
                    }
                    
                    // Ring accessory enchant item max. 999
                    if (cFuncItem.GetPropertyVal() == IP_ACCESSORY_ENCHANT ||
                        cFuncItem.GetPropertyVal() == IP_ACCESSORY_BASIC_ENCHANT)
                    {
                        if (cFuncItem.GetGauge() > MAX_ACCESSORY_ENCHANT_ITEM)
                        {
                            cFuncItem.SetGauge(MAX_ACCESSORY_ENCHANT_ITEM);
                            return 821023;
                        }
                    }

                    return nPrice;
                
                case IT_SACK:
                    var cSack = GetSack(cItemInfo.nCharItemId);
                    if (cSack != null)
                    {
                        for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                        {
                            if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                            if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                                cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                            {
                                cSack.GetSackTime().IncreaseTime(
                                    cItemInfo.aPeriodItem[i].wDayPeriod,
                                    cItemInfo.aPeriodItem[i].wMinutePeriod);

                                if (ptItemTime != null)
                                    cSack.SetSackTime(*ptItemTime);
                            }
                            else
                            {
                                cSack.GetSackTime().SetToEternity();
                            }

                            nPrice = cItemInfo.aPeriodItem[i].nPrice;
                            break;
                        }
                        
                        cSack.SetEnabled(true);
                    }
                    
                    tItemInst = new SACKITEM_INST();
                    tItemInst.szItemId = szItemId;
                    tItemInst.szItemCode = cItemInfo.szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;
                    
                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId != szItemId) continue;

                        if (cItemInfo.aPeriodItem[i].wDayPeriod > 0 ||
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tItemInst.tItemTime.wYear = 0;
                            tItemInst.tItemTime.wMonth = 0;
                            tItemInst.tItemTime.wDay = cItemInfo.aPeriodItem[i].wDayPeriod;
                            tItemInst.tItemTime.wHour = 0;
                            tItemInst.tItemTime.wMinute = (ushort) cItemInfo.aPeriodItem[i].wMinutePeriod;
                        }
                        
                        if (ptItemTime != null)
                            tItemInst.tItemTime = *ptItemTime;

                        nPrice = cItemInfo.aPeriodItem[i].nPrice;
                        break;
                    }

                    tItemInst.nGaugeBar = cItemInfo.nUseCount;
                    tItemInst.nCurrentGauge = nCurrentGauge;

                    if (ptItemTime != null)
                        ExtendItem(tItemInst);
                    else
                        AddItem(tItemInst);

                    return nPrice;
                    
                default:
                    return nPrice;
            }
        }
    }
}