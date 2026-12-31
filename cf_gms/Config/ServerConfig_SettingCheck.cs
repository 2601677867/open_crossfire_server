using System;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using cf_gms.Log;

namespace cf_gms.Config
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
            CServerLog.GetLogger().SettingCheck("ServerAddAllocSize : {0}", GetServerAddAllocSize());
            CServerLog.GetLogger().SettingCheck("ServerServiceForcePort : {0}", GetServerRemotePort());
            CServerLog.GetLogger().SettingCheck("ServerNumber : {0}", GetServerNumber());
            CServerLog.GetLogger().SettingCheck("ServerLogLevel : {0} (0=OFF 1=FATAL 2=ERROR 3=WARN 4=INFO 5=DEBUG 6=TRACE 7=ALL)",
                CServerLog.GetLogger().GetLogLevel());
            CServerLog.GetLogger().SettingCheck("HDDCheckValueGB : {0}", GetHDDCheckValueGB());
            CServerLog.GetLogger().SettingCheck("PMSConn : {0}", GetPMSConn() ? "YES (not used by this rewrite)" : "NO");
            CServerLog.GetLogger().SettingCheck("[AIInfo]");
            CServerLog.GetLogger().SettingCheck("AIHostSeparateFlag : {0}", GetAIHostSeparateFlag() ? "YES" : "NO");
            CServerLog.GetLogger().SettingCheck("AIRatio : {0}", GetAIRatio());
            CServerLog.GetLogger().SettingCheck("WaveRatio : {0}", GetWaveRatio());
            CServerLog.GetLogger().SettingCheck("NormalRatio : {0}", GetNormalRatio());
            CServerLog.GetLogger().SettingCheck("AIDebugLogFlag : {0}", GetAIDebugLogFlag() ? "YES" : "NO");
            CServerLog.GetLogger().SettingCheck("AIModeAllowedIP : {0}",
                string.IsNullOrEmpty(GetAIModeAllowedIP()) ? "(empty)" : GetAIModeAllowedIP());
            CServerLog.GetLogger().SettingCheck("PacketProfileFlag : {0}", GetPacketProfileFlag() ? "YES" : "NO");

            var szFileName = $"{AppDomain.CurrentDomain.BaseDirectory}/cf_gms.exe";
            var fileInfo = new FileInfo(szFileName);
            if (fileInfo.Exists)
            {
                CServerLog.GetLogger().SettingCheck("Create : [{0:0000}-{1:00}-{2:00}][{3:00}:{4:00}:{5:00}]",
                    fileInfo.CreationTime.Year, fileInfo.CreationTime.Month, fileInfo.CreationTime.Day,
                    fileInfo.CreationTime.Hour, fileInfo.CreationTime.Minute, fileInfo.CreationTime.Second);
                CServerLog.GetLogger().SettingCheck("Modify : [{0:0000}-{1:00}-{2:00}][{3:00}:{4:00}:{5:00}]",
                    fileInfo.LastWriteTime.Year, fileInfo.LastWriteTime.Month, fileInfo.LastWriteTime.Day,
                    fileInfo.LastWriteTime.Hour, fileInfo.LastWriteTime.Minute, fileInfo.LastWriteTime.Second);
                CServerLog.GetLogger().SettingCheck("File Size : {0} Byte", fileInfo.Length);
            }
            else
            {
                CServerLog.GetLogger().SettingCheck("Get File Size Error");
            }

            var bFound = false;
            var szBindAddr = GetServerRemoteAddr();
            var NetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();

            foreach (NetworkInterface NetworkIntf in NetworkInterfaces)
            {
                var IPInterfaceProperties = NetworkIntf.GetIPProperties();
                var UnicastIPAddressInformationCollection = IPInterfaceProperties.UnicastAddresses;

                foreach (var UnicastIPAddressInformation in UnicastIPAddressInformationCollection)
                {
                    if (UnicastIPAddressInformation.Address.AddressFamily == AddressFamily.InterNetwork)
                    {
                        CServerLog.GetLogger().SettingCheck("Server IP: {0}",
                            UnicastIPAddressInformation.Address.ToString());
                        if (UnicastIPAddressInformation.Address.ToString().Equals(szBindAddr) ||
                            szBindAddr == "0.0.0.0")
                        {
                            bFound = true;
                        }
                    }
                }
            }

            if (!bFound)
                CServerLog.GetLogger().SettingCheck("Error, Server IP is not available!");

            CServerLog.GetLogger().SettingCheck(
                "================================================================================================");
            CServerLog.GetLogger().SettingCheck("\n\n\n");
        }
    }
}
