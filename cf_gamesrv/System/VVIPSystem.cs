using System;
using System.Collections.Generic;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.System
{
    public class CVVIPFunctionInfo
    {
        public int nFunctionNo;
        public int nEffectType;
        public int nEffectValue;
        public int nFunctionType;
        public int nServerType;
    }
    
    public class CVVIPItemInfo
    {
        public CItemInfo m_cItemInfo;
        public int m_nItemIndex;
        public int m_nFunctionCount;
        public CVVIPFunctionInfo[] m_aFunctions;

        public CVVIPItemInfo()
        {
            m_aFunctions = new CVVIPFunctionInfo[P_SZ.MAX_VVIP_ITEM_FUNCTION_NUM];
        }

        public bool AddFunction(int nFunctionNo)
        {
            var cVVIPFunctionInfo = CVVIPSystem.GetInstance().GetVVIPFunctionInfo(nFunctionNo);
            if (cVVIPFunctionInfo == null) return false;
            if (m_nFunctionCount >= P_SZ.MAX_VVIP_ITEM_FUNCTION_NUM) return false;

            m_aFunctions[m_nFunctionCount] = cVVIPFunctionInfo;
            m_nFunctionCount++;
            return true;
        }
    }
    
    public class CVVIPSystem : CSingleton<CVVIPSystem>
    {
        private readonly Dictionary<int, CVVIPFunctionInfo> m_dicVVIPFunctions;
        private readonly Dictionary<int, CVVIPItemInfo> m_dicVVIPItemInfos;

        public CVVIPSystem()
        {
            m_dicVVIPItemInfos = new Dictionary<int, CVVIPItemInfo>();
            m_dicVVIPFunctions = new Dictionary<int, CVVIPFunctionInfo>();
        }

        public CVVIPFunctionInfo GetVVIPFunctionInfo(int nFunctionNo)
        {
            return m_dicVVIPFunctions.TryGetValue(nFunctionNo, out var cVVIPFunctionInfo) ? cVVIPFunctionInfo : null;
        }
        
        private bool LoadVVIPFunctionInfo()
        {
            CServerLog.PrintContentsLog("==[VVIP Effect]==");
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_SELECT_VVIP_ITEM_FUNCTION_INFO, out var cParser);
            
            if (!bSuccess) return false;
            
            while (cParser.Peek())
            {
                // FUNCTION_NO, EFFECT, FUNCTION_TYPE, EFFECT_TYPE, SERVER_TYPE
                var nFunctionNo = cParser.GetInt(1);
                var nEffect = cParser.GetInt(2);
                var nFunctionType = cParser.GetInt(3);
                var nEffectType = cParser.GetInt(4);
                var nServerType = cParser.GetInt(5);

                CServerLog.PrintContentsLog(
                    "SRL: {0,-4} @ Effect: {1,-4}, FunctionType: {2,-4}, EffectType: {3,-4}, ServerType: {4,-4}",
                    nFunctionNo, nEffect, nFunctionType, nEffectType, nServerType);
                
                AddVVIPFunctionInfo(nFunctionNo, nEffect, nFunctionType, nEffectType, nServerType);
            }

            return true;
        }

        private bool LoadVVIPItems()
        {
            CServerLog.PrintContentsLog("==[VVIP Item]==");
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_SELECT_VVIP_ITEMS, out var cParser);
            
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                // ITEM_INDEX, FUNCTION_NO
                var nItemIndex = cParser.GetInt(1);

                if (nItemIndex > P_SZ.MAX_ITEM) continue;
                
                var nFunctionNo = cParser.GetInt(2);
                AddVVIPItem(nItemIndex, nFunctionNo, CItemSystem.GetInstance().GetItemInfo(nItemIndex));
                CServerLog.PrintContentsLog(
                    "ITEM_INDEX: {0,-4} @ Effect: {1,-4}", 
                    nItemIndex, nFunctionNo);
            }

            return true;
        }
        
        public bool LoadVVIPSystemInfo()
        {
            if (!LoadVVIPFunctionInfo()) return false;
            if (!LoadVVIPItems()) return false;

            return true;
        }
        
        public bool IsVVIPItem(int nItemIndex, out CVVIPItemInfo cVVIPItemInfo)
        {
            return m_dicVVIPItemInfos.TryGetValue(nItemIndex, out cVVIPItemInfo);
        }

        private void AddVVIPItem(int nItemIndex, int nFunctionNo, CItemInfo cItemInfo)
        {
            var bExist = m_dicVVIPItemInfos.TryGetValue(nItemIndex, out var cVVIPItemInfo);
            if (!bExist)
            {
                cVVIPItemInfo = new CVVIPItemInfo();
                cVVIPItemInfo.m_nItemIndex = nItemIndex;
                cVVIPItemInfo.m_cItemInfo = cItemInfo;
            }

            if (cVVIPItemInfo != null)
            {
                var bSuccess = cVVIPItemInfo.AddFunction(nFunctionNo);
                if (!bExist) m_dicVVIPItemInfos[nItemIndex] = cVVIPItemInfo;
            }
        }

        private void AddVVIPFunctionInfo(int nFunctionNo, int nEffect, int nFunctionType, int nEffectType, int nServerType)
        {
            m_dicVVIPFunctions[nFunctionNo] = new CVVIPFunctionInfo
            {
                nFunctionNo = nFunctionNo,
                nEffectType = nEffectType,
                nEffectValue = nEffect,
                nFunctionType = nFunctionType,
                nServerType = nServerType
            };
        }
    }
}