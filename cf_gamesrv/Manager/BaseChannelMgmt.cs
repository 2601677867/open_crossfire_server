using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Manager
{
    public abstract class CBaseChannelMgmt
    {
        private readonly CChannel[] m_aChannels;
        protected readonly CRoomMgmt[] m_aRoomMgmts;

        protected CBaseChannelMgmt()
        {
            m_aChannels = new CChannel[MM_CHANNEL_MAX_COUNT];
            m_aRoomMgmts = new CRoomMgmt[MM_CHANNEL_MAX_COUNT];
            
            for (short i = 0; i < MM_CHANNEL_MAX_COUNT; i++)
            {
                m_aChannels[i] = new CChannel(i);
                m_aRoomMgmts[i] = new CRoomMgmt(i);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        protected CChannel GetChannel(short nChannelID, [CallerMemberName] string szCallerMemberName = "")
        {
            CChannel cChannel = null;
            if (nChannelID >= 0 && nChannelID < MM_CHANNEL_MAX_COUNT)
                cChannel = m_aChannels[nChannelID];
            if (cChannel == null)
            {
                CServerLog.PrintPrimaryError("Failed to CBaseChannelMgmt::{0} @ {1}", szCallerMemberName, nChannelID);
                return null;
            }

            return cChannel;
        }

        public void InitChannelInfo(short nChannelID, string szChannelName, string szChannelShortName,
            bool bRestrictOption, int nRestrictMinLevel, int nRestrictMaxLevel,
            double dRestrictMinKD, double dRestrictMaxKD)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;

            cChannel.m_sChannelName = szChannelName;
            cChannel.m_sChannelShortName = szChannelShortName;
            cChannel.m_bRestrictOption = bRestrictOption;
            cChannel.m_nRestrictMinLevel = nRestrictMinLevel;
            cChannel.m_nRestrictMaxLevel = nRestrictMaxLevel;
            cChannel.m_dRestrictMinKD = dRestrictMinKD;
            cChannel.m_dRestrictMaxKD = dRestrictMaxKD;
        }

        public string GetChannelName(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_sChannelName ?? "";
        }

        public string GetChannelShortName(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_sChannelShortName ?? "";
        }

        public bool GetChannelRestrictOption(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_bRestrictOption ?? false;
        }

        public int GetChannelRestrictMinLevel(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_nRestrictMinLevel ?? 0;
        }

        public int GetChannelRestrictMaxLevel(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_nRestrictMaxLevel ?? 0;
        }

        public double GetChannelRestrictMinKD(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_dRestrictMinKD ?? 0.0;
        }

        public double GetChannelRestrictMaxKD(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_dRestrictMaxKD ?? 0.0;
        }
    }
}