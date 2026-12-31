using System;
using System.Collections.Generic;
using System.IO;
using cf_gms.Log;
using Commons.Native;

namespace cf_gms.Config
{
    internal partial class CServerConfig
    {
        // Configuration is read from the executable's output directory, never from C:\.
        private readonly string m_szSrvInfoPath = AppDomain.CurrentDomain.BaseDirectory + "/ServerInfo.ini";

        private string m_szBaseLogPath; // parsed for compatibility; console-only logger ignores it
        private string m_szRemoteAddr;
        private int m_nRemotePort;
        private int m_nServerMaxUser;
        private int m_nServerDefaultAllocSize;
        private int m_nServerAddAllocSize;
        private int m_nBufferSize;
        private int m_nServerNumber;
        private int m_nLogLevel;
        private int m_nHDDCheckValueGB;
        private bool m_bPmsConn;

        private bool m_bAIHostSeparateFlag;
        private int m_nAIRatio;
        private int m_nWaveRatio;
        private int m_nNormalRatio;
        private bool m_bAIDebugLogFlag;
        private string m_szAIModeAllowedIP;
        private readonly List<uint> m_lstAIModeAllowedIP = new List<uint>();
        private bool m_bPacketProfileFlag;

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
                m_nHDDCheckValueGB = GetIniValueInt(m_szSrvInfoPath, "LogInfo", "HDDCheckValueGB", 10);

                // ServerServiceForceIP is a rewrite-only convenience key: the original binds the
                // service port without reading an IP from ServerInfo.ini (all interfaces).
                m_szRemoteAddr = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "ServerServiceForceIP", "0.0.0.0",
                    false);
                m_nRemotePort = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerServiceForcePort", 14001);
                m_nServerMaxUser = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerMaxUser", 3000);
                m_nServerDefaultAllocSize = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerDefaultAllocSize", 12000);
                m_nServerAddAllocSize = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerAddAllocSize", 1500);
                m_nBufferSize = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerMaxBufferSize", 1024, false);
                m_nServerNumber = GetIniValueUShort(m_szSrvInfoPath, "ServerInfo", "ServerNumber", 0, false);

                m_bPmsConn = GetIniValueString(m_szSrvInfoPath, "BridgeServerExist", "PMSConn", "NO") == "YES";

                m_bAIHostSeparateFlag = GetIniValueString(m_szSrvInfoPath, "AIInfo", "AIHostSeparateFlag", "NO") == "YES";
                m_szAIModeAllowedIP = GetIniValueString(m_szSrvInfoPath, "AIInfo", "AIModeAllowedIP", "", false);
                ParseAllowedIps(m_szAIModeAllowedIP);

                m_nAIRatio = GetIniValueInt(m_szSrvInfoPath, "AIInfo", "AIRatio", 25);
                m_nWaveRatio = GetIniValueInt(m_szSrvInfoPath, "AIInfo", "WaveRatio", -1);
                m_nNormalRatio = GetIniValueInt(m_szSrvInfoPath, "AIInfo", "NormalRatio", -1);
                m_bAIDebugLogFlag = GetIniValueString(m_szSrvInfoPath, "AIInfo", "AIDebugLogFlag", "YES") == "YES";
                NormalizeAiRatios();

                m_bPacketProfileFlag = GetIniValueString(m_szSrvInfoPath, "Profile", "PacketProfileFlag", "YES") == "YES";

                return true;
            }
            catch (Exception e)
            {
                Console.WriteLine("InitConfig - ERROR: " + e.Message + "\r\n" + e.StackTrace);
            }

            return false;
        }

        /// <summary>
        ///     0x41A450 (timer id=3, every 60 s): re-read the four mutable [AIInfo] keys.
        ///     AIModeAllowedIP / AIHostSeparateFlag are loaded once at startup in the original.
        /// </summary>
        public void ReloadAIInfo()
        {
            try
            {
                if (!File.Exists(m_szSrvInfoPath)) return;

                var nAIRatio = GetIniValueInt(m_szSrvInfoPath, "AIInfo", "AIRatio", 25, false);
                var nWaveRatio = GetIniValueInt(m_szSrvInfoPath, "AIInfo", "WaveRatio", -1, false);
                var nNormalRatio = GetIniValueInt(m_szSrvInfoPath, "AIInfo", "NormalRatio", -1, false);
                var bAIDebug = GetIniValueString(m_szSrvInfoPath, "AIInfo", "AIDebugLogFlag", "YES", false) == "YES";

                m_nAIRatio = nAIRatio;
                m_nWaveRatio = nWaveRatio;
                m_nNormalRatio = nNormalRatio;
                NormalizeAiRatios();
                m_bAIDebugLogFlag = bAIDebug;
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error("ReloadAIInfo - ERROR: {0}", e.Message);
            }
        }

        /// <summary>
        ///     0x41A53E..0x41A5C4 normalisation:
        ///     Wave == -1 &amp;&amp; Normal == -1  -> Normal = 100 - AI
        ///     Wave != -1 &amp;&amp; Normal == -1  -> Normal = (0 &lt;= AI+Wave &lt;= 100) ? 100-(AI+Wave) : 0
        /// </summary>
        private void NormalizeAiRatios()
        {
            if (m_nWaveRatio == -1 && m_nNormalRatio == -1)
            {
                m_nNormalRatio = 100 - m_nAIRatio;
            }
            else if (m_nWaveRatio != -1 && m_nNormalRatio == -1)
            {
                var nSum = m_nAIRatio + m_nWaveRatio;
                m_nNormalRatio = nSum >= 0 && nSum <= 100 ? 100 - nSum : 0;
            }
        }

        private void ParseAllowedIps(string szList)
        {
            m_lstAIModeAllowedIP.Clear();
            if (string.IsNullOrEmpty(szList)) return;

            var aTokens = szList.Split(new[] {',', ';', ' ', '\t', '\r', '\n'},
                StringSplitOptions.RemoveEmptyEntries);
            foreach (var szToken in aTokens)
            {
                var szIp = szToken.Trim();
                if (szIp.Length == 0) continue;
                // 0x41A3F0 compares inet_addr() values; store the same network-order dword.
                var nAddr = NativeUtil.inet_addr(szIp);
                if (nAddr == -1) continue;
                var uAddr = unchecked((uint) nAddr);
                if (!m_lstAIModeAllowedIP.Contains(uAddr)) m_lstAIModeAllowedIP.Add(uAddr);
            }
        }

        /// <summary>0x41A3F0: membership test of the AI mode IP whitelist.</summary>
        public bool IsAllowedAiModeIp(string szIp)
        {
            var nAddr = NativeUtil.inet_addr(szIp);
            if (nAddr == -1) return false;
            return m_lstAIModeAllowedIP.Contains(unchecked((uint) nAddr));
        }

        public string GetServerInfoPath()
        {
            return m_szSrvInfoPath;
        }
    }
}
