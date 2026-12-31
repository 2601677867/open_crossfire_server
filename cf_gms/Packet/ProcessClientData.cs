using System;
using System.Diagnostics;
using cf_gms.Log;
using cf_gms.Socket;
using Network.Server;

namespace cf_gms.Packet
{
    /// <summary>
    ///     Receive entry (replaces the worker-thread extraction 0x4085a0.. and the virtual
    ///     OnNetworkMsg hop 0x4174C0): validate frame (0x407FC0), unwrap 0-class frames
    ///     (0x407C20), then dispatch 2/3/4/5 to CGameNetworkHandler.OnNetworkMsg.
    /// </summary>
    internal static class CProcessClientData
    {
        public static void OnReceiveData(IUserTokenBase tokenBase, byte[] buff, double recv_time)
        {
            // PushServerMessage calls ReceiveEvent with token == null; cf_gms never uses it,
            // and the original worker thread only calls the dispatcher with a live context.
            if (tokenBase == null) return;
            if (buff == null || buff.Length == 0) return;

            var ctx = tokenBase as CGmsUserContext;
            if (ctx == null) return;

            var nValid = CGmsPacketCodec.ValidateFrame(buff);
            if (nValid != 1)
            {
                if (nValid < 0)
                    CServerLog.Info("[CGameNetworkHandler::OnNetworkMsg][Invalid Packet Received!]");
                else
                    CServerLog.Info("[CGameNetworkHandler::OnNetworkMsg][Gutless Packet Received!]");
                return;
            }

            var wSize = BitConverter.ToUInt16(buff, 1);
            if (wSize + CGmsProtocol.OVERHEAD > buff.Length)
            {
                CServerLog.Info("[CGameNetworkHandler::OnNetworkMsg][Gutless Packet Received!]");
                return;
            }

            var byFirst = buff[3];
            var bySecond = buff[4];
            var byThird = buff[5];

            // 0-class wrapper: First == 0 && Second == 0 (0x407F60/0x407F80 gate in 0x408601..0x40862c).
            // On success the original copies inner_len into the header and clears the 4 trailer
            // bytes; the packet is then consumed silently by the First=0 default branch.
            if (byFirst == CGmsProtocol.FIRST_ZERO && bySecond == 0)
            {
                var info = CGmsPacketCodec.UnwrapZeroClass(buff);
                if (!info.Valid)
                {
                    // 0x407C20 returned 0 -> state forced to 0 (0x40862e) -> same Gutless/Invalid pair.
                    if (BitConverter.ToInt16(buff, 1) < 0)
                        CServerLog.Info("[CGameNetworkHandler::OnNetworkMsg][Invalid Packet Received!]");
                    else
                        CServerLog.Info("[CGameNetworkHandler::OnNetworkMsg][Gutless Packet Received!]");
                    return;
                }

                CServerLog.Debug(
                    "[ZeroClass] decrypted cls=0 innerLen={0} checksum=0x{1:X4} cipher={2}B plain[0..4]={3}",
                    (int) info.InnerLength, (int) info.Checksum, info.CipherLength,
                    Hex(info.Plain, 4));
                return;
            }

            if (!CGmsPacketCodec.TryParse(buff, out var pkt, out _)) return;

            CServerLog.Debug("[ RECV ] First 0x{0:X2} Second 0x{1:X2} Third 0x{2:X2} len={3}",
                pkt.First, pkt.Second, pkt.Third, pkt.BodyLength);

            try
            {
                var swProcess = Stopwatch.StartNew();
                var nHandled = CMainServer.GetGameNetworkHandler().OnNetworkMsg(ctx.ClientKey, pkt);
                swProcess.Stop();

                if (nHandled >= 0)
                {
                    var handle = 0;
                    try { if (ctx.Socket != null) handle = (int) ctx.Socket.Handle; } catch { }

                    CServerLog.GetLogger().packet_info(
                        string.Format("GMS {0}/{1}/{2}", pkt.First, pkt.Second, pkt.Third),
                        ctx.IpString, ctx.RemotePort, handle, recv_time,
                        swProcess.Elapsed.TotalSeconds, pkt.First, pkt.Second);
                    CServerLog.PrintSvrState(
                        string.Format("GMS {0}/{1}/{2}", pkt.First, pkt.Second, pkt.Third),
                        ctx.IpString, ctx.RemotePort, handle, recv_time,
                        swProcess.Elapsed.TotalSeconds, pkt.First, pkt.Second);
                }
            }
            catch (Exception e)
            {
                CServerLog.Error(
                    "CProcessClientData::OnReceiveData Process Error cls={0}/{1}/{2} key={3} - {4}\r\n{5}",
                    byFirst, bySecond, byThird, ctx.ClientKey, e.Message, e.StackTrace);
            }
        }

        private static string Hex(byte[] data, int count)
        {
            if (data == null || data.Length == 0) return "";
            var n = Math.Min(count, data.Length);
            var sb = new System.Text.StringBuilder(n * 3);
            for (var i = 0; i < n; i++) sb.Append(data[i].ToString("X2")).Append(' ');
            return sb.ToString().TrimEnd();
        }
    }
}
