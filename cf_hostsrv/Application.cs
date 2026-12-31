using System;
using System.Diagnostics;
using System.ServiceProcess;

namespace cf_hostsrv
{
    internal static class Application
    {
        /// <summary>
        ///     Application entry point. Mirrors cf_loginsrv / cf_gamesrv / cf_gms:
        ///     DEBUG builds run as a console program, RELEASE builds as a Windows service.
        /// </summary>
        private static GameServerManager svc;

        private static void Main()
        {
            svc = new GameServerManager();
            StartProgram();
            StartService();
        }

        [Conditional("DEBUG")]
        private static void StartProgram()
        {
            var args = new[] {""};
            svc.Start(args);
            while (true)
            {
                if (Console.IsInputRedirected)
                {
                    // ReadKey throws on redirected input; EOF (null) means shut down.
                    if (Console.ReadLine() == null) break;
                    continue;
                }

                var chKey = Console.ReadKey();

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
