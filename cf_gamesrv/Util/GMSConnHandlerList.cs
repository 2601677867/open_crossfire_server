using cf_gamesrv.Log;
using Commons;
using Commons.Native;
using Network.Packet;
using Network.Protocol;

namespace cf_gamesrv.Util
{
    public class CGMSConnHandlerList : CSingleton<CGMSConnHandlerList>
    {
        private CGMSConnHandler[] m_aConnections;

        public CGMSConnHandlerList()
        {
            
        }

        public bool IsConnected(int nIndex)
        {
            if (m_aConnections == null || m_aConnections.Length == 0) return false;
            if (nIndex == -1)
            {
                for (var i = 0; i < m_aConnections.Length; i++)
                {
                    if (IsConnected(i))
                        return true;
                }
                return false;
            }

            if (nIndex >= 0 && nIndex < m_aConnections.Length)
            {
                return m_aConnections[nIndex].IsConnected();
            }
            
            return false;
        }

        public bool SendPacket(int nIndex, CPacket cPacket)
        {
            if (m_aConnections == null || m_aConnections.Length == 0) return false;
            
            if (nIndex >= 0 && nIndex < m_aConnections.Length)
            {
                return m_aConnections[nIndex].Send(cPacket);
            }

            return false;
        }
        
        public bool Send(CSirPacket cPacket)
        {
            return Send(cPacket, out _);
        }

        public bool Send(CSirPacket cPacket, out int iSentIndex)
        {
            iSentIndex = -1;
            if (cPacket.GetFirstClass() == 255)
            {
                CServerLog.LogTemp1(
                    "error 255, {0},{1},{2}",
                    cPacket.GetFirstClass(),
                    cPacket.GetSecondClass(),
                    cPacket.GetThirdClass());
            }
            
            if (m_aConnections == null || m_aConnections.Length == 0) return false;
            
            for (var i = 0; i < m_aConnections.Length; i ++)
            {
                if (IsConnected(i))
                {
                    if (SendPacket(i, cPacket))
                    {
                        iSentIndex = i;
                        return true;
                    }
                }
                else
                {
                    CServerLog.LogTemp2("!IsConnected");
                }
            }
            
            CServerLog.GetLogger().error(
                "CGMSConnHandlerList::Send( CPacket cPacket ) failed -> packet : {0}, {1}, {2}",
                cPacket.GetFirstClass(),
                cPacket.GetSecondClass(),
                cPacket.GetThirdClass());
            return false;
        }

        public void Init(int nCount, string[] aszAddresses, ushort[] aPorts)
        {
            m_aConnections = new CGMSConnHandler[nCount];
            for (var i = 0; i < nCount; i++)
            {
                m_aConnections[i] = new CGMSConnHandler((byte)i, aszAddresses[i], aPorts[i]);
            }
        }

        public void UpdateConnection()
        {
            if (m_aConnections == null) return;

            var nCurrTicks = NativeUtil.GetTickCount();

            var cPacket = new CPacket();
            cPacket.SetFirstClass(GMS_PK.PROTOCOL_MM);
            cPacket.SetSecondClass(GMS_PK.PROTOCOL_GMGMT_HEARTBEAT);
            cPacket.CopyToUserDataArea(null);
            for (var i = 0; i < m_aConnections.Length; i++)
            {
                if (IsConnected(i))
                {
                    if (m_aConnections[i].m_iHeartbeatCount < 180)
                    {
                        if (m_aConnections[i].Send(cPacket))
                            m_aConnections[i].m_iHeartbeatCount++;
                    }
                    else
                    {
                        CServerLog.GetLogger().warn(" GMS Disconnected HeartbeatCount > 180 ");
                        m_aConnections[i].CloseSocket();
                    }
                }
                else if (nCurrTicks - m_aConnections[i].m_iLastTicks > 30000)
                {
                    if (m_aConnections[i].Connect())
                        m_aConnections[i].m_iLastTicks = 0;
                    else
                    {
                        m_aConnections[i].m_iLastTicks = nCurrTicks;
                        CServerLog.GetLogger().info(
                            "UpdateConnection() - Connection to GMS failed -> IP: {0}, Port: {1}",
                            m_aConnections[i].GetAddress(),
                            m_aConnections[i].GetPort());
                    }
                }
            }
        }

        public CGMSConnHandler GetConnection(int iIndex)
        {
            return m_aConnections.Length < iIndex ? null : m_aConnections[iIndex];
        }
    }
}