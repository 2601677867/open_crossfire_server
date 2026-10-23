using cf_gamesrv.Config;
using cf_gamesrv.Log;

namespace cf_gamesrv.Socket
{
    public class CBaseNetworkMgr
    {
        protected CMMUserContext[] m_aContextPool;
        
        public CBaseNetworkMgr(int connections)
        {
            m_aContextPool = new CMMUserContext[connections];
        }

        private bool IsValidClientKey(int iClientKey)
        {
            return iClientKey >= 0 && iClientKey < CServerConfig.GetServerMaxUser();
        }
        
        protected CMMUserContext GetSocketContext(int iClientKey)
        {
            return IsValidClientKey(iClientKey) ? m_aContextPool[iClientKey] : null;
        }
        
        public void SetSocketContext(int iClientKey, CMMUserContext cContext)
        {
            if (!IsValidClientKey(iClientKey)) return;

            cContext.nClientKey = iClientKey;
            m_aContextPool[iClientKey] = cContext;
            CServerLog.GetLogger().info("[CBaseNetworkMgr::SetSocketContext] socket client set to: {0}", iClientKey);
        }
        
        public void RemoveSocketContext(int iClientKey)
        {
            if (!IsValidClientKey(iClientKey)) return;
            
            m_aContextPool[iClientKey] = null;
            //m_aContextPool[iClientKey].nClientKey = -1;
            //m_aContextPool[iClientKey].tStatInfo.nUserID = -1;
            //m_aContextPool[iClientKey].tStatInfo.szCallName = null;
        }

        public int GetNextClientKey()
        {
            for (var i = 0; i < CServerConfig.GetServerMaxUser(); i++)
            {
                if (m_aContextPool[i] == null)
                {
                    return i;
                }
            }

            CServerLog.GetLogger().info("Socket Context OverFlow!");
            return -1;
        }
    }
}