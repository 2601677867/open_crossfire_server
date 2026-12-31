using System;
using Commons.Log;

namespace cf_gms.Log
{
    /// <summary>
    ///     Console-only logging facade. Same pattern as cf_loginsrv / cf_gamesrv: everything is
    ///     queued and written to stdout by CBaseLogHelper's worker thread; nothing goes to disk
    ///     (ServerLogPath in ServerInfo.ini is parsed for compatibility but ignored).
    /// </summary>
    internal static class CServerLog
    {
        public const string LOG_SHORT_NAME = "GM";

        private static CBaseLogHelper sm_pLogger;

        public static void Init(string sName, string sDirName, string sLogBaseDir, int nLogLevel)
        {
            sm_pLogger = new CBaseLogHelper(sName, sDirName, sLogBaseDir, nLogLevel);

            var pFormatter = sm_pLogger.GetFormatter();
            pFormatter.AddChannel("SVRSTATE_TIMEINFO", "PROFILE", LOGLEVEL.LEVEL_ALL, ConsoleColor.DarkGray);
            pFormatter.AddChannel("SVRSTATE_IOINFO", "PROFILE", LOGLEVEL.LEVEL_ALL, ConsoleColor.DarkGray);
            pFormatter.AddChannel("GMGMT", "GMGMT", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkCyan);
            pFormatter.AddChannel("GMGMT_DEBUG", "GMGMT", LOGLEVEL.LEVEL_DEBUG, ConsoleColor.DarkGray);
        }

        public static CBaseLogHelper GetLogger()
        {
            return sm_pLogger;
        }

        /// <summary>Original 0x40A780 level 3 lines (always-on operational log).</summary>
        public static void Info(string context, params object[] args)
        {
            sm_pLogger.info(context, args);
        }

        /// <summary>Original 0x40A780 level 1 / 0x409BB0 0x0F/0x21/0x22 lines (verbose diagnostics).</summary>
        public static void Debug(string context, params object[] args)
        {
            sm_pLogger.debug(context, args);
        }

        public static void Warn(string context, params object[] args)
        {
            sm_pLogger.warn(context, args);
        }

        public static void Error(string context, params object[] args)
        {
            sm_pLogger.error(context, args);
        }

        public static void PrintPrimaryError(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "1_ERROR", args);
        }

        public static void PrintSvrState(string name, string ip, int port, int handle, double recv_time,
            double process_time, byte First, byte Second, params object[] args)
        {
            sm_pLogger.PrintToConsole("{0} {1}:{2} h={3} cls={4}/{5} recv={6:F6}s proc={7:F6}s total={8:F6}s",
                "SVRSTATE_TIMEINFO", name, ip, port, handle, First, Second, recv_time, process_time,
                recv_time + process_time);
        }

        public static void PrintSvrIoState(string context)
        {
            sm_pLogger.PrintToConsole("io {0}", "SVRSTATE_IOINFO", context);
        }
    }
}
