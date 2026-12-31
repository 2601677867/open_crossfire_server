using System;
using cf_gms.Log;
using cf_gms.Socket;
using Network.Server;

namespace cf_gms.Packet
{
    /// <summary>
    ///     Socket closed path: release slot counters (0x417600), then drop the context from the
    ///     key table (0x402ED0 slot reset in the original close path).
    /// </summary>
    internal static class CProcessCloseClient
    {
        public static void OnCloseSocket(IUserTokenBase token)
        {
            try
            {
                var ctx = token as CGmsUserContext;
                if (ctx == null) return;

                CMainServer.GetGameNetworkHandler()?.ProcessFinishedClient(ctx);
                CMainServer.GetNetworkManager()?.RemoveSocketContext(ctx.ClientKey);
            }
            catch (Exception e)
            {
                CServerLog.Error("OnCloseSocket Exception {0}\r\n{1}", e.Message, e.StackTrace);
            }
        }
    }
}
