using System.Collections.Generic;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.Sack;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.MM_PK;
using static DBGWMGR.E_GDBGW_DEFS;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.Inventory
{
    public class CServerInven : CInven
    {
        private List<object> m_lstQueryParams;
        private CCharItem m_cMainCharacter;
        private CSack m_cMainSack;
        private bool m_bHasMainWeapon;
        private List<CVVIPItem> m_lstVVIPItems;
        private List<long> m_lstWaveFavorites;

        public CServerInven()
        {
            m_lstQueryParams = new List<object>();
            m_cMainSack = null;
            m_bHasMainWeapon = false;
            m_lstVVIPItems = new List<CVVIPItem>();
            m_lstWaveFavorites = new List<long>(20);
        }

        public ITEM_INST CreateAddItemInstance(ITEM_TYPE eItemType)
        {
            return eItemType switch
            {
                ITEM_TYPE.IT_WEAPON => new WEAPONITEM_INST(),
                ITEM_TYPE.IT_DRESS => new DRESSITEM_INST(),
                ITEM_TYPE.IT_CHAR => new CHARITEM_INST(),
                ITEM_TYPE.IT_FUNC => new FUNCITEM_INST(),
                ITEM_TYPE.IT_SACK => new SACKITEM_INST(),
                _ => null
            };
        }
        
        public new bool DeleteItem(ITEM_TYPE eItemType, int nInvenIndex)
        {
            var cItem = GetItem(eItemType, nInvenIndex);
            if (cItem == null) return false;

            if (cItem.GetPropertyVal() == IP_WAVE_CARD)
            {
                m_lstWaveFavorites.Remove(cItem.GetInvenSRL());
            }

            return base.DeleteItem(eItemType, nInvenIndex);
        }

        public bool UpdateCharItem(ref PROTO_UPDATECHARITEM_REQ ptProtoUpdateCharItemReq, long lUSN)
        {
            var cCharItem = (CCharItem) GetItemByItemIndex(ITEM_TYPE.IT_CHAR, ptProtoUpdateCharItemReq.nCharItemIndex);
            if (cCharItem == null) return false;
            
            RemoveCharVVIPItems(cCharItem);

            var aDressItems = new CDressItem[P_SZ.MAX_DRESS_PART, P_SZ.MAX_DRESS_LAYER];
            for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
            for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j ++)
            {
                if (ptProtoUpdateCharItemReq.aNewDressItemIndex[i * P_SZ.MAX_DRESS_LAYER + j] < 0)
                    aDressItems[i, j] = null;
                else
                {
                    var cDressItem = (CDressItem) GetItem(ITEM_TYPE.IT_DRESS, 
                        ptProtoUpdateCharItemReq.aNewDressItemIndex[i * P_SZ.MAX_DRESS_LAYER + j]);
                    aDressItems[i, j] = cDressItem;
                    if (!FameSystem.GetInstance().CanDressOn(cCharItem, aDressItems[i, j]))
                        return false;
                }
            }

            if (!cCharItem.Update(aDressItems)) return false;
            if (!DBUpdateParts(cCharItem, lUSN)) return false;

            UpdateCharVVIPItems(cCharItem);
            return true;
        }
        
        public int GetVVIPFunctionEffectValue(int nFunctionType, int nEffectType, bool bSum = false)
        {
            var nTotalEffectValue = 0;
            
            foreach (var cVVIPItem in m_lstVVIPItems)
            {
                if (cVVIPItem == null) continue;
                var nEffectValue = cVVIPItem.FindEffectValue(nFunctionType, nEffectType);
                if (nEffectValue == 0) continue;

                if (bSum)
                    nTotalEffectValue += nEffectValue;
                else
                    return nEffectValue;
            }

            return nTotalEffectValue;
        }

        private void UpdateCharVVIPItems(CCharItem cCharItem)
        {
            if (cCharItem == null) return;

            for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
            for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j++)
            {
                var cDressItem = cCharItem.GetDressItem(i, j);
                if (cDressItem == null || cDressItem.IsDefaultFuncItem()) continue;

                UpdateVVIPItem(cDressItem.GetIndex(), cDressItem.GetInvenSRL(), true);
            }
        }
        
        private void RemoveCharVVIPItems(CCharItem cCharItem)
        {
            if (cCharItem == null) return;
            
            for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
            for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j++)
            {
                var cDressItem = cCharItem.GetDressItem(i, j);
                if (cDressItem == null || cDressItem.IsDefaultFuncItem()) continue;

                RemoveVVIPItem(cDressItem.GetInvenSRL());
            }
        }

        public bool UpdateSack(ref PROTO_UPDATESACK_REQ ptProtoUpdateSackReq, CMMUserContext cContext)
        {
            var cSack = GetSack(ptProtoUpdateSackReq.nSackIndex);
            if (cSack == null || !cSack.IsEnabled()) return false;
            RemoveSackVVIPItems(cSack);
            
            var aWeapons = new CWeaponItem[(int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY, P_SZ.MAX_WEAPON_SLOT];
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++)
            for (var j = 0; j < P_SZ.g_aWeaponSlotCount[i]; j++)
            {
                var cWeaponItem = cSack.GetWeaponItem((WEAPON_CATEGORY) i, j);
                if (cWeaponItem != null)
                {
                    if (cWeaponItem.IsWeeklyWeapon())
                    {
                        var cWeeklyWeapon = cContext.tStatInfo.lstWeeklyWeapons.Find(x => x.lClientInvenSrl == cWeaponItem.GetInvenSRL());
                        if (cWeeklyWeapon == null)
                        {
                            CServerLog.GetLogger().error("critical!!! cWeeklyWeapon is null in save sack!!!");
                            return false;
                        }
                        
                        CServerDataManager.AExecuteGameQuery(QUERY_UPDATE_WEEKLY_WEAPON_EQUIP_STATUS,
                            null, null, -1, cContext.tStatInfo.nUserID, cWeeklyWeapon.lSrl);
                    }
                }
                    
                if (ptProtoUpdateSackReq.aaNewWeaponItemIndex[i * P_SZ.MAX_WEAPON_SLOT + j] < 0)
                    aWeapons[i, j] = null;
                else
                {
                    var cItem = (CWeaponItem) GetItem(ITEM_TYPE.IT_WEAPON,
                        ptProtoUpdateSackReq.aaNewWeaponItemIndex[i * P_SZ.MAX_WEAPON_SLOT + j]);
                    aWeapons[i, j] = cItem;
                }
            }

            if (!cSack.Update(aWeapons)) return false;
            if (!DBUpdateSack(cSack, cContext)) return false;

            UpdateSackVVIPItems(cSack);

            return true;
        }

        private void UpdateSackVVIPItems(CSack cSack)
        {
            if (cSack == null || !cSack.IsEnabled()) return;
            
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i++)
            for (var j = 0; j < P_SZ.g_aWeaponSlotCount[i]; j++)
            {
                var cWeaponItem = cSack.GetWeaponItem((WEAPON_CATEGORY) i, j);
                if (cWeaponItem == null) continue;
                
                UpdateVVIPItem(cWeaponItem.GetIndex(), cWeaponItem.GetInvenSRL(), true);
            }
        }
        
        private void RemoveSackVVIPItems(CSack cSack)
        {
            if (cSack == null || !cSack.IsEnabled()) return;
            
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i++)
            for (var j = 0; j < P_SZ.g_aWeaponSlotCount[i]; j++)
            {
                var cWeaponItem = cSack.GetWeaponItem((WEAPON_CATEGORY) i, j);
                if (cWeaponItem == null) continue;
                
                RemoveVVIPItem(cWeaponItem.GetInvenSRL());
            }
        }

        public void LoadVVIPItems()
        {
            for (var n = 0; n < GetSackCount(); n++)
            {
                var cSack = GetSack(n);
                if (!cSack.IsEnabled()) continue;

                UpdateVVIPItem(cSack.GetItemIndex(), cSack.GetSrl(), true);
                
                for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++)
                for (var j = 0; j < P_SZ.g_aWeaponSlotCount[i]; j++)
                {
                    var cWeaponItem = cSack.GetWeaponItem((WEAPON_CATEGORY) i, j);
                    if (cWeaponItem == null) continue;
                
                    UpdateVVIPItem(cWeaponItem.GetIndex(), cWeaponItem.GetInvenSRL(), true);
                }
            }
        }

        public bool RemoveVVIPItem(long lInvenSrl)
        {
            var index = m_lstVVIPItems.FindIndex(x => x.GetInvenSRL() == lInvenSrl);
            if (index >= 0)
            {
                m_lstVVIPItems.RemoveAt(index);
                return true;
            }

            return false;
        }

        public bool AddVVIPItem(int nItemIndex, long lInvenSrl)
        {
            if (!CVVIPSystem.GetInstance().IsVVIPItem(nItemIndex, out var cVVIPItemInfo)) return false;
            
            var index = m_lstVVIPItems.FindIndex(x => x.GetInvenSRL() == lInvenSrl);
            if (index >= 0)
                m_lstVVIPItems[index].Update(cVVIPItemInfo, nItemIndex, lInvenSrl);
            else
                m_lstVVIPItems.Add(new CVVIPItem(cVVIPItemInfo, nItemIndex, lInvenSrl));

            return true;
        }
        
        public bool UpdateVVIPItem(int nItemIndex, long lInvenSrl, bool bAdd = true)
        {
            if (!CVVIPSystem.GetInstance().IsVVIPItem(nItemIndex, out _)) return false;

            if (bAdd)
                AddVVIPItem(nItemIndex, lInvenSrl);
            else
                RemoveVVIPItem(lInvenSrl);

            return true;
        }

        public bool HasVVIPKillDeathRollbackWeapon()
        {
            foreach (var item in m_lstVVIPItems)
            {
                if (item.FindEffectExist(0, 2))
                    return true;
            }

            return false;
        }

        public uint GetVVIPItemCount()
        {
            return (uint) m_lstVVIPItems.Count;
        }
        
        public bool HaveVVIPItem()
        {
            return GetVVIPItemCount() != 0;
        }
        
        public List<CVVIPItem> GetVVIPItemList()
        {
            return m_lstVVIPItems;
        }

        private unsafe bool DBUpdateSack(CSack cSack, CMMUserContext cContext)
        {
            PROTO_SACK_INST tSackInst;
            
            cSack.GetInst(&tSackInst, 2);
            
            m_lstQueryParams.Clear();
            for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++)
            for (var j = 0; j < P_SZ.g_aWeaponSlotCount[i]; j++)
            {
                var lInvenSrl = tSackInst.aaWeaponItemInvenSRL[i * P_SZ.MAX_WEAPON_SLOT + j];
                
                var cItem = cSack.GetWeaponItem((WEAPON_CATEGORY) i, j);
                
                var szInvenSrl = lInvenSrl.ToString();
                if (cItem != null && cItem.IsWeeklyWeapon())
                {
                    szInvenSrl = "0";

                    var cWeeklyWeapon = cContext.tStatInfo.lstWeeklyWeapons.Find(x => x.lClientInvenSrl == lInvenSrl);
                    if (cWeeklyWeapon == null)
                    {
                        CServerLog.GetLogger().error("critical!!! cWeeklyWeapon is null in save sack!!!");
                        return false;
                    }

                    if (!CServerDataManager.AExecuteGameQuery(QUERY_UPDATE_WEEKLY_WEAPON_EQUIP_STATUS, null, null,
                        tSackInst.nSackSRL, cContext.tStatInfo.nUserID, cWeeklyWeapon.lSrl))
                    {
                        return false;
                    }
                }

                if (i == (int) WEAPON_CATEGORY.WC_KNIFE)
                {
                    var cKnifeItem = cSack.GetWeaponItem(WEAPON_CATEGORY.WC_KNIFE, j);
                    if (cKnifeItem != null && cKnifeItem.IsDefaultFuncItem())
                        szInvenSrl = "0";
                }
                
                m_lstQueryParams.Add(szInvenSrl);
                if (i == (int) WEAPON_CATEGORY.WC_THROW)
                {
                    for (var k = 0; k < P_SZ.MAX_WEAPON_SLOT - P_SZ.g_aWeaponSlotCount[i]; k ++)
                        m_lstQueryParams.Add("0");
                }
            }
            m_lstQueryParams.Add(cContext.tStatInfo.nUserID);
            m_lstQueryParams.Add(tSackInst.nSackSRL);
            
            return CServerDataManager.AExecuteGameQuery(QUERY_UPDATE_USER_SACK, null, null, m_lstQueryParams.ToArray());
        }

        public bool DBUpdateParts(CCharItem cCharItem, long lUSN)
        {
            m_lstQueryParams.Clear();
            for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
            for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j ++)
            {
                var cDressItem = cCharItem.GetDressItem(i, j);
                if (cDressItem == null || cDressItem.IsDefaultFuncItem())
                {
                    m_lstQueryParams.Add("0");
                }
                else
                {
                    m_lstQueryParams.Add(cDressItem.GetInvenSRL());
                }
            }
            m_lstQueryParams.Add(lUSN);
            m_lstQueryParams.Add(cCharItem.GetItemID());

            return CServerDataManager.AExecuteGameQuery(QUERY_UPDATE_CHAR_PARTS, null, null, m_lstQueryParams.ToArray());
        }

        public void SetHasMainWeapon(bool bHasMainWeapon)
        {
            m_bHasMainWeapon = bHasMainWeapon;
        }

        public CSack GetMainSack()
        {
            return m_cMainSack;
        }

        public CCharItem GetMainCharacter()
        {
            var nCharCount = GetItemCount(ITEM_TYPE.IT_CHAR);
            for (var i = 0; i < nCharCount; i++)
            {
                if (GetItem(ITEM_TYPE.IT_CHAR, i) == m_cMainCharacter)
                    return m_cMainCharacter;
            }

            if (m_cMainCharacter != null)
                CServerLog.GetLogger().error("INVALID MAIN CHARACTER! {0}, {1}", m_cMainCharacter, m_cMainCharacter.GetItemID());
            else
                CServerLog.GetLogger().error("INVALID MAIN CHARACTER! main char is NULL!");

            CCharItem cCharItem = null;
            if (nCharCount > 0)
                cCharItem = (CCharItem) GetItem(ITEM_TYPE.IT_CHAR, 0);

            if (cCharItem != null)
                CServerLog.GetLogger().error("INVALID MAIN CHARACTER! returns first char {0}, {1}", cCharItem, cCharItem.GetItemID());
            else
                CServerLog.GetLogger().error("INVALID MAIN CHARACTER! returns NULL!");
            
            return cCharItem;
        }

        public bool SetMainCharByID(string szItemId)
        {
            SelectItem(szItemId, null, -1, ITEM_TYPE.IT_CHAR);
            
            if (GetSelItemCount() != 1) return false;
            
            m_cMainCharacter = (CCharItem) GetSelItemByIndex(0);
            SetMainChar(m_cMainCharacter);
            
            return true;
        }
        
        public bool SetMainCharByInvenIndex(int nIndex)
        {
            var cCharItem = (CCharItem) GetItem(ITEM_TYPE.IT_CHAR, nIndex);
            if (cCharItem == null) return false;

            m_cMainCharacter = cCharItem;
            SetMainChar(m_cMainCharacter);
            
            return true;
        }
        
        public bool SetMainCharByItemIndex(int nIndex)
        {
            SelectItem(null, null, nIndex, ITEM_TYPE.IT_CHAR);
            
            if (GetSelItemCount() != 1) return false;
            
            m_cMainCharacter = (CCharItem) GetSelItemByIndex(0);
            SetMainChar(m_cMainCharacter);
            
            return true;
        }
        
        public bool SetMainSackBySRL(int nSrl)
        {
            for (var i = 0; i < GetSackCount(); i++)
            {
                var cSack = GetSack(i);
                if (cSack.GetSrl() == nSrl)
                {
                    m_cMainSack = cSack;
                    return true;
                }
            }

            return false;
        }

        public List<long> GetWaveFavoriteList()
        {
            return m_lstWaveFavorites;
        }
        
        public unsafe void CopyItemInst(ITEM_TYPE eItemType, byte* pInstBuffer, int caller)
        {
            for (var i = 0; i < GetItemCount(eItemType); i++)
            {
                GetItem(eItemType, i).GetInst((PROTO_ITEM_INST*)pInstBuffer, caller);
                pInstBuffer += P_SZ.PROTO_INVEN_ITEM_SIZE_ARRAY[(int) eItemType];
            }
        }
        
        public unsafe void CopyItemInst(uint nStartIndex, uint nCount, ITEM_TYPE eItemType, 
            byte* pInstBuffer, int caller)
        {
            for (var i = nStartIndex; i < nStartIndex + nCount; i++)
            {
                GetItem(eItemType, (int) i).GetInst((PROTO_ITEM_INST*)pInstBuffer, caller);
                pInstBuffer += P_SZ.PROTO_INVEN_ITEM_SIZE_ARRAY[(int) eItemType];
            }
        }
        
        public unsafe void CopySackInst(byte* pInstBuffer, int nBagSet, int caller)
        {
            for (var i = 0; i < GetSackCount(nBagSet); i++)
            {
                GetSack(nBagSet, i).GetInst((PROTO_SACK_INST*)pInstBuffer, caller);
                pInstBuffer += sizeof(PROTO_SACK_INST);
            }
        }
    }
}