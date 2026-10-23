using System;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using cf_gamesrv.Log;
using cf_gamesrv.Util;
using Commons.Native;
using Network.SharedFolder;

using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Config
{
    internal partial class CServerConfig
    {
        #region Consts
        
        private string m_szSrvInfoPath = AppDomain.CurrentDomain.BaseDirectory + "/ServerInfo.ini";
        private readonly string m_szBillingPath = AppDomain.CurrentDomain.BaseDirectory + "/BillingInfo.ini";

        #endregion

        #region Properties

        private string m_szBaseLogPath;
        private string m_szRemoteAddr;
        private uint m_dwRemoteAddrInet;
        private int m_nRemotePort;
        private int m_nServerMaxUser;
        private int m_nLogLevel;
        private int m_nBufferSize;
        private int m_nServerDefaultAllocSize;
        private int m_nNoResponseLimitCount;
        private bool m_bServerForceDown;
        private int m_nHDDCheckValueGB;
        private int m_nAttendanceEvent;
        private byte m_byMileageSeasonNum;
        
        private string m_szGameDBAlias;
        private string m_szGuildDBAlias;
        private string m_szEventDBAlias;
        private string m_szLogDBAlias;

        private bool m_bMockDatabase;
        private string m_szMockDataPath;

        private int m_nServerAddGP;
        private int m_nServerAddEP;
        private int m_nPCBUpEvent;
        private int m_nServerPCBAddGP;
        private int m_nServerPCBAddEP;
        private int m_nTotalInvenQuery;

        private int m_nKickTableCheckTime;
        private int m_nKickTableTopValue;

        private bool m_bClientValidCheck;
        private bool m_bServerValidCheck;
        private bool m_bReloadLoginMgmtMode;

        private int m_nClientVersion;
        private int m_nLimitTime;

        private int m_nChatCheckPeriod;
        private int m_nMaxChatCntPerPeriod;
        private int m_nChatBlockTime;

        private string m_szServerPassword;

        private int m_nServerLowLimit;
        private int m_nServerHighLimit;
        private SERVERHIGHPROPERTY m_eServerHighProperty;
        private SERVERLOWPROPERTY m_eServerLowProperty;

        private double m_dServerLowLimitKillDeath;
        private double m_dServerHighLimitKillDeath;

        private string m_szBillingAddr;
        private ushort m_usBillingPort;
        private int m_nBillingTimeout;

        private int m_nBot;
        private int m_nSSN;

        private bool m_bLoginMgmt;
        private string m_szLoginMgmtIP;
        private ushort m_usLoginMgmtPort;
        
        private string m_szBuddyRelayIP;
        private ushort m_usBuddyRelayPort;
        
        private string m_szGlobalJoinIP;
        private ushort m_usGlobalJoinPort;

        private int m_nGameMgmtCount;
        private string[] m_aszGameMgmtIPs;
        private ushort[] m_aszGameMgmtPorts;

        private string[] m_aszChannelPassword;

        private string[] m_aszChannelName;
        private string[] m_aszChannelShortName;
        private bool[] m_abChannelRestrictOption;
        private int[] m_anChannelRestrictMinLevel;
        private int[] m_anChannelRestrictMaxLevel;
        private double[] m_adChannelRestrictMinKD;
        private double[] m_adChannelRestrictMaxKD;

        private int m_nAIMinStartUser;
        
        #endregion

        #region InitConfig
        
        public bool ReloadLoginMgmtSetting()
        {
            var szLoginMgmtIP = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "LoginMgmtIP", "127.0.0.1");
            var usLoginMgmtPort = GetIniValueUShort(m_szSrvInfoPath, "ServerInfo", "LoginMgmtPort", 13007);

            if (szLoginMgmtIP != m_szLoginMgmtIP || usLoginMgmtPort != m_usLoginMgmtPort)
            {
                m_szLoginMgmtIP = szLoginMgmtIP;
                m_usLoginMgmtPort = usLoginMgmtPort;
                return true;
            }
            
            return false;
        }

        private void LoadAIModeSetting()
        {
            m_nAIMinStartUser = GetIniValueInt(m_szSrvInfoPath, "AIMODE", "AI_MIN_START_USER", 1);
            if (m_nAIMinStartUser > 4 || m_nAIMinStartUser < 1)
                m_nAIMinStartUser = 3;
        }

        public bool InitConfig(string custom = "")
        {
            try
            {
                m_szSrvInfoPath = custom == "" ? m_szSrvInfoPath : custom;

                if (!File.Exists(m_szSrvInfoPath)) return false;
                
                LoadAIModeSetting();
                
                m_nServerMaxUser = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerMaxUser", 1500);
                m_nServerDefaultAllocSize = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerDefaultAllocSize", 0, false);
                m_bServerForceDown = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "ServerForceDown", "NO").ToUpper() == "YES";
                m_nNoResponseLimitCount = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "NoResponseLimitCount", 0);

                m_nLogLevel = GetIniValueInt(m_szSrvInfoPath, "LogInfo", "ServerLogLevel", 4);
                m_szBaseLogPath = GetIniValueString(m_szSrvInfoPath, "LogInfo", "ServerLogPath", "C:\\Log");
                m_nHDDCheckValueGB = GetIniValueInt(m_szSrvInfoPath, "LogInfo", "HDDCheckValueGB", 10);
                
                m_szGameDBAlias = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "GameDB", "");
                m_szLogDBAlias = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "LogDB", "");
                m_szGuildDBAlias = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "GuildDB", "CF_GAMEDB");
                m_szEventDBAlias = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "EventDB", "CF_EVENT");

                // answers every query from CSV fixtures, no gDBGW / SQL Server needed
                m_bMockDatabase = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "MockDatabase", "NO", false)
                    .ToUpper() == "YES";
                m_szMockDataPath = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "MockDataPath", "MockData", false);
                if (!Path.IsPathRooted(m_szMockDataPath))
                    m_szMockDataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, m_szMockDataPath);
                
                m_nAttendanceEvent = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "AttendanceEvent", 1, false);
                
                // Limit
                m_eServerHighProperty = (SERVERHIGHPROPERTY) GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerHighProperty", 0);
                m_eServerLowProperty = (SERVERLOWPROPERTY) GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerLowProperty", 0);
                m_nServerHighLimit = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerHighLimit", 0);
                m_nServerLowLimit = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerLowLimit", 0);
                m_dServerLowLimitKillDeath = GetIniValueDouble(m_szSrvInfoPath, "ServerInfo", "ServerLowLimitKillDeath", 0);
                m_dServerHighLimitKillDeath = GetIniValueDouble(m_szSrvInfoPath, "ServerInfo", "ServerHighLimitKillDeath", 0);
                
                m_nServerAddGP = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerAddGP", 0);
                m_nServerAddEP = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerAddEP", 0);
                m_nPCBUpEvent = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "PCB_UP_EVENT", 0);
                m_nServerPCBAddEP = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerPCBAddEP", 0);
                m_nServerPCBAddGP = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerPCBAddGP", 0);
                m_nTotalInvenQuery = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "TotalInvenQuery", 0);
                m_nClientVersion = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ClientVersion", 1);
                
                m_szRemoteAddr = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "ServerServiceForceIP", "0.0.0.0");
                if (m_szRemoteAddr == "0.0.0.0")
                {
                    var szPrivateIPRule = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "PrivateIPRule", "");
                    if (string.IsNullOrEmpty(szPrivateIPRule))
                    {
                        CServerLog.GetLogger().PrintToConsole("Empty szPrivateRule!!!!");
                        return false;
                    }
                    
                    var NetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();

                    foreach (NetworkInterface NetworkIntf in NetworkInterfaces)
                    {
                        var IPInterfaceProperties = NetworkIntf.GetIPProperties();
                        var UnicastIPAddressInformationCollection =
                            IPInterfaceProperties.UnicastAddresses;

                        foreach (var UnicastIPAddressInformation in UnicastIPAddressInformationCollection)
                        {
                            if (UnicastIPAddressInformation.Address.AddressFamily == AddressFamily.InterNetwork)
                            {
                                if (UnicastIPAddressInformation.Address.ToString().StartsWith(szPrivateIPRule))
                                {
                                    m_szRemoteAddr = UnicastIPAddressInformation.Address.ToString();
                                    break;
                                }
                            }
                        }
                    }

                    if (string.IsNullOrEmpty(m_szRemoteAddr) || m_szRemoteAddr == "0.0.0.0") return false;
                }

                m_dwRemoteAddrInet = NativeUtil.inet_addr(m_szRemoteAddr);

                m_nBot = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "BOT", 0);
                m_nKickTableCheckTime = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "KickTableCheckTime", 30);
                m_nKickTableTopValue = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "TopValue", 100, false);
                m_byMileageSeasonNum = GetIniValueByte(m_szSrvInfoPath, "MileageSystem", "Season", 0);

                m_szServerPassword = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "ServerPassword", "", false);

                m_aszChannelPassword = new string[MM_CHANNEL_MAX_COUNT];
                m_aszChannelName = new string[MM_CHANNEL_MAX_COUNT];
                m_aszChannelShortName = new string[MM_CHANNEL_MAX_COUNT];
                m_abChannelRestrictOption = new bool[MM_CHANNEL_MAX_COUNT];
                m_anChannelRestrictMinLevel = new int[MM_CHANNEL_MAX_COUNT];
                m_anChannelRestrictMaxLevel = new int[MM_CHANNEL_MAX_COUNT];
                m_adChannelRestrictMinKD = new double[MM_CHANNEL_MAX_COUNT];
                m_adChannelRestrictMaxKD = new double[MM_CHANNEL_MAX_COUNT];
                for (var i = 0; i < MM_CHANNEL_MAX_COUNT; i++)
                {
                    // 1.0 (ServerPH) ServerInfo.ini keys: %d_ChannelPassWord / %d_ChannelName /
                    // %d_ChannelShortName / %d_ChannelRestrictOption / ...MinLevel/...MaxLevel/...MinKD/...MaxKD
                    m_aszChannelPassword[i] =
                        GetIniValueString(m_szSrvInfoPath, "ServerInfo", $"{i+1}_ChannelPassword", "", false);
                    m_aszChannelName[i] = GetIniValueString(m_szSrvInfoPath, "ServerInfo", $"{i+1}_ChannelName",
                        $"Crossfire - Channel {i+1}", false);
                    m_aszChannelShortName[i] = GetIniValueString(m_szSrvInfoPath, "ServerInfo",
                        $"{i+1}_ChannelShortName", m_aszChannelName[i], false);

                    m_abChannelRestrictOption[i] =
                        GetIniValueInt(m_szSrvInfoPath, "ServerInfo", $"{i+1}_ChannelRestrictOption", 0, false) != 0;
                    m_anChannelRestrictMinLevel[i] =
                        GetIniValueInt(m_szSrvInfoPath, "ServerInfo", $"{i+1}_ChannelRestrictMinLevel", 0, false);
                    m_anChannelRestrictMaxLevel[i] =
                        GetIniValueInt(m_szSrvInfoPath, "ServerInfo", $"{i+1}_ChannelRestrictMaxLevel", 0, false);
                    m_adChannelRestrictMinKD[i] =
                        GetIniValueDouble(m_szSrvInfoPath, "ServerInfo", $"{i+1}_ChannelRestrictMinKD", 0, false);
                    m_adChannelRestrictMaxKD[i] =
                        GetIniValueDouble(m_szSrvInfoPath, "ServerInfo", $"{i+1}_ChannelRestrictMaxKD", 0, false);
                }
                
                m_nRemotePort = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerServiceForcePort", 10009);
                
                m_szLoginMgmtIP = GetIniValueString(m_szSrvInfoPath, "ServerInfo", "LoginMgmtIP", "127.0.0.1");
                m_usLoginMgmtPort = GetIniValueUShort(m_szSrvInfoPath, "ServerInfo", "LoginMgmtPort", 13007);
                
                m_nBufferSize = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "ServerMaxBufferSize", 1024);
                
                m_szBuddyRelayIP = GetIniValueString(m_szSrvInfoPath, "NewBuddy", "RelayServerIP", "127.0.0.1");
                m_usBuddyRelayPort = GetIniValueUShort(m_szSrvInfoPath, "NewBuddy", "RelayServerPort", 6500);

                //m_sgSubServerIP[2] = GetIniValueString(sm_sSrvInfoPath, "ServerInfo", "PingMgmtIP", "127.0.0.1");
                //m_ngSubServerPort[2] = Convert.ToInt32(GetIniValueString(sm_sSrvInfoPath, "ServerInfo", "PingMgmtPort", "14001"));

                m_nGameMgmtCount = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "GameMgmtCount", 0);
                if (m_nGameMgmtCount > MAX_GMS) m_nGameMgmtCount = MAX_GMS;
                
                m_aszGameMgmtIPs = new string[MAX_GMS];
                m_aszGameMgmtPorts = new ushort[MAX_GMS];
                var nGMSCount = 0;
                for (var i = 0; i < m_nGameMgmtCount; i ++)
                {
                    m_aszGameMgmtIPs[i] = GetIniValueString(m_szSrvInfoPath, "ServerInfo", $"GameMgmtIP{i+1}", "");
                    m_aszGameMgmtPorts[i] = GetIniValueUShort(m_szSrvInfoPath, "ServerInfo", $"GameMgmtPort{i+1}", 0);
                    
                    nGMSCount++;
                }
                CGMSConnHandlerList.GetInstance().Init(nGMSCount, m_aszGameMgmtIPs, m_aszGameMgmtPorts);
                
                m_szGlobalJoinIP = GetIniValueString(m_szSrvInfoPath, "GLOBAL_ROOM_SERVER", "IP", "127.0.0.1");
                m_usGlobalJoinPort = GetIniValueUShort(m_szSrvInfoPath, "GLOBAL_ROOM_SERVER", "Port", 35800);
                
                /*m_sgSubServerIP[4] = GetIniValueString(sm_sSrvInfoPath, "ServerInfo", "ClanServerIP", "127.0.0.1");
                m_ngSubServerPort[4] =
                    Convert.ToInt32(GetIniValueString(sm_sSrvInfoPath, "ServerInfo", "ClanServerPort", "35100"));

                m_sgSubServerIP[5] = GetIniValueString(sm_sSrvInfoPath, "ServerInfo", "AutoLeagueServerIP", "127.0.0.1");
                m_ngSubServerPort[5] =
                    Convert.ToInt32(GetIniValueString(sm_sSrvInfoPath, "ServerInfo", "AutoLeagueServerPort", "35200"));

                if (GetIniValueString(sm_sSrvInfoPath, "CodeHunterSession", "CodeHunterActive", "NO").ToUpper() == "YES")
                    m_sgSubServerIP[7] = GetIniValueString(sm_sSrvInfoPath, "CodeHunterSession", "CodeHunterServerIP", "NO");
                else
                    m_sgSubServerIP[7] = "NO";
                m_ngSubServerPort[7] = Convert.ToInt32(GetIniValueString(sm_sSrvInfoPath, "CodeHunterSession",
                    "CodeHunterServerPort", "13100"));*/

                m_nSSN = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "SSN", 318, false);
                m_nChatCheckPeriod = GetIniValueInt(m_szSrvInfoPath, "CHATTING", "CHAT_CHECK_PERIOD", 5, false);
                m_nChatCheckPeriod *= 1000;
                m_nMaxChatCntPerPeriod = GetIniValueInt(m_szSrvInfoPath, "CHATTING", "MAX_CHATCNT_PER_PERIOD", 5, false);
                m_nChatBlockTime = GetIniValueInt(m_szSrvInfoPath, "CHATTING", "CHAT_BLOCK_TIME", 10, false);
                m_nChatBlockTime *= 1000;
                
                m_bReloadLoginMgmtMode = GetIniValueInt(m_szSrvInfoPath, "ServerInfo", "nReloadLoginMgmtMode", 0) != 0;

                // Billing Info
                if (File.Exists(m_szBillingPath))
                {
                    m_szBillingAddr = GetIniValueString(m_szBillingPath, "BILLING_INFO", "BillingIP", "127.0.0.1");
                    m_usBillingPort = GetIniValueUShort(m_szBillingPath, "BILLING_INFO", "BillingPort", 8800);
                    m_nBillingTimeout = GetIniValueInt(m_szBillingPath, "BILLING_INFO", "BillingTimeoutSec", -1);
                }
                else
                {
                    // 1.0 (ServerPH) keeps the billing endpoint inside ServerInfo.ini:
                    //   [ServerInfo] PHBillingIPandPORT = <ip>:<port>
                    var szBillingIPandPORT =
                        GetIniValueString(m_szSrvInfoPath, "ServerInfo", "PHBillingIPandPORT", "", false);
                    var aszBillingIPandPORT = szBillingIPandPORT.Split(':');
                    m_szBillingAddr = aszBillingIPandPORT.Length > 0 && aszBillingIPandPORT[0] != ""
                        ? aszBillingIPandPORT[0]
                        : "127.0.0.1";
                    m_usBillingPort = aszBillingIPandPORT.Length > 1 &&
                                      ushort.TryParse(aszBillingIPandPORT[1], out var usBillingPort)
                        ? usBillingPort
                        : (ushort) 40051;
                    m_nBillingTimeout = -1;
                }
                
                m_bLoginMgmt = GetIniValueString(m_szSrvInfoPath, "BridgeServerExist", "LoginMgmt", "NO").ToUpper() == "YES";
                m_bClientValidCheck = GetIniValueString(m_szSrvInfoPath, "BridgeServerExist", "ValidCheck", "NO").ToUpper() == "YES";
                m_bServerValidCheck = GetIniValueString(m_szSrvInfoPath, "BridgeServerExist", "LMSValidCheck", "NO").ToUpper() == "YES";

                return true;
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().PrintToConsole("InitConfig - ERROR: " + e.Message + "\r\n" + e.StackTrace);
            }
            
            return false;
        }
        
        #endregion
    }
}