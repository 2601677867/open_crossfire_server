using System;
using cf_gamesrv.Log;
using Network.Server;

namespace cf_gamesrv.Util
{
    public class cProfile : IDisposable
    {
        private readonly IUserTokenBase m_cContext;
        private readonly int m_nStartTick;
        private readonly string m_szProfileName;
        
        public cProfile(string szProfileName)
        {
            m_nStartTick = Environment.TickCount;
            m_szProfileName = szProfileName;
        }
        
        public cProfile(IUserTokenBase cContext, string szProfileName) : this(szProfileName)
        {
            m_cContext = cContext;
        }

        public void Dispose()
        {
            if (m_cContext != null)
            {
                CServerLog.GetLogger().packet_info(m_szProfileName, m_cContext.IPAddress.ToString(), 
                    m_cContext.RemotePort, (int) m_cContext.Socket.Handle, 0, Environment.TickCount - m_nStartTick, 
                    0, 0);
            }
            else
            {
                CServerLog.GetLogger().packet_info(m_szProfileName, "", 0, 0, 0, Environment.TickCount - m_nStartTick, 
                    0, 0);
            }
        }
    }
}