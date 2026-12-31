using Commons;

namespace cf_gms.Config
{
    internal partial class CServerConfig : CSingleton<CServerConfig>
    {
        public static string GetBaseLogPath() { return This.m_szBaseLogPath; }
        public static int GetLogLevel() { return This.m_nLogLevel; }
        public static string GetServerRemoteAddr() { return This.m_szRemoteAddr; }
        public static int GetServerRemotePort() { return This.m_nRemotePort; }
        public static int GetServerMaxUser() { return This.m_nServerMaxUser; }
        public static int GetServerDefaultAllocSize() { return This.m_nServerDefaultAllocSize; }
        public static int GetServerAddAllocSize() { return This.m_nServerAddAllocSize; }
        public static int GetBufferSize() { return This.m_nBufferSize; }
        public static int GetServerNumber() { return This.m_nServerNumber; }
        public static int GetHDDCheckValueGB() { return This.m_nHDDCheckValueGB; }
        public static bool GetPMSConn() { return This.m_bPmsConn; }
        public static bool GetAIHostSeparateFlag() { return This.m_bAIHostSeparateFlag; }
        public static int GetAIRatio() { return This.m_nAIRatio; }
        public static int GetWaveRatio() { return This.m_nWaveRatio; }
        public static int GetNormalRatio() { return This.m_nNormalRatio; }
        public static bool GetAIDebugLogFlag() { return This.m_bAIDebugLogFlag; }
        public static string GetAIModeAllowedIP() { return This.m_szAIModeAllowedIP; }
        public static bool GetPacketProfileFlag() { return This.m_bPacketProfileFlag; }
        public static bool IsAIModeAllowedIp(string szIp) { return This.IsAllowedAiModeIp(szIp); }
    }
}
