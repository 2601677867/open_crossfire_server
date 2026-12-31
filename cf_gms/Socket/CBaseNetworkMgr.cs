using cf_gms.Config;
using cf_gms.Log;

namespace cf_gms.Socket
{
    /// <summary>
    ///     Context pool indexed by client key. This is the C# stand-in for the slot table at
    ///     mgr+0x44 (slot stride 0x88D4) looked up by 0x402E70 / 0x402ED0.
    /// </summary>
    public class CBaseNetworkMgr
    {
        protected readonly object m_pPoolLock = new object();
        protected CGmsUserContext[] m_aContextPool;

        public CBaseNetworkMgr(int connections)
        {
            m_aContextPool = new CGmsUserContext[connections];
        }

        private bool IsValidClientKey(int iClientKey)
        {
            return iClientKey >= 0 && iClientKey < m_aContextPool.Length;
        }

        public CGmsUserContext GetSocketContext(int iClientKey)
        {
            if (!IsValidClientKey(iClientKey)) return null;
            lock (m_pPoolLock)
            {
                return m_aContextPool[iClientKey];
            }
        }

        public void SetSocketContext(int iClientKey, CGmsUserContext cContext)
        {
            if (!IsValidClientKey(iClientKey) || cContext == null) return;

            lock (m_pPoolLock)
            {
                cContext.ClientKey = iClientKey;
                m_aContextPool[iClientKey] = cContext;
            }

            CServerLog.GetLogger().debug("[CBaseNetworkMgr::SetSocketContext] socket client set to: {0}", iClientKey);
        }

        public void RemoveSocketContext(int iClientKey)
        {
            if (!IsValidClientKey(iClientKey)) return;

            lock (m_pPoolLock)
            {
                m_aContextPool[iClientKey] = null;
            }
        }

        public int GetNextClientKey()
        {
            lock (m_pPoolLock)
            {
                for (var i = 0; i < m_aContextPool.Length; i++)
                {
                    if (m_aContextPool[i] == null)
                    {
                        return i;
                    }
                }
            }

            CServerLog.GetLogger().error("Socket Context OverFlow! (Max:{0})", m_aContextPool.Length);
            return -1;
        }

        public int GetLoadedContextCount()
        {
            lock (m_pPoolLock)
            {
                var count = 0;
                for (var i = 0; i < m_aContextPool.Length; i++)
                    if (m_aContextPool[i] != null) count++;
                return count;
            }
        }
    }
}
