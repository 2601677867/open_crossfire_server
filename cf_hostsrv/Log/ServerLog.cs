using System;
using System.IO;
using Commons.Log;

namespace cf_hostsrv.Log
{
    /// <summary>
    ///     Logging facade. Same pattern as cf_loginsrv / cf_gamesrv / cf_gms:
    ///     everything is queued and written to stdout by CBaseLogHelper's worker thread.
    ///     Additionally every line is mirrored to hostsrv_console.log next to the exe
    ///     (console window content is lost on exit; file keeps the [Bridge] evidence).
    /// </summary>
    internal static class CServerLog
    {
        public const string LOG_SHORT_NAME = "HM";

        private static CBaseLogHelper sm_pLogger;
        private static readonly object sm_pFileLock = new object();
        private static string sm_szFilePath;

        public static void Init(string sName, string sDirName, string sLogBaseDir, int nLogLevel)
        {
            sm_pLogger = new CBaseLogHelper(sName, sDirName, sLogBaseDir, nLogLevel);

            var pFormatter = sm_pLogger.GetFormatter();
            pFormatter.AddChannel("SVRSTATE_TIMEINFO", "PROFILE", LOGLEVEL.LEVEL_ALL, ConsoleColor.DarkGray);
            pFormatter.AddChannel("SVRSTATE_IOINFO", "PROFILE", LOGLEVEL.LEVEL_ALL, ConsoleColor.DarkGray);
            pFormatter.AddChannel("HOST", "HOST", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkCyan);
            pFormatter.AddChannel("HOST_DEBUG", "HOST", LOGLEVEL.LEVEL_DEBUG, ConsoleColor.DarkGray);

            // 镜像日志文件: exe 同目录 hostsrv_console.log
            try
            {
                sm_szFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "hostsrv_console.log");
                File.AppendAllText(sm_szFilePath,
                    string.Format("\r\n====== {0:yyyy-MM-dd HH:mm:ss} hostsrv start (pid={1}) ======\r\n",
                        DateTime.Now, System.Diagnostics.Process.GetCurrentProcess().Id));
            }
            catch
            {
                sm_szFilePath = null; // 文件不可用时静默降级为纯控制台
            }
        }

        private static void Mirror(string szLevel, string szContext, object[] gArgs)
        {
            if (sm_szFilePath == null) return;
            string szLine;
            try { szLine = gArgs != null && gArgs.Length > 0 ? string.Format(szContext, gArgs) : szContext; }
            catch { szLine = szContext + " <fmt-fail>"; }
            try
            {
                lock (sm_pFileLock)
                {
                    File.AppendAllText(sm_szFilePath,
                        string.Format("{0:HH:mm:ss.fff} [{1}] {2}\r\n", DateTime.Now, szLevel, szLine));
                }
            }
            catch { }
        }

        public static CBaseLogHelper GetLogger()
        {
            return sm_pLogger;
        }

        public static void Info(string context, params object[] args)
        {
            sm_pLogger.info(context, args);
            Mirror("I", context, args);
        }

        public static void Debug(string context, params object[] args)
        {
            sm_pLogger.debug(context, args);
            Mirror("D", context, args);
        }

        public static void Warn(string context, params object[] args)
        {
            sm_pLogger.warn(context, args);
            Mirror("W", context, args);
        }

        public static void Error(string context, params object[] args)
        {
            sm_pLogger.error(context, args);
            Mirror("E", context, args);
        }

        public static void PrintPrimaryError(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "1_ERROR", args);
            Mirror("E!", context, args);
        }
    }
}
