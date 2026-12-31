using System;
using System.IO;
using cf_hostsrv.Log;

namespace cf_hostsrv.Config
{
    internal partial class CServerConfig
    {
        // Configuration is read from the executable's output directory, never from C:\.
        private readonly string m_szSrvInfoPath = AppDomain.CurrentDomain.BaseDirectory + "/ServerInfo.ini";

        private string m_szBaseLogPath;          // parsed for compatibility; console-only logger ignores it
        private int m_nLogLevel;
        private string m_szBindIP;
        private int m_nGameServerPortBase;
        private int m_nGameServerNum;
        private string m_szGameServerAddr;
        private int m_nSettingRoomCount;
        private string m_szMatchMakingServerAddr;
        private int m_nMatchMakingServerPort;
        private int m_nGsmServerNumber;
        private int m_nHeartbeatIntervalMs;
        private int m_nReconnectIntervalMs;
        private byte[] m_pUdpSessionKey;          // 16-byte CUDPDriver session key (+0x158); null = accept any key
        private string m_szUdpQuery = "";         // CUDPDriver query string (+0x1d0)
        private bool m_bUseNativeServerAppHost;   // 1 = launch ServerAppHost.exe and forward WM_COPYDATA (plan A)
        private string m_szServerAppHostExe;      // native host executable path (relative to work dir)

        public bool InitConfig(string szArg = "")
        {
            try
            {
                if (!File.Exists(m_szSrvInfoPath))
                {
                    // Console only: CServerLog is not initialized until InitConfig() succeeds.
                    Console.WriteLine($"[CONFIG] NOT FOUND {m_szSrvInfoPath}");
                    return false;
                }

                m_nLogLevel = GetIniValueInt(m_szSrvInfoPath, "LogInfo", "ServerLogLevel", 3);
                m_szBaseLogPath = GetIniValueString(m_szSrvInfoPath, "LogInfo", "ServerLogPath", "C:\\Log");

                // 1.0 Setting.ini [GameMgmt] keys keep their original names.
                m_nGameServerPortBase = GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "GameServerPortBase", 12000);
                m_nGameServerNum = GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "GameServerNum", 5);
                m_szMatchMakingServerAddr =
                    GetIniValueString(m_szSrvInfoPath, "GameMgmt", "MatchMakingServerAddr", "127.0.0.1", false);
                m_nMatchMakingServerPort =
                    GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "MatchMakingServerPort", 14001);

                // Rewrite-only keys.
                m_szBindIP = GetIniValueString(m_szSrvInfoPath, "GameMgmt", "BindIP", "0.0.0.0", false);
                m_szGameServerAddr = GetIniValueString(m_szSrvInfoPath, "GameMgmt", "GameServerAddr", "127.0.0.1");
                m_nGsmServerNumber = GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "GsmServerNumber", 1);
                m_nSettingRoomCount = GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "SettingRoomCount", 200);
                m_nHeartbeatIntervalMs = GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "HeartbeatIntervalMs", 5000);
                m_nReconnectIntervalMs = GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "ReconnectIntervalMs", 3000);

                // CUDPDriver UDP session key (server.dll 0x10049cfc SetSessionKey, driver +0x158) and
                // the query string echoed by handshake type 1 (+0x1d0, server.dll 0x100352d2 WriteString).
                // An empty / invalid key leaves the key unpinned and the driver accepts any presented key
                // (the presented key is logged verbatim so it can be pinned later).
                var szKeyHex = GetIniValueString(m_szSrvInfoPath, "GameMgmt", "UdpSessionKeyHex", "");
                m_pUdpSessionKey = ParseKey16(szKeyHex);
                m_szUdpQuery = GetIniValueString(m_szSrvInfoPath, "GameMgmt", "UdpQuery", "");

                // Plan A: native ServerAppHost (original server.dll/Object.dll) instead of the
                // pure-C# CUDPDriver clone. Game UDP ports are owned by ServerAppHost in this mode.
                m_bUseNativeServerAppHost = GetIniValueInt(m_szSrvInfoPath, "GameMgmt", "UseNativeServerAppHost", 1) != 0;
                m_szServerAppHostExe = GetIniValueString(m_szSrvInfoPath, "GameMgmt", "ServerAppHostExe",
                    "ServerAppHost.exe", false);

                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine("InitConfig - ERROR: " + e.Message + "\r\n" + e.StackTrace);
            }

            return false;
        }

        /// <summary>Basic sanity checks; values are clamped instead of refusing to start.</summary>
        public void CheckSetting()
        {
            if (m_nGameServerNum < 1) m_nGameServerNum = 1;
            if (m_nGameServerNum > 64) m_nGameServerNum = 64;
            if (m_nGameServerPortBase < 1 || m_nGameServerPortBase + m_nGameServerNum > 65535)
                m_nGameServerPortBase = 12000;
            if (m_nSettingRoomCount < 1) m_nSettingRoomCount = 1;
            if (m_nHeartbeatIntervalMs < 500) m_nHeartbeatIntervalMs = 500;
            if (m_nHeartbeatIntervalMs > 30000) m_nHeartbeatIntervalMs = 30000;
            if (m_nReconnectIntervalMs < 500) m_nReconnectIntervalMs = 500;
            if (m_nGsmServerNumber < 0 || m_nGsmServerNumber > 32767) m_nGsmServerNumber = 1;

            // The 1.0 GameMgmtServer (cf_gms) only selects a GSM when HasRoomCapacity holds:
            // playCount(mode) < round(setting * ratio / 100) and setting - ai - wave - normal > 0.
            // A setting room count below 2 makes the default 50/50 AI:normal split unusable.
            if (m_nSettingRoomCount < 2)
            {
                CServerLog.GetLogger().warn(
                    "SettingRoomCount {0} is too small for the GMS room-ratio check (needs >= 2); using 2",
                    m_nSettingRoomCount);
                m_nSettingRoomCount = 2;
            }
        }

        private static byte[] ParseKey16(string szHex)
        {
            if (string.IsNullOrEmpty(szHex)) return null;
            var sb = new System.Text.StringBuilder(32);
            foreach (var ch in szHex)
            {
                if (Uri.IsHexDigit(ch)) sb.Append(ch);
            }
            if (sb.Length < 32) return null;
            var pKey = new byte[16];
            for (var i = 0; i < 16; i++)
                pKey[i] = Convert.ToByte(sb.ToString(i * 2, 2), 16);
            return pKey;
        }

        public string GetServerInfoPath()
        {
            return m_szSrvInfoPath;
        }
    }
}
