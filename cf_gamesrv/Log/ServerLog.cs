using System;
using Commons.Log;

namespace cf_gamesrv.Log
{
    internal static class CServerLog
    {
        public const string LOG_SHORT_NAME = "MM";

        private static CBaseLogHelper sm_pLogger;

        public static void Init(string sName, string sDirName, string sLogBaseDir, int nLogLevel)
        {
            sm_pLogger = new CBaseLogHelper(sName, sDirName, sLogBaseDir, nLogLevel);

            var pFormatter = sm_pLogger.GetFormatter();

            // Per-feature console channels. Levels keep the old file channels' verbosity, except
            // the per-packet/profile ones that used LEVEL_FATAL to mean "always write a file" -
            // those would flood the screen, so they now need ServerLogLevel 7.
            pFormatter.AddChannel("SVRSTATE_TIMEINFO", "PROFILE", LOGLEVEL.LEVEL_ALL, ConsoleColor.DarkGray);
            pFormatter.AddChannel("SVRSTATE_IOINFO", "PROFILE", LOGLEVEL.LEVEL_ALL, ConsoleColor.DarkGray);
            pFormatter.AddChannel("GMGMT_DESTROY", "NET", LOGLEVEL.LEVEL_WARN, ConsoleColor.DarkYellow);
            pFormatter.AddChannel("hackinfo", "HACK", LOGLEVEL.LEVEL_WARN, ConsoleColor.DarkRed);

            pFormatter.AddChannel("CONTENTS_LOG", "CONTENT", LOGLEVEL.LEVEL_INFO, ConsoleColor.Gray);
            pFormatter.AddChannel("CONTENTS_FAME", "FAME", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkGreen);
            pFormatter.AddChannel("CONTENTS_FPOINT", "POINT", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkGreen);
            pFormatter.AddChannel("FUNC_ITEM_USE", "ITEM", LOGLEVEL.LEVEL_INFO, ConsoleColor.Cyan);
            pFormatter.AddChannel("CONTENTS_GLOBALROOM", "GROOM", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkCyan);
            pFormatter.AddChannel("CONTENTS_GAMEROOM", "ROOM", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkCyan);
            pFormatter.AddChannel("CONTENTS_MISSION", "MISSION", LOGLEVEL.LEVEL_INFO, ConsoleColor.Magenta);
            pFormatter.AddChannel("CONTENTS_WAVE", "WAVE", LOGLEVEL.LEVEL_INFO, ConsoleColor.Magenta);
            pFormatter.AddChannel("CONTENTS_CLAN", "CLAN", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkYellow);
            pFormatter.AddChannel("CONTENTS_WEEKLY_WEAPON", "WEAPON", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkYellow);
            pFormatter.AddChannel("GAMEEND_HUGE_EP_GP", "REWARD", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkYellow);

            pFormatter.AddChannel("FEVER_SYSTEM", "FEVER", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkBlue);
            pFormatter.AddChannel("ATTENDANCE_SYSTEM", "ATTEND", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkBlue);
            pFormatter.AddChannel("MILEAGE_SYSTEM", "MILEAGE", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkBlue);

            pFormatter.AddChannel("GachaData", "GACHA", LOGLEVEL.LEVEL_INFO, ConsoleColor.Cyan);
            pFormatter.AddChannel("AI_GACHA", "GACHA", LOGLEVEL.LEVEL_INFO, ConsoleColor.Cyan);
            pFormatter.AddChannel("AI_GACHA_ERROR", "GACHA", LOGLEVEL.LEVEL_ERROR, ConsoleColor.Red);

            pFormatter.AddChannel("CHAT_HISTORY", "CHAT", LOGLEVEL.LEVEL_INFO, ConsoleColor.White);
            pFormatter.AddChannel("STORAGE", "STORAGE", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkCyan);
            pFormatter.AddChannel("ACTION", "ACTION", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkGray);
            pFormatter.AddChannel("PayLetter", "BILLING", LOGLEVEL.LEVEL_INFO, ConsoleColor.Magenta);

            pFormatter.AddChannel("TEMP1", "TEMP", LOGLEVEL.LEVEL_INFO, ConsoleColor.Blue);
            pFormatter.AddChannel("TEMP2", "TEMP", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkBlue);
        }

        public static CBaseLogHelper GetLogger()
        {
            return sm_pLogger;
        }

        public static void LogHackInfo(long lUSN, string szCallName, string szIPAddress, string szPCBID,
            short nChannelNumber, short nRoomNumber, int iCheatReason1, int iCheatReason2)
        {
            sm_pLogger.PrintToConsole(
                "[USN:{0}|{1}|{2}|PCBID:{3}|C:{4}|R:{5}|C1:{6}|C2:{7}]", "hackinfo",
                lUSN, szCallName, szIPAddress, szPCBID, nChannelNumber, nRoomNumber, iCheatReason1, iCheatReason2);
        }

        public static void PrintBillingLog(string log, params object[] args)
        {
            sm_pLogger.PrintToConsole(log, "PayLetter", args);
        }

        public static void LogAction(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "ACTION", args);
        }

        public static void LogStorage(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "STORAGE", args);
        }

        public static void PrintGachaLog(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "GachaData", args);
        }

        public static void PrintTimeInfo(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "timeinfo", args);
        }

        public static void PrintGMGMTDestroyInfo(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "GMGMT_DESTROY", args);
        }

        public static void LogTemp1(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "TEMP1", args);
        }

        public static void LogTemp2(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "TEMP2", args);
        }

        public static void PrintContentsLog(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CONTENTS_LOG", args);
        }

        public static void LogFameSystem(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CONTENTS_FAME", args);
        }

        public static void LogGlobalRoom(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CONTENTS_GLOBALROOM", args);
        }

        public static void PrintGameRoomLog(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CONTENTS_GAMEROOM", args);
        }

        public static void PrintMissionLog(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CONTENTS_MISSION", args);
        }

        public static void PrintFeverSystemLog(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "FEVER_SYSTEM", args);
        }

        public static void LogFPoint(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CONTENTS_FPOINT", args);
        }

        public static void PrintAttendanceSystemLog(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "ATTENDANCE_SYSTEM", args);
        }

        public static void PrintMileageSystemLog(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "MILEAGE_SYSTEM", args);
        }

        public static void LogWeeklyWeapon(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CONTENTS_WEEKLY_WEAPON", args);
        }

        public static void LogAIGacha(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "AI_GACHA", args);
        }

        public static void LogAIGachaError(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "AI_GACHA_ERROR", args);
        }

        public static void PrintChatHistory(string context, params object[] args)
        {
            sm_pLogger.PrintToConsole(context, "CHAT_HISTORY", args);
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
