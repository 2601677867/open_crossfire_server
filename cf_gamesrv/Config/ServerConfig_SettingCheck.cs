using System;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using cf_gamesrv.Log;

namespace cf_gamesrv.Config
{
    internal partial class CServerConfig
    {
        public void CheckSetting()
        {
            CServerLog.GetLogger().SettingCheck(
                "================================================================================================");
            CServerLog.GetLogger().SettingCheck("[Server Start]");
            CServerLog.GetLogger().SettingCheck("");
            CServerLog.GetLogger().SettingCheck("[ServerInfo.ini]");
            CServerLog.GetLogger().SettingCheck("Server Max User : {0}", GetServerMaxUser());
            CServerLog.GetLogger().SettingCheck("ServerDefaultAllocSize : {0}", GetServerDefaultAllocSize());
            CServerLog.GetLogger().SettingCheck("ServerAddGP : {0}", GetServerAddGP());
            CServerLog.GetLogger().SettingCheck("ServerAddEP : {0}", GetServerAddEP());
            CServerLog.GetLogger().SettingCheck("SSN : {0}", GetSSN());
            CServerLog.GetLogger().SettingCheck("ServerServiceForceIP : {0}", GetServerRemoteAddr());
            CServerLog.GetLogger().SettingCheck("ServerServiceForcePort : {0}", GetServerRemotePort());
            CServerLog.GetLogger().SettingCheck("LoginMgmtIP : {0}", GetLoginMgmtIP());
            CServerLog.GetLogger().SettingCheck("LoginMgmtPort : {0}", GetLoginMgmtPort());
            CServerLog.GetLogger().SettingCheck("BuddyServerClientPort : {0}", 4);
            CServerLog.GetLogger().SettingCheck("BuddyServerServerPort : {0}", 4);
            CServerLog.GetLogger().SettingCheck("GameMgmtCount : {0}", GetGameMgmtCount());
            for (var i = 0; i < GetGameMgmtCount(); i++)
            {
                CServerLog.GetLogger().SettingCheck("GameMgmtIP{0} : {1}", i, GetGameMgmtAddressList()[i]);
                CServerLog.GetLogger().SettingCheck("GameMgmtPort{0} : {1}", i, GetGameMgmtPortList()[i]);
            }
            CServerLog.GetLogger().SettingCheck("AAServerIP : {0}", 4);
            CServerLog.GetLogger().SettingCheck("AAServerPort : {0}", 4);
            CServerLog.GetLogger().SettingCheck("BOT : {0}", GetBot());
            CServerLog.GetLogger().SettingCheck("");
            CServerLog.GetLogger().SettingCheck("[MembershipInfo.ini]");
            CServerLog.GetLogger().SettingCheck("");
            CServerLog.GetLogger().SettingCheck("NumberOfBS : {0}", 0);
            CServerLog.GetLogger().SettingCheck("NumberOfCBS : {0}", 0);
            //for (var i = 0; i < 5; i++)
            //{
            //    CServerLog.GetLogger().SettingCheck("IP : {0}={1}", i, 4);
            //    CServerLog.GetLogger().SettingCheck("External IP : {0}={1}", i, 4);
            //}

#if USE_CMM_BUILD
            var szFileName = $"{AppDomain.CurrentDomain.BaseDirectory}/cf_cgamesrv.exe";
#else
            var szFileName = $"{AppDomain.CurrentDomain.BaseDirectory}/cf_gamesrv.exe";
#endif
            
            var fileInfo = new FileInfo(szFileName);
            CServerLog.GetLogger().SettingCheck("Create : [{0:0000}-{1:00}-{2:00}][{3:00}:{4:00}:{5:00}]", 
                fileInfo.CreationTime.Year, fileInfo.CreationTime.Month, fileInfo.CreationTime.Day,
                fileInfo.CreationTime.Hour, fileInfo.CreationTime.Minute, fileInfo.CreationTime.Second);
            CServerLog.GetLogger().SettingCheck("Read : [{0:0000}-{1:00}-{2:00}][{3:00}:{4:00}:{5:00}]", 
                fileInfo.LastAccessTime.Year, fileInfo.LastAccessTime.Month, fileInfo.LastAccessTime.Day,
                fileInfo.LastAccessTime.Hour, fileInfo.LastAccessTime.Minute, fileInfo.LastAccessTime.Second);
            CServerLog.GetLogger().SettingCheck("Modify : [{0:0000}-{1:00}-{2:00}][{3:00}:{4:00}:{5:00}]", 
                fileInfo.LastWriteTime.Year, fileInfo.LastWriteTime.Month, fileInfo.LastWriteTime.Day,
                fileInfo.LastWriteTime.Hour, fileInfo.LastWriteTime.Minute, fileInfo.LastWriteTime.Second);

            if (File.Exists(szFileName))
            {
                if (fileInfo.Length > 0)
                {
                    CServerLog.GetLogger().SettingCheck("File Size : {0} Byte", fileInfo.Length);
                }
                else
                {
                    CServerLog.GetLogger().SettingCheck("Get File Size is Zero");
                }
            }
            else
            {
                CServerLog.GetLogger().SettingCheck("Get File Size Error");
            }

            var bFound = false;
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
                        CServerLog.GetLogger().SettingCheck("Server IP: {0}",
                            UnicastIPAddressInformation.Address.ToString());
                        if (UnicastIPAddressInformation.Address.ToString().Equals(GetServerRemoteAddr()))
                        {
                            bFound = true;
                        }
                    }
                }
            }

            if ( !bFound )
                CServerLog.GetLogger().SettingCheck("Error, Server IP is not available!");
            
            CServerLog.GetLogger().SettingCheck(
                "================================================================================================");
            CServerLog.GetLogger().SettingCheck("\n\n\n");
        }
    }
}