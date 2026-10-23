using cf_gamesrv.Socket;
using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Manager
{
    public class CChannel
    {
        public short m_nChannelID;
        public CMMUserContext[] m_aUsers;
        public int m_nUserCount;
        public int m_nLobbyUserCount;
        private CRoomMgmt m_cRoomMgmt;

        public string m_sChannelName;
        public string m_sChannelShortName;
        public bool m_bRestrictOption;
        public int m_nRestrictMinLevel;
        public int m_nRestrictMaxLevel;
        public double m_dRestrictMinKD;
        public double m_dRestrictMaxKD;

        public CChannel(short nChannelID)
        {
            m_nChannelID = nChannelID;
            m_aUsers = new CMMUserContext[MM_CHANNEL_MAX_USER];

            m_sChannelName = "";
            m_sChannelShortName = "";
            m_bRestrictOption = false;
            m_nRestrictMinLevel = 0;
            m_nRestrictMaxLevel = 0;
            m_dRestrictMinKD = 0.0;
            m_dRestrictMaxKD = 0.0;
        }

        public void SetRoomMgmt(CRoomMgmt cRoomMgmt)
        {
            m_cRoomMgmt = cRoomMgmt;
        }
        
        public CRoomMgmt GetRoomMgmt()
        {
            return m_cRoomMgmt;
        }
    }
}