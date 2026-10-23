using System;
using Commons.Log;
using Security.Dump;

namespace Security.SafeCall
{
    public class CSafeCall
    {
        private readonly bool m_bDump;

        public CSafeCall(bool dump)
        {
            m_bDump = dump;
        }

        public bool TryCall(Func<bool> sFunc)
        {
#if RELEASE
                try
                {
                    return sFunc();
                } catch (Exception e) {
                    CPublicLogger.GetLogger().fatal(e.Message + "\r\n" + e.StackTrace);
                    if (m_bDump)
                    {
                        CMiniDump.TryDump(
                            string.Format("{0}\\dump\\FATAL_{1:yyyy-MM-dd-HH-mm-ss}.dmp", 
                                CPublicLogger.GetLogger().GetFullLogPath(), DateTime.Now));
                    }
                    return false;
                }
#else
            return sFunc();
#endif
        }
        
        public static void UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;

            // The log queue is a single worker thread and fatal() waits for it to drain -
            // both are useless when that thread is what threw. Report straight to stderr so
            // the message survives even if the rest of the logging system is already dead.
            try
            {
                Console.Error.WriteLine("[UNHANDLED] " + (ex?.GetType().Name ?? "unknown") + ": " + ex?.Message);
                Console.Error.WriteLine("[UNHANDLED] " + ex?.StackTrace);
                Console.Error.Flush();
            }
            catch
            {
                // A closed console handle must not replace the real failure.
            }

            try
            {
                CPublicLogger.GetLogger().fatal(ex?.Message);
            }
            catch
            {
                // Reporting must never throw on the way out.
            }

            try
            {
                CMiniDump.TryDump(
                    string.Format("{0}\\dump\\EXCEPTION_{1:yyyy-MM-dd-HH-mm-ss}.dmp",
                    CPublicLogger.GetLogger().GetFullLogPath(), DateTime.Now));
            }
            catch
            {
            }
        }
    }
}