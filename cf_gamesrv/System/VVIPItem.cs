using System.Collections.Generic;
using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.System
{
    public class CVVIPItem
    {
        private CVVIPItemInfo m_cVVIPItemInfo;
        private int m_nItemIndex;
        private long m_lInvenSrl;

        public CVVIPItem(CVVIPItemInfo cVVIPItemInfo, int nItemIndex, long lInvenSrl)
        {
            m_cVVIPItemInfo = cVVIPItemInfo;
            m_nItemIndex = nItemIndex;
            m_lInvenSrl = lInvenSrl;
        }
        
        public void Update(CVVIPItemInfo cVVIPItemInfo, int nItemIndex, long lInvenSrl)
        {
            m_cVVIPItemInfo = cVVIPItemInfo;
            m_nItemIndex = nItemIndex;
            m_lInvenSrl = lInvenSrl;
        }

        public int FindEffectValue(int nFunctionType, int nEffectType)
        {
            for (var i = 0; i < m_cVVIPItemInfo.m_nFunctionCount; i++)
            {
                if (m_cVVIPItemInfo.m_aFunctions[i].nFunctionType == nFunctionType &&
                    m_cVVIPItemInfo.m_aFunctions[i].nEffectType == nEffectType)
                    return m_cVVIPItemInfo.m_aFunctions[i].nEffectValue;
            }

            return 0;
        }
        
        public bool FindEffectExist(int nFunctionType, int nEffectType)
        {
            for (var i = 0; i < m_cVVIPItemInfo.m_nFunctionCount; i++)
            {
                if (m_cVVIPItemInfo.m_aFunctions[i].nFunctionType == nFunctionType &&
                    m_cVVIPItemInfo.m_aFunctions[i].nEffectType == nEffectType)
                    return true;
            }

            return false;
        }

        public CVVIPItemInfo GetVVIPItemInfo()
        {
            return m_cVVIPItemInfo;
        }

        public int GetItemIndex()
        {
            return m_nItemIndex;
        }

        public long GetInvenSRL()
        {
            return m_lInvenSrl;
        }
        
        public static uint CopyToStruct(List<CVVIPItem> lstVVIPItems, ref VVIP_ITEM[] aVVIPItems)
        {
            uint dwCount = 0;
            
            foreach (var cVVIPItem in lstVVIPItems)
            {
                aVVIPItems[dwCount].m_nItemIndex = cVVIPItem.GetItemIndex();
                aVVIPItems[dwCount].m_aBuffs = new byte[P_SZ.MAX_VVIP_ITEM_SPECIAL_BUFFS];
                for (var i = 0; i < P_SZ.MAX_VVIP_ITEM_SPECIAL_BUFFS; i++)
                    aVVIPItems[dwCount].m_aBuffs[i] = 1;
                aVVIPItems[dwCount].m_nSpecialBuff = -1;
                
                if (dwCount > P_SZ.MAX_VVIP_ITEM_NUM) break;
                
                dwCount++;
            }

            return dwCount;
        }
    }
}