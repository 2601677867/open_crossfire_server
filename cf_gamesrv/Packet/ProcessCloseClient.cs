using System;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using Network.Server;

using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.Packet
{
    internal static class CProcessCloseClient
    {
        public static void OnCloseSocket(IUserTokenBase token)
        {
            try
            {
                var cContext = (CMMUserContext) token;
                g_pNetworkHandler.ProcessFinishedClient(cContext);
                CMainServer.GetNetworkManager().RemoveSocketContext(cContext.nClientKey);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(
                    "OnCloseSocket Exception {0}\r\n{1}", 
                    e.Message, e.StackTrace);
            }
        }
    }
}