using System;
using System.Diagnostics;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Log;
using Network.Assert;
using Network.Packet;
using Network.Protocol;
using Network.Server;

using static cf_gamesrv.Util.GlobalVariable;

using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Packet
{
    internal static class CProcessClientData
    {
        public static void OnReceiveData(IUserTokenBase tokenBase, byte[] buff, double recv_time)
        {
            var cContext = (CMMUserContext) tokenBase;

            // CPacket copies the frame into a fixed LENGTH_SOCKET_BUFFER block before any
            // handler runs, and a wild wSize from a desynced stream overruns it. An
            // AccessViolation there is not catchable, so the process dies without writing
            // a single log line. Drop what cannot fit instead.
            if (buff.Length > LENGTH_SOCKET_BUFFER)
            {
                CServerLog.GetLogger().error(
                    "[CProcessClientData::OnReceiveData] oversized frame dropped, length = {0}",
                    buff.Length);
                return;
            }

#if DEBUG
            // Straight to the console, bypassing both the async queue and ServerLogLevel:
            // when the process dies inside a handler, the last line here names the packet
            // that killed it. Nothing else in the log path survives that.
            if (buff.Length >= 6)
            {
                Console.Out.WriteLine(string.Format("[TRACE] recv {0}B cls={1:X2}/{2:X2}/{3:X2}",
                    buff.Length, buff[3], buff[4], buff[5]));
                Console.Out.Flush();
            }
#endif

            var cPacket = new CPacket(buff);
            if (cContext == null) // server push message
            {
                try
                {
                    g_pNetworkHandler.OnNetworkMsg(null, cPacket);
                }
                catch (ProtocolSizeException pse)
                {
                    CServerLog.GetLogger().error(pse.Message);
                    return;
                }
                catch (Exception e)
                {
                    CServerLog.GetLogger().error($"CProcessClientData::OnReceiveData Process Error - {e.Message}\r\n{e.StackTrace}");
                    return;
                }

                return;
            }
            
            if (cContext.tStatInfo.nUserID == -1 &&
                cPacket.GetFirstClass() != MM_PK.PROTOCOL_MATCHMAKING &&
                cPacket.GetSecondClass() != MM_PK.PROTOCOL_MMCONNECT)
            {
                return;
            }

            // Get headers
            var byFirst = buff[3];
            var bySecond = buff[4];
            var byThird = buff[5];
            
            // Create our debug info
            if (buff.Length > PROTOCOL_NON_USER_AREA_SIZE)
            {
                if (CServerLog.GetLogger().GetLogLevel() == LOGLEVEL.LEVEL_ALL)
                    CServerLog.GetLogger().packet(CServer.ByteArr2Hex(buff));
            }
            CServerLog.GetLogger().packet($"[ RECV ][ PACKET First 0x{byFirst:X2} Second 0x{bySecond:X2} Third 0x{byThird:X2} ]");

            try
            {
                var swProcessTime = new Stopwatch();
                swProcessTime.Stop();
                swProcessTime.Start();
                var szProtoName = g_pNetworkHandler.OnNetworkMsg(cContext, cPacket);
                swProcessTime.Stop();

                // null = not handled, empty string = handled
                if (szProtoName != null)
                {
#if DEBUG
                    CServerLog.GetLogger().packet("[PacketProfile] [{0}]", szProtoName);
#endif

                    CServerLog.GetLogger().packet_info(szProtoName, cContext.IPAddress.ToString(),
                        cContext.RemotePort, (int) cContext.Socket.Handle, recv_time,
                        swProcessTime.Elapsed.TotalSeconds,
                        byFirst, bySecond);
                    return;
                }
            }
            catch (ProtocolSizeException pse)
            {
                CServerLog.GetLogger().error(pse.Message);
                return;
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error($"CProcessClientData::OnReceiveData Process Error - {e.Message}\r\n{e.StackTrace}");
                return;
            }

            // ignore ANTIBOT
            if (byFirst == 1 && bySecond == 0xEC) return;
            if (byFirst == 1 && bySecond == 0xED) return;
            
            // Calculate header to uint
            var header = (uint) (byFirst << 16 | bySecond << 8 | byThird);

            // Copy data parts to a new buffer array
            // 1.0 framing is F1 + wSize(2) + 3 class bytes + data + F2, so the user
            // area starts at offset 6 and is exactly wSize bytes. The 3.0 constants
            // here sliced from offset 9, which handed every handler a buffer shifted
            // two bytes early and short by two at the end.
            var wSize = BitConverter.ToUInt16(buff, 1);
            if (buff.Length < wSize + 7)
            {
                CServerLog.GetLogger().error(
                    "[CProcessClientData::OnReceiveData] truncated frame, length = {0}, wSize = {1}",
                    buff.Length, wSize);
                return;
            }
            var bufData = new byte[wSize];
            Array.Copy(buff, 6, bufData, 0, wSize);
            
            // Get packet process instance from our database
            var pFilter = new CSharedVariable.LogicPacketFilter {Header = header, ServerType = 0};
            CSharedVariable.PacketInstances.TryGetValue(pFilter, out var pProcessMethod);
            
            // Ensure it is existed and it is stored correnspondingly
            if (pProcessMethod != null)
            {
                var swProcessTime = new Stopwatch();

                swProcessTime.Reset();
                swProcessTime.Start();
                try
                {
                    pProcessMethod.ProcessPacket(bufData, cContext);
                }
                catch (Exception pe)
                {
                    CServerLog.GetLogger().error(
                        $"[{pProcessMethod.GetType().Name}] First 0x{byFirst:X2} Second 0x{bySecond:X2} Process Error - {pe.Message}\r\n{pe.StackTrace}");
                    return;
                }
                swProcessTime.Stop();
                
#if DEBUG
                CServerLog.GetLogger().packet("[PacketProfile] [{0}]", pProcessMethod.GetType().Name);
#endif
                CServerLog.GetLogger().packet_info(pProcessMethod.GetType().Name, cContext.IPAddress.ToString(),
                    cContext.RemotePort, (int) cContext.Socket.Handle, recv_time, swProcessTime.Elapsed.TotalSeconds,
                    byFirst, bySecond);

                CServerLog.PrintSvrState(pProcessMethod.GetType().Name, cContext.IPAddress.ToString(),
                    cContext.RemotePort, (int) cContext.Socket.Handle, recv_time, swProcessTime.Elapsed.TotalSeconds, byFirst, bySecond);

                //var eResult = pProcessMethod.GetLastResult();
                //if (eResult != EPacketError.NORMAL)
                //    CLogger.GetLogger().error($"[ !PACKET PROCESS ERROR! ][ {pProcessMethod.GetType().Name} (First {nFirst} Second {nSecond} Third {nThird}) ][ Result {eResult} ]");
            }
            else
            {
                //CServerLog.GetLogger().PrintToConsole($"[ NOT INSTALLED DATABASE ][ INVALID PACKET First {byFirst} Second {bySecond} Third {byThird} ]");
                CServerLog.GetLogger().SettingCheck($"[ NOT INSTALLED DATABASE ][ INVALID PACKET First {byFirst} Second {bySecond} Third {byThird} ]");
            }
        }
    }
}