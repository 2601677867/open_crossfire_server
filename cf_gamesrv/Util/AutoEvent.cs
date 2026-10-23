using cf_gamesrv.Socket;
using Commons;
using Network.Packet;
using Network.Server;

using static Network.Protocol.P_SZ;
using static Network.Protocol.SP_PK;

namespace cf_gamesrv.Util
{
    public class CAutoEvent : CSingleton<CAutoEvent>
    {
        private short m_sEventMemoLength;
        private byte[] m_aszEventMemo;
        private short m_nRollCount;
        
        public int m_iGPPercentage;
        public int m_iExpPercentage;
        public bool m_bDeathReset;
        public int m_iMapID;
        public int m_iSubMapID;

        public bool m_bAutoEventStarted;
        public bool m_bAutoEventContinue;

        public CAutoEvent()
        {
            m_sEventMemoLength = 0;
            m_bAutoEventStarted = false;
            m_iGPPercentage = 100;
            m_iExpPercentage = 100;
        }

        public void SetAutoEvent(short nCount, short sEventMemoLength, byte[] aszEventMemo)
        {
            m_nRollCount = nCount;
            m_sEventMemoLength = sEventMemoLength;
            m_aszEventMemo = aszEventMemo;
        }
        
        public void EndAutoEvent()
        {
            m_nRollCount = 0;
            m_sEventMemoLength = 0;
            m_aszEventMemo = null;
        }

        public void SendEventInfo(CMMUserContext cContext)
        {
            var tProtoRolling = new PROTO_ROLLING
            {
                nServerNo = -1,
                nChannelNo = -1,
                nRollCount = m_nRollCount,
                nRollLength = m_sEventMemoLength,
                aszContent = m_aszEventMemo
            };

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_ROLLING);
            cPacket.CopyToUserDataArea(tProtoRolling, SIZEOF_ROLLING(ref tProtoRolling));
            CServer.SendMessage(cContext, cPacket);
        }
        
        public void SendChannelRolling(CMMUserContext cContext)
        {
            if (m_nRollCount <= 0) return;
            
            var tProtoRolling = new PROTO_ROLLING
            {
                nServerNo = -1,
                nChannelNo = cContext.tStatInfo.nChannelID,
                nRollCount = m_nRollCount,
                nRollLength = m_sEventMemoLength,
                aszContent = m_aszEventMemo
            };

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_ROLLING);
            cPacket.CopyToUserDataArea(tProtoRolling, SIZEOF_ROLLING(ref tProtoRolling));
            CServer.SendMessage(cContext, cPacket);
        }
    }
}