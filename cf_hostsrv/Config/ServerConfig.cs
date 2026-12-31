using Commons;

namespace cf_hostsrv.Config
{
    internal partial class CServerConfig : CSingleton<CServerConfig>
    {
        public static string GetBaseLogPath() { return This.m_szBaseLogPath; }
        public static int GetLogLevel() { return This.m_nLogLevel; }
        public static string GetBindIP() { return This.m_szBindIP; }
        public static int GetGameServerPortBase() { return This.m_nGameServerPortBase; }
        public static int GetGameServerNum() { return This.m_nGameServerNum; }
        public static string GetGameServerAddr() { return This.m_szGameServerAddr; }
        public static int GetSettingRoomCount() { return This.m_nSettingRoomCount; }
        public static string GetMatchMakingServerAddr() { return This.m_szMatchMakingServerAddr; }
        public static int GetMatchMakingServerPort() { return This.m_nMatchMakingServerPort; }
        public static int GetGsmServerNumber() { return This.m_nGsmServerNumber; }
        public static int GetHeartbeatIntervalMs() { return This.m_nHeartbeatIntervalMs; }
        public static int GetReconnectIntervalMs() { return This.m_nReconnectIntervalMs; }
        public static byte[] GetUdpSessionKey() { return This.m_pUdpSessionKey; }
        public static string GetUdpQuery() { return This.m_szUdpQuery ?? ""; }
        public static bool GetUseNativeServerAppHost() { return This.m_bUseNativeServerAppHost; }
        public static string GetServerAppHostExe() { return This.m_szServerAppHostExe; }
    }
}
