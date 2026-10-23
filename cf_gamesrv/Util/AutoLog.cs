using System.Runtime.CompilerServices;
using cf_gamesrv.Log;

namespace cf_gamesrv.Util
{
    public class AutoLog
    {
        public enum LOGTYPE
        {
            LT_INFO,
            LT_ERROR
        }
        
        public static void LogError(string szContext,
            LOGTYPE eLogType = LOGTYPE.LT_ERROR,
            string szLogType = "<<<ERROR>>>",
            [CallerFilePath] string szCallerPath = "",
            [CallerMemberName] string szCallerName = "", 
            [CallerLineNumber] int iCallerLineNum = 0)
        {
            CServerLog.GetLogger().error(szContext);
        }
        
        public static void LogError(string szContext,
            object arg1,
            LOGTYPE eLogType = LOGTYPE.LT_ERROR,
            string szLogType = "<<<ERROR>>>",
            [CallerFilePath] string szCallerPath = "",
            [CallerMemberName] string szCallerName = "", 
            [CallerLineNumber] int iCallerLineNum = 0)
        {
            CServerLog.GetLogger().error(szContext, arg1);
        }
        
        public static void LogError(string szContext,
            object arg1, object arg2,
            LOGTYPE eLogType = LOGTYPE.LT_ERROR,
            string szLogType = "<<<ERROR>>>",
            [CallerFilePath] string szCallerPath = "",
            [CallerMemberName] string szCallerName = "",
            [CallerLineNumber] int iCallerLineNum = 0)
        {
            CServerLog.GetLogger().error(szContext, arg1, arg2);
        }
        
        public static void LogError(string szContext,
            object arg1, object arg2, object arg3,
            LOGTYPE eLogType = LOGTYPE.LT_ERROR,
            string szLogType = "<<<ERROR>>>",
            [CallerFilePath] string szCallerPath = "",
            [CallerMemberName] string szCallerName = "",
            [CallerLineNumber] int iCallerLineNum = 0)
        {
            CServerLog.GetLogger().error(szContext, arg1, arg2, arg3);
        }
    }
}