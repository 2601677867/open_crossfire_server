using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;

namespace cf_gamesrv.System
{
    public class CVVIPKillCounter : CSingleton<CVVIPKillCounter>
    {
        public bool LoadUserVVIPKillCounterInfoFromDBServer(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_LOAD_USER_VVIP_KILL_COUNTER_INFO, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                CServerLog.PrintPrimaryError(
                    "LoadUserVVIPKillCounterInfoFromDBServer dbexecutequery failed | usn {0}", 
                    cContext.tStatInfo.nUserID);
                return false;
            }

            while (cParser.Peek())
            {
                var lInvenSRL = cParser.GetLong(1);
                var nKill = cParser.GetInt(2);
                
                cContext.tStatInfo.dicKillCounter.Add(lInvenSRL, nKill);
            }

            return true;
        }
    }
}