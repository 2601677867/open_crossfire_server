using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace ServerAppHost
{
    internal static class Program
    {
        private static volatile bool s_stop = false;
        private static IntPtr s_stopEvent = IntPtr.Zero;

        private static void Usage()
        {
            Console.WriteLine("ServerAppHost - 替代 ServerApp.exe 的原版引擎宿主 (使用原版 server.dll / Object.dll)");
            Console.WriteLine();
            Console.WriteLine("用法 1 (兼容 GameServerManager 5 参数):");
            Console.WriteLine("  ServerAppHost.exe <mgrHwnd> <port> <slot> <tokenA> <tokenB>");
            Console.WriteLine();
            Console.WriteLine("用法 2 (独立运行，无需管理器窗口):");
            Console.WriteLine("  ServerAppHost.exe --port 12000 [--slot 0] [--dll-dir <cf_hostsrv目录>] [--tick-ms 10]");
            Console.WriteLine("可选参数:");
            Console.WriteLine("  --quiet        只在日志文件 host_engine.log 记录引擎日志");
            Console.WriteLine("  --force-host   跳过 Host 前 NetMgr 链表检查失败的中止");
            Console.WriteLine("  --stay-on-error StartModules 失败后继续驻留运行（便于观察 UDP 端口与 Update 循环）");
        }

        private static string FindDefaultDllDir()
        {
            string cwd = Environment.CurrentDirectory;
            if (File.Exists(Path.Combine(cwd, "server.dll"))) return cwd;
            string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (File.Exists(Path.Combine(exeDir, "server.dll"))) return exeDir;
            const string fallback = @"D:\Works\reverse_cf\CFServerFull\cf_hostsrv";
            if (File.Exists(Path.Combine(fallback, "server.dll"))) return fallback;
            return exeDir;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // 校验当前进程为 32 位，否则无法加载 32 位 server.dll
            if (IntPtr.Size != 4)
            {
                Console.Error.WriteLine("[Host] 错误：本程序必须以 32 位 (x86) 运行才能加载 32 位 server.dll。");
                return 2;
            }

            IntPtr hwndMgr = IntPtr.Zero;
            int port = 12000;
            int slot = 0;
            int tickMs = 10;
            string dllDir = null;
            bool forceHost = false;
            bool quiet = false;
            bool stayOnError = false;
            bool selftestGsm = false;

            // 判断是否为 GSM 5 参数格式（首个参数为纯数字 hwnd）
            bool fiveArgMode = args.Length >= 5 && IsAllDigits(args[0]);
            if (fiveArgMode)
            {
                hwndMgr = new IntPtr(long.Parse(args[0]));
                port = int.Parse(args[1]);
                slot = int.Parse(args[2]);
            }
            else if (args.Length == 1 && (args[0] == "-h" || args[0] == "--help"))
            {
                Usage();
                return 0;
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--port" && i + 1 < args.Length) { port = int.Parse(args[++i]); }
                else if (args[i] == "--slot" && i + 1 < args.Length) { slot = int.Parse(args[++i]); }
                else if (args[i] == "--tick-ms" && i + 1 < args.Length) { tickMs = int.Parse(args[++i]); }
                else if (args[i] == "--dll-dir" && i + 1 < args.Length) { dllDir = args[++i]; }
                else if (args[i] == "--force-host") { forceHost = true; }
                else if (args[i] == "--quiet") { quiet = true; }
                else if (args[i] == "--stay-on-error") { stayOnError = true; }
                else if (args[i] == "--selftest-gsm") { selftestGsm = true; }
            }

            if (dllDir == null) dllDir = FindDefaultDllDir();
            dllDir = Path.GetFullPath(dllDir);
            EngineBridge.QuietConsole = quiet;

            string logPath = Path.Combine(dllDir, "host_engine.log");
            EngineBridge.InitLogFile(logPath);

            EngineBridge.Log("==================================================================");
            EngineBridge.Log(string.Format("[Host] ServerAppHost 启动: port={0}, slot={1}, tickMs={2}, dllDir={3}", port, slot, tickMs, dllDir));
            if (hwndMgr != IntPtr.Zero)
                EngineBridge.Log("[Host] 管理器窗口句柄 = 0x" + hwndMgr.ToInt64().ToString("X") + ", IsWindow=" + NativeMethods.IsWindow(hwndMgr));

            s_stopEvent = NativeMethods.CreateEvent(IntPtr.Zero, true, false, null);
            Console.CancelKeyPress += delegate(object s, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                s_stop = true;
                NativeMethods.SetEvent(s_stopEvent);
            };

            EngineBridge.NotifyGsmWindow(hwndMgr, slot, 0x00);

            // 1. 加载 server.dll + CreateServer + 注册日志回调对象
            if (!EngineBridge.LoadAndCreateServer(dllDir))
            {
                EngineBridge.Log("[Host] 阶段 1 失败：CreateServer 未完成。详见上方引擎日志或 server.dll 日志。");
                return 10;
            }

            // 2. 注册 .rez 列表（ILTServer +0x20）
            EngineBridge.RegisterRezPackages();

            // 3. Host 前 NetMgr 检查（ILTServer +0x68 / +0x6c / +0x70 / +0x74）
            bool netOk = EngineBridge.PreHostDriverCheck();
            if (!netOk && !forceHost)
                EngineBridge.Log("[Host] 警告：PreHostDriverCheck 未全部通过（原版会在此中止）。加 --force-host 可忽略，继续尝试 Host。当前先继续执行 Host 以观察引擎反馈。");

            // 4. Host 绑定 UDP 端口（ILTServer +0x7C）
            bool hostOk = EngineBridge.HostPort(port);
            if (!hostOk)
            {
                EngineBridge.Log("[Host] Host(port=" + port + ") 失败，引擎状态字符串: " + EngineBridge.GetStatusString());
                EngineBridge.NotifyGsmWindow(hwndMgr, slot, 0x16);
                Environment.Exit(11);
                return 11;
            }

            // 5. 加载/启动模块（ILTServer +0x28 -> object.dll 等）
            bool modOk = EngineBridge.StartModules();
            EngineBridge.Log("[Host] StartModules 返回 " + modOk + "，当前引擎状态: " + EngineBridge.GetStatusString());

            if (modOk)
            {
                EngineBridge.NotifyGsmWindow(hwndMgr, slot, 0x13);
                // 7. 启动 GSM 消息接收桥 (复刻原版 WM_COPYDATA 接收面 0x41d8c0/0x406240)
                GsmBridge.Start(hwndMgr, slot, port, dllDir);

                if (selftestGsm)
                {
                    // 实验 1: 完整用户块作为「第一个」消息发送（排除 writer 复用/Free 状态问题）
                    EngineBridge.Log("[SelfTest] 完整用户块 (第一个 writer)...");
                    typeof(GsmBridge).GetMethod("ProcessUserBlock",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                        .Invoke(null, new object[] { new byte[0x35C] });
                    EngineBridge.Log("[SelfTest] 完整用户块完成");

                    // 实验 2: 再发一次用户块（第二次 writer 复用）
                    EngineBridge.Log("[SelfTest] 完整用户块 (第二个 writer)...");
                    typeof(GsmBridge).GetMethod("ProcessUserBlock",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                        .Invoke(null, new object[] { new byte[0x35C] });
                    EngineBridge.Log("[SelfTest] 第二次用户块完成");

                    // 实验 3: 房间块
                    EngineBridge.Log("[SelfTest] 发送 5 房间块 (0x3AFC 全 0)...");
                    typeof(GsmBridge).GetMethod("ProcessRoomBlock",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                        .Invoke(null, new object[] { new byte[0x3AFC] });
                    EngineBridge.Log("[SelfTest] 5 房间块完成");
                }
            }
            else
            {
                EngineBridge.NotifyGsmWindow(hwndMgr, slot, 0x16);
                if (!stayOnError)
                {
                    EngineBridge.Log("[Host] StartModules 未成功（原版此处弹 Resource Load Failed 后退出）。使用 --stay-on-error 可继续驻留观察。");
                    EngineBridge.Log("[Host] 引擎处于半初始化状态，跳过 DeleteServer（实测此时调用会阻塞），由进程退出回收全部资源。");
                    Environment.Exit(12);
                    return 12;
                }
            }

            // 6. 启动 ServerUpdate 循环线程（对应原版 _beginthread(0x405030)）
            Thread updateThread = new Thread(new ThreadStart(delegate
            {
                EngineBridge.Log("[Update] ServerUpdate 线程已启动");
                int failCount = 0;
                uint lastTick = NativeMethods.timeGetTime();
                while (!s_stop)
                {
                    if (NativeMethods.WaitForSingleObject(s_stopEvent, 0) == 0)
                        break;

                    byte alive = 0;
                    try
                    {
                        alive = EngineBridge.TickUpdate();
                        // 原版消费线程与引擎更新串行化（0x4050ae 等待事件），这里每帧泵出
                        // WM_COPYDATA 队列并在引擎线程上执行 writer/ILTServer 调用。
                        GsmBridge.PumpQueue();
                    }
                    catch (Exception ex)
                    {
                        EngineBridge.Log("[Update] TickUpdate 抛出异常: " + ex);
                        break;
                    }

                    uint now = NativeMethods.timeGetTime();
                    if (alive == 0)
                    {
                        failCount++;
                        if (failCount == 1 || failCount % 100 == 0)
                            EngineBridge.Log("[Update] ILTServer +0x64 返回 0 (第 " + failCount + " 次)，状态: " + EngineBridge.GetStatusString());
                        EngineBridge.NotifyGsmWindow(hwndMgr, slot, 0x16);
                        if (failCount > 50)
                        {
                            EngineBridge.Log("[Update] 连续 50 次 Update 返回 false，更新线程退出。");
                            break;
                        }
                    }
                    else
                    {
                        if (failCount > 0)
                            EngineBridge.Log("[Update] ILTServer +0x64 恢复返回非 0。");
                        failCount = 0;
                    }

                    // 原版采用 WaitForSingleObject(event, sleepMs) 节流
                    uint elapsed = now - lastTick;
                    uint wait = elapsed < (uint)tickMs ? (uint)tickMs - elapsed : 0u;
                    lastTick = NativeMethods.timeGetTime();
                    if (wait > 0)
                        NativeMethods.WaitForSingleObject(s_stopEvent, wait);
                }
                EngineBridge.Log("[Update] ServerUpdate 线程退出");
            }));
            updateThread.IsBackground = true;
            updateThread.Start();


            // 7. 主线程驻留，等待退出指令
            EngineBridge.Log("[Host] 服务驻留中。控制台输入 quit 回车退出，或按 Ctrl+C 退出。");
            while (!s_stop)
            {
                if (!Console.IsInputRedirected)
                {
                    try
                    {
                        if (Console.KeyAvailable)
                        {
                            ConsoleKeyInfo k = Console.ReadKey(true);
                            if (k.Key == ConsoleKey.Q)
                            {
                                s_stop = true;
                                break;
                            }
                        }
                    }
                    catch { }
                }
                Thread.Sleep(500);
            }

            NativeMethods.SetEvent(s_stopEvent);
            GsmBridge.Stop();
            EngineBridge.Log("[Host] 正在关闭服务器 DeleteServer(1)...");
            try
            {
                if (EngineBridge.DeleteServer != null)
                    EngineBridge.DeleteServer(1);
            }
            catch (Exception ex)
            {
                EngineBridge.Log("[Host] DeleteServer 异常: " + ex.Message);
            }
            EngineBridge.NotifyGsmWindow(hwndMgr, slot, 0x16);
            if (s_stopEvent != IntPtr.Zero) NativeMethods.CloseHandle(s_stopEvent);
            EngineBridge.Log("[Host] 已退出");
            return 0;
        }

        private static bool IsAllDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }
    }
}
