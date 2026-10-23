using cf_gamesrv.Manager;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;

namespace cf_gamesrv.Util
{
    public static class GlobalVariable
    {
        public static CGameNetworkHandler g_pNetworkHandler = null;
        public static CChannelMgmt g_pChannelMgmt = null;
        public static CNetworkMgr g_pNetworkMgr = null;
    }
}