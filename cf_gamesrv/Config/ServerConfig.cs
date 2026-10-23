using Commons;
using Network.SharedFolder;

namespace cf_gamesrv.Config
{
    internal partial class CServerConfig : CSingleton<CServerConfig>
    {
        public const bool USE_STORAGE_CONTINUE = true;
        
        public static string GetBaseLogPath() { return This.m_szBaseLogPath; }
        public static int GetLogLevel() { return This.m_nLogLevel; }
        public static int GetServerDefaultAllocSize() { return This.m_nServerDefaultAllocSize; }
        public static int GetServerRemotePort() { return This.m_nRemotePort; }
        public static string GetServerRemoteAddr() { return This.m_szRemoteAddr; }
        public static uint GetServerRemoteAddrInet() { return This.m_dwRemoteAddrInet; }
        public static int GetServerMaxUser() { return This.m_nServerMaxUser; }
        public static int GetBufferSize() { return This.m_nBufferSize; }
        public static bool GetClientValidCheck() { return This.m_bClientValidCheck; }
        public static bool GetServerValidCheck() { return This.m_bServerValidCheck; }
        public static bool GetUseLoginMgmt() { return This.m_bLoginMgmt; }
        public static bool GetReloadLoginMgmtMode() { return This.m_bReloadLoginMgmtMode; }
        public static string GetLoginMgmtIP() { return This.m_szLoginMgmtIP; }
        public static ushort GetLoginMgmtPort() { return This.m_usLoginMgmtPort; }
        
        public static string GetBuddyRelayIP() { return This.m_szBuddyRelayIP; }
        public static ushort GetBuddyRelayPort() { return This.m_usBuddyRelayPort; }
        public static string GetGlobalJoinIP() { return This.m_szGlobalJoinIP; }
        public static ushort GetGlobalJoinPort() { return This.m_usGlobalJoinPort; }
        public static string GetBillingAddr() { return This.m_szBillingAddr; }
        public static ushort GetBillingPort() { return This.m_usBillingPort; }
        public static int GetBillingTimeout() { return This.m_nBillingTimeout; }
        public static int GetTotalInvenQuery() { return This.m_nTotalInvenQuery; }
        public static SERVERHIGHPROPERTY GetServerHighProperty() { return This.m_eServerHighProperty; }
        public static SERVERLOWPROPERTY GetServerLowProperty() { return This.m_eServerLowProperty; }
        public static short GetServerLowLimit() { return (short)This.m_nServerLowLimit; }
        public static short GetServerHighLimit() { return (short)This.m_nServerHighLimit; }
        public static double GetServerLowKD() { return This.m_dServerLowLimitKillDeath; }
        public static double GetServerHighKD() { return This.m_dServerHighLimitKillDeath; }
        public static bool GetIsBotEnable() { return This.m_nBot == 1; }
        public static int GetBot() { return This.m_nBot; }
        public static int GetSSN() { return This.m_nSSN; }
        public static int GetServerAddGP() { return This.m_nServerAddGP; }
        public static int GetServerAddEP() { return This.m_nServerAddEP; }
        public static int GetHDDCheckValueGB() { return This.m_nHDDCheckValueGB; }

        public static int GetGameMgmtCount() { return This.m_nGameMgmtCount; }
        public static string[] GetGameMgmtAddressList() { return This.m_aszGameMgmtIPs; }
        public static ushort[] GetGameMgmtPortList() { return This.m_aszGameMgmtPorts; }

        public static string GetServerPassword() { return This.m_szServerPassword; }
        public static bool GetUseServerPassword() { return !string.IsNullOrEmpty(This.m_szServerPassword); }

        public static string[] GetChannelPassword() { return This.m_aszChannelPassword; }

        public static string[] GetChannelName() { return This.m_aszChannelName; }
        public static string[] GetChannelShortName() { return This.m_aszChannelShortName; }
        public static bool GetChannelRestrictOption(int nIndex) { return This.m_abChannelRestrictOption[nIndex]; }
        public static int GetChannelRestrictMinLevel(int nIndex) { return This.m_anChannelRestrictMinLevel[nIndex]; }
        public static int GetChannelRestrictMaxLevel(int nIndex) { return This.m_anChannelRestrictMaxLevel[nIndex]; }
        public static double GetChannelRestrictMinKD(int nIndex) { return This.m_adChannelRestrictMinKD[nIndex]; }
        public static double GetChannelRestrictMaxKD(int nIndex) { return This.m_adChannelRestrictMaxKD[nIndex]; }

        public static int GetClientVersion() { return This.m_nClientVersion; }

        public static byte GetMileageSeasonNum() { return This.m_byMileageSeasonNum; }

        public static int GetAIMinStartUser() { return This.m_nAIMinStartUser; }
        
        public static string GetGameDBAlias() { return This.m_szGameDBAlias; }
        public static string GetGuildDBAlias() { return This.m_szGuildDBAlias; }
        public static string GetEventDBAlias() { return This.m_szEventDBAlias; }
        public static string GetLogDBAlias() { return This.m_szLogDBAlias; }

        public static bool GetMockDatabase() { return This.m_bMockDatabase; }
        public static string GetMockDataPath() { return This.m_szMockDataPath; }
    }
}