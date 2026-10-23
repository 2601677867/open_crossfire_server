using System.Diagnostics;
using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Inventory.Common
{
    public class CStaticList<T> where T : CListItem
    {
        private readonly T[] m_aItems;
        private uint m_nSize;

        public CStaticList()
        {
            m_aItems = new T[MAX_LIST_ITEM];
            m_nSize = 0;
        }

        public void Clear()
        {
            m_nSize = 0;
        }

        public void Add(T cItem)
        {
            Debug.Assert(!(m_nSize >= MAX_LIST_ITEM));
            if (m_nSize >= MAX_LIST_ITEM) return;
            
            Debug.Assert(cItem != null);
            if (cItem == null) return;
            
            m_aItems[m_nSize] = cItem;
            m_nSize++;
        }

        public void Delete(int nIndex)
        {
            Debug.Assert(nIndex >= 0 && nIndex < m_nSize);
            if (nIndex < 0) return;
            if (nIndex >= m_nSize) return;

            for (var i = nIndex; i < m_nSize - 1; i++)
                m_aItems[i] = m_aItems[i + 1];
            m_nSize--;
        }

        public void Sort()
        {
            if (m_nSize < 1) return;
            
            for (var i = 0; i < m_nSize - 1; i++) 
            for (var j = i + 1; j < m_nSize; j++) 
                if (m_aItems[j] < m_aItems[i]) Move(j, i);
        }

        public void Move(int nIndex, int nNewIndex)
        {
            Debug.Assert(nIndex >= 0 && nIndex < m_nSize);
            if (nIndex < 0 || nIndex >= m_nSize) return;
            Debug.Assert(nNewIndex >= 0 && nNewIndex < m_nSize);
            if (nNewIndex < 0 || nNewIndex >= m_nSize) return;
            
            var original = m_aItems[nIndex];
            for (var i = nIndex; i < m_nSize - 1; i++)
                m_aItems[i] = m_aItems[i + 1];
            for (var i = --m_nSize - 1; i >= nNewIndex; i--)
                m_aItems[i + 1] = m_aItems[i];
            m_aItems[nNewIndex] = original;
            ++m_nSize;
        }

        public uint Size()
        {
            return m_nSize;
        }

        public T Get(int nIndex)
        {
            if (nIndex >= MAX_LIST_ITEM) return null;
            if (nIndex >= 0 && nIndex < m_nSize)
                return m_aItems[nIndex];

            return null;
        }
    }
}