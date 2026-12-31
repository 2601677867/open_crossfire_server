using System;
using System.Diagnostics;
using System.ServiceProcess;
using cf_gamesrv.Util;

namespace cf_gamesrv
{
    internal static class Application
    {
        private static GameServer svc;

        public static void Main(string[] args)
        {
            svc = new GameServer();
            StartProgram(args);
            StartService();
        }

        [Conditional("DEBUG")]
        private static void StartProgram(string[] args)
        {
            svc.Start(args);
            while (true)
            {
                if (Console.IsInputRedirected)
                {
                    // ReadKey throws on redirected input; EOF (null) means shut down.
                    var szLine = Console.ReadLine();
                    if (szLine == null) break;
                    if (szLine.Trim().Equals("r", StringComparison.OrdinalIgnoreCase))
                        DebugUtil.DumpRoomInfo();
                    if (szLine.Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) break;
                    continue;
                }

                var chKey = Console.ReadKey();
                
                // room debug info
                if (chKey.Key == ConsoleKey.R)
                {
                    DebugUtil.DumpRoomInfo();
                }

                if (chKey.Key == ConsoleKey.Escape || chKey.Key == ConsoleKey.Q)
                {
                    Console.WriteLine();
                    break;
                }
            }
            svc.Stop();
        }

        [Conditional("RELEASE")]
        private static void StartService()
        {
            var ServicesToRun = new ServiceBase[] {svc};
            ServiceBase.Run(ServicesToRun);
        }
    }
}