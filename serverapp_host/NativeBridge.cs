using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ServerAppHost
{
    /// <summary>
    /// 原版 server.dll ILTServer (vtable 0x100b9098) 的 32 位 thiscall 桥接与引擎回调对象。
    /// 所有槽位调用约定均经 server.dll / ServerApp.exe 反汇编逐一核实：
    ///   ILTServer 槽函数：ecx = pServer (this)，栈参数由被调函数 ret N 清理。
    ///   回调对象 (g_pServer+0x848)：引擎仅调用 vtable +0x04 / +0x08 / +0x14 三个槽。
    /// </summary>
    internal static class NativeMethods
    {
        [DllImport("kernel32.dll", EntryPoint = "LoadLibraryA", CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleA", CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

        [DllImport("kernel32.dll", EntryPoint = "SetCurrentDirectoryA", CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern bool SetCurrentDirectory(string lpPathName);

        [DllImport("kernel32.dll", EntryPoint = "SetDllDirectoryA", CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern bool SetDllDirectory(string lpPathName);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern uint GetLastError();

        [DllImport("user32.dll", EntryPoint = "PostMessageA", CharSet = CharSet.Ansi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindow(IntPtr hWnd);

        [DllImport("winmm.dll")]
        internal static extern uint timeGetTime();

        [DllImport("ole32.dll")]
        internal static extern int CoInitialize(IntPtr pvReserved);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern IntPtr CreateEvent(IntPtr lpEventAttributes, bool bManualReset, bool bInitialState, string lpName);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetEvent(IntPtr hEvent);

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr hObject);
    }

    // ---- 导出函数（cdecl：CreateServer/DeleteServer 结尾均为裸 ret，调用者清栈）----
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate int CreateServerDelegate(int serverType, IntPtr cfg16, IntPtr outIfacePtr);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    internal delegate void DeleteServerDelegate(int flag);

    // ---- ILTServer 虚槽（thiscall：第 1 个参数对应 ecx=self，其余栈参数由 native ret N 清理）----
    // +0x00 (0x1003d6df, ret 4)：把回调对象指针写入 g_pServer+0x848，返回 0 (LT_OK)
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate int SetNotifyDelegate(IntPtr self, IntPtr cbObj);

    // +0x20 (0x1003d79c, ret 8)：设置 .rez 包列表 (const char** paths, int count)
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate byte SetRezListDelegate(IntPtr self, IntPtr pathArray, int count);

    // +0x28 (0x1003d7f1 -> 0x10042d75(0,1,1) ret 0xc，外层裸 ret)：加载/启动模块列表 (object.dll 等)
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate byte StartModulesDelegate(IntPtr self);

    // +0x68 (0x1003db32, ret 8)：NetMgr 驱动初始化/添加 ("internet" 驱动)
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate byte NetInitDelegate(IntPtr self, IntPtr a1, IntPtr a2);

    // +0x6c (0x1003db5f, ret 4)：查询 NetMgr 驱动/监听链表头指针
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate byte NetQueryListDelegate(IntPtr self, IntPtr outListPtr);

    // +0x70 (0x1003db8d, ret 4) 与 +0x74 (0x1003dbbb, ret 4)
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate byte NetListItemDelegate(IntPtr self, IntPtr item);

    // +0x7c (0x1003d8d5, ret 4)：HostSession 绑定 UDP 端口 (HostCfg1018*)
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate byte HostDelegate(IntPtr self, IntPtr cfg1018);

    // +0x64 (0x1003daee -> 0x100447a3 ret 8，外层 ret 4)：每帧引擎更新，返回 al=1 表示正常运行
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate byte UpdateDelegate(IntPtr self, int tickArg);

    // +0x60 (0x1003dac5, ret 8)：读取引擎当前状态描述字符串
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate void GetStatusStrDelegate(IntPtr self, IntPtr buf, int maxLen);

    // ---- 回调对象 vtable 槽委托（引擎调用方设置 ecx = cbObj，被调函数按下面 ret N 清栈）----
    // 槽 +0x04（原版 0x404110，ret 8）：arg1 = 级别/类型，arg2 = 日志字符串指针
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate void LogLevelCallback(IntPtr self, IntPtr arg1Level, IntPtr arg2Msg);

    // 槽 +0x08（原版 0x4030b0，ret 4）：转发到 +0x04(level=0)，arg1 = 日志字符串指针
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate void LogTextCallback(IntPtr self, IntPtr arg1Msg);

    // 槽 +0x14（原版 0x402ff0，ret 0xc，xor eax,eax）：宿主消息钩子，原版恒返回 0
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate int MsgHookCallback(IntPtr self, IntPtr a1, IntPtr a2, IntPtr a3);

    // 通用桩（不会被执行：已全量扫描 server.dll 对 g_pServer+0x848 的引用仅 3 处 call）
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    internal delegate int StubCallback(IntPtr self);

    internal static class EngineBridge
    {
        internal static CreateServerDelegate CreateServer;
        internal static DeleteServerDelegate DeleteServer;
        internal static IntPtr ServerDllModule = IntPtr.Zero;
        internal static IntPtr ILTServerPtr = IntPtr.Zero;

        private static IntPtr s_cbObject = IntPtr.Zero;
        private static IntPtr s_cbVTable = IntPtr.Zero;
        private static readonly Delegate[] s_keepAlive = new Delegate[16];
        private static readonly object s_logLock = new object();
        private static StreamWriter s_logWriter = null;
        internal static bool QuietConsole = false;

        internal static void InitLogFile(string path)
        {
            lock (s_logLock)
            {
                if (s_logWriter != null) { s_logWriter.Dispose(); s_logWriter = null; }
                s_logWriter = new StreamWriter(path, false, Encoding.UTF8) { AutoFlush = true };
            }
        }

        internal static void Log(string msg)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff ") + msg;
            lock (s_logLock)
            {
                if (!QuietConsole)
                {
                    try { Console.WriteLine(line); } catch { }
                }
                if (s_logWriter != null) s_logWriter.WriteLine(line);
            }
        }

        private static T GetVDelegate<T>(IntPtr objPtr, int slotByteOffset) where T : class
        {
            IntPtr vt = Marshal.ReadIntPtr(objPtr);
            IntPtr fn = Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + slotByteOffset));
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        internal static T GetILTDelegate<T>(int slotByteOffset) where T : class
        {
            return GetVDelegate<T>(ILTServerPtr, slotByteOffset);
        }

        [System.Security.SecuritySafeCritical]
        internal static string ReadCStringSafe(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero) return string.Empty;
            try
            {
                byte[] buf = new byte[1024];
                int n = 0;
                for (int i = 0; i < 1024; i++)
                {
                    byte b = Marshal.ReadByte(ptr, i);
                    if (b == 0) { n = i; break; }
                    buf[i] = b;
                    n = i + 1;
                }
                return Encoding.Default.GetString(buf, 0, n);
            }
            catch
            {
                return "<unreadable ptr 0x" + ptr.ToString("X") + ">";
            }
        }

        private static void OnLogLevel(IntPtr self, IntPtr level, IntPtr msgPtr)
        {
            string s = ReadCStringSafe(msgPtr);
            string lv = level.ToString();
            Log("[Engine Lv=" + lv + "] " + s);
        }

        private static void OnLogText(IntPtr self, IntPtr msgPtr)
        {
            string s = ReadCStringSafe(msgPtr);
            if (s.Length > 0)
                Log("[Engine] " + s);
        }

        private static int OnMsgHook(IntPtr self, IntPtr a1, IntPtr a2, IntPtr a3)
        {
            Log(string.Format("[Engine Hook +0x14] a1=0x{0:X} a2=0x{1:X} a3=0x{2:X}", a1.ToInt64(), a2.ToInt64(), a3.ToInt64()));
            return 0;
        }

        private static int OnStub(IntPtr self)
        {
            return 0;
        }

        internal static IntPtr CreateNotifyObject()
        {
            if (s_cbObject != IntPtr.Zero) return s_cbObject;

            s_cbVTable = Marshal.AllocHGlobal(64 * 4);
            s_cbObject = Marshal.AllocHGlobal(4);

            StubCallback stub = new StubCallback(OnStub);
            IntPtr stubPtr = Marshal.GetFunctionPointerForDelegate(stub);
            for (int i = 0; i < 64; i++)
                Marshal.WriteIntPtr(s_cbVTable, i * 4, stubPtr);

            LogLevelCallback cbLevel = new LogLevelCallback(OnLogLevel);
            LogTextCallback cbText = new LogTextCallback(OnLogText);
            MsgHookCallback cbHook = new MsgHookCallback(OnMsgHook);

            s_keepAlive[0] = stub;
            s_keepAlive[1] = cbLevel;
            s_keepAlive[2] = cbText;
            s_keepAlive[3] = cbHook;

            Marshal.WriteIntPtr(s_cbVTable, 0x04, Marshal.GetFunctionPointerForDelegate(cbLevel));
            Marshal.WriteIntPtr(s_cbVTable, 0x08, Marshal.GetFunctionPointerForDelegate(cbText));
            Marshal.WriteIntPtr(s_cbVTable, 0x14, Marshal.GetFunctionPointerForDelegate(cbHook));

            Marshal.WriteIntPtr(s_cbObject, 0, s_cbVTable);
            return s_cbObject;
        }

        internal static bool LoadAndCreateServer(string dllDir)
        {
            string fullServerPath = Path.Combine(dllDir, "server.dll");
            if (!File.Exists(fullServerPath))
            {
                Log("[Host] 找不到 server.dll: " + fullServerPath);
                return false;
            }

            // 保证 server.dll 的静态依赖 (MSVCR80/MSVCP80/MFC80 等) 与配置文件按原版目录解析
            NativeMethods.SetCurrentDirectory(dllDir);
            Environment.CurrentDirectory = dllDir;
            NativeMethods.SetDllDirectory(dllDir);
            // 注意：不要在此处调用 CoInitialize！CreateServer 预初始化 (0x1005f9bc) 会自行调用 CoInitialize(NULL) 要求 STA，
            // 若线程已是 MTA 会返回 RPC_E_CHANGED_MODE (0x80010106 < 0) 导致预初始化失败返回 rc=4。主线程已用 [STAThread] 标注。

            IntPtr hMod = NativeMethods.GetModuleHandle("server.dll");
            if (hMod == IntPtr.Zero)
                hMod = NativeMethods.LoadLibrary(fullServerPath);
            if (hMod == IntPtr.Zero)
            {
                Log("[Host] LoadLibrary(server.dll) 失败, Win32 Error = " + NativeMethods.GetLastError());
                return false;
            }
            ServerDllModule = hMod;
            Log("[Host] server.dll 模块句柄 = 0x" + hMod.ToString("X8"));

            // 预加载 ltmsg.dll：server.dll 预初始化 (0x1005f2f3) 会 LoadLibraryA("ltmsg.dll") 且要求非空，否则 CreateServer 返回 rc=4。
            // 提前显式加载既能在失败时拿到未被后续清理函数覆盖的准确 Win32Error，也能在成功时避免重复初始化开销。
            IntPtr hLtmsgAbs = NativeMethods.LoadLibrary(Path.Combine(dllDir, "ltmsg.dll"));
            uint errAbs = (uint)Marshal.GetLastWin32Error();
            Log(string.Format("[Host] 预加载 ltmsg.dll (绝对路径) 句柄 = 0x{0:X8}, LastError = {1}", hLtmsgAbs.ToInt64(), errAbs));
            IntPtr hLtmsgRel = NativeMethods.LoadLibrary("ltmsg.dll");
            uint errRel = (uint)Marshal.GetLastWin32Error();
            Log(string.Format("[Host] 预加载 ltmsg.dll (相对路径) 句柄 = 0x{0:X8}, LastError = {1}", hLtmsgRel.ToInt64(), errRel));

            IntPtr pCreate = NativeMethods.GetProcAddress(hMod, "CreateServer");
            IntPtr pDelete = NativeMethods.GetProcAddress(hMod, "DeleteServer");
            if (pCreate == IntPtr.Zero || pDelete == IntPtr.Zero)
            {
                Log("[Host] GetProcAddress(CreateServer/DeleteServer) 失败");
                return false;
            }
            CreateServer = (CreateServerDelegate)Marshal.GetDelegateForFunctionPointer(pCreate, typeof(CreateServerDelegate));
            DeleteServer = (DeleteServerDelegate)Marshal.GetDelegateForFunctionPointer(pDelete, typeof(DeleteServerDelegate));

            IntPtr cfg16 = Marshal.AllocHGlobal(16);
            IntPtr outSlot = Marshal.AllocHGlobal(4);
            try
            {
                for (int i = 0; i < 16; i++) Marshal.WriteByte(cfg16, i, 0);
                Marshal.WriteInt32(outSlot, 0);

                Log("[Host] 调用 CreateServer(2, cfg16, &out)...");
                int rc = CreateServer(2, cfg16, outSlot);
                IntPtr pIf = Marshal.ReadIntPtr(outSlot);
                Log(string.Format("[Host] CreateServer 返回 rc={0}, ILTServer=0x{1:X8}", rc, pIf.ToInt64()));
                if (rc != 0 || pIf == IntPtr.Zero)
                    return false;

                ILTServerPtr = pIf;
                IntPtr vt = Marshal.ReadIntPtr(ILTServerPtr);
                Log("[Host] ILTServer vtable = 0x" + vt.ToString("X8"));

                IntPtr cbObj = CreateNotifyObject();
                SetNotifyDelegate setNotify = GetILTDelegate<SetNotifyDelegate>(0x00);
                int snc = setNotify(ILTServerPtr, cbObj);
                Log("[Host] ILTServer::SetNotifyCallback(slot 0x00) 返回 " + snc + "，引擎日志回调已挂载");
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(cfg16);
                Marshal.FreeHGlobal(outSlot);
            }
        }

        internal static bool RegisterRezPackages()
        {
            string rezDir = Path.Combine(Environment.CurrentDirectory, "rez");
            string[] files = Directory.Exists(rezDir) ? Directory.GetFiles(rezDir, "*.rez") : new string[0];
            int count = Math.Min(files.Length, 150);
            Log("[Host] rez 包数量 = " + count + " (调用 ILTServer slot 0x20)");

            IntPtr arr = Marshal.AllocHGlobal(150 * 4);
            IntPtr[] strPtrs = new IntPtr[count];
            try
            {
                for (int i = 0; i < 150; i++) Marshal.WriteInt32(arr, i * 4, 0);
                for (int i = 0; i < count; i++)
                {
                    string full = Path.GetFullPath(files[i]);
                    IntPtr sp = Marshal.StringToHGlobalAnsi(full);
                    strPtrs[i] = sp;
                    Marshal.WriteIntPtr(arr, i * 4, sp);
                }
                SetRezListDelegate setRez = GetILTDelegate<SetRezListDelegate>(0x20);
                byte ok = setRez(ILTServerPtr, arr, count);
                Log("[Host] ILTServer slot 0x20 (SetRezList) 返回 " + ok);
                return ok != 0;
            }
            finally
            {
                for (int i = 0; i < strPtrs.Length; i++)
                    if (strPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(strPtrs[i]);
                Marshal.FreeHGlobal(arr);
            }
        }

        internal static bool PreHostDriverCheck()
        {
            // 对应 ServerApp 0x4034f0
            NetInitDelegate f68 = GetILTDelegate<NetInitDelegate>(0x68);
            byte r68 = f68(ILTServerPtr, IntPtr.Zero, IntPtr.Zero);
            Log("[Host] ILTServer +0x68 (NetMgr AddDriver internet) 返回 " + r68);

            IntPtr outList = Marshal.AllocHGlobal(16);
            try
            {
                for (int i = 0; i < 16; i++) Marshal.WriteByte(outList, i, 0);
                NetQueryListDelegate f6c = GetILTDelegate<NetQueryListDelegate>(0x6c);
                byte r6c = f6c(ILTServerPtr, outList);
                IntPtr head = Marshal.ReadIntPtr(outList);
                Log(string.Format("[Host] ILTServer +0x6c 返回 {0}, listHead = 0x{1:X8}", r6c, head.ToInt64()));

                if (r6c == 0 || head == IntPtr.Zero)
                    return false;

                IntPtr cur = head;
                IntPtr foundItem = IntPtr.Zero;
                int guard = 0;
                while (cur != IntPtr.Zero && guard++ < 10000)
                {
                    byte flags = Marshal.ReadByte(cur, 4);
                    if ((flags & 1) != 0)
                    {
                        foundItem = Marshal.ReadIntPtr(cur, 0);
                        break;
                    }
                    cur = Marshal.ReadIntPtr(cur, 0x98);
                }

                NetListItemDelegate f70 = GetILTDelegate<NetListItemDelegate>(0x70);
                byte r70 = f70(ILTServerPtr, head);
                Log("[Host] ILTServer +0x70 返回 " + r70 + ", foundItem = 0x" + foundItem.ToString("X"));

                if (foundItem == IntPtr.Zero)
                    return false;

                NetListItemDelegate f74 = GetILTDelegate<NetListItemDelegate>(0x74);
                byte r74 = f74(ILTServerPtr, foundItem);
                Log("[Host] ILTServer +0x74 返回 " + r74);
                return r74 != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(outList);
            }
        }

        internal static bool HostPort(int port)
        {
            // HostCfg1018: +0x00 u16 port, +0x08 u32 0x80, +0x0C char[0x1000]="HAHAHA", 其余清零
            IntPtr cfg = Marshal.AllocHGlobal(0x1018);
            try
            {
                byte[] zero = new byte[0x1018];
                Marshal.Copy(zero, 0, cfg, zero.Length);
                Marshal.WriteInt16(cfg, 0, (short)(port & 0xFFFF));
                Marshal.WriteInt32(cfg, 8, 0x80);
                byte[] name = Encoding.ASCII.GetBytes("HAHAHA\0");
                Marshal.Copy(name, 0, IntPtr.Add(cfg, 0xC), name.Length);

                HostDelegate hostFn = GetILTDelegate<HostDelegate>(0x7C);
                Log("[Host] 调用 ILTServer::Host(port=" + port + ")...");
                byte ok = hostFn(ILTServerPtr, cfg);
                Log("[Host] ILTServer::Host 返回 " + ok);
                return ok != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(cfg);
            }
        }

        internal static bool StartModules()
        {
            StartModulesDelegate fn = GetILTDelegate<StartModulesDelegate>(0x28);
            Log("[Host] 调用 ILTServer +0x28 加载/启动模块 (含 object.dll)...");
            byte ok = fn(ILTServerPtr);
            Log("[Host] ILTServer +0x28 返回 " + ok);
            return ok != 0;
        }

        internal static byte TickUpdate()
        {
            UpdateDelegate upd = GetILTDelegate<UpdateDelegate>(0x64);
            return upd(ILTServerPtr, 0);
        }

        internal static string GetStatusString()
        {
            IntPtr buf = Marshal.AllocHGlobal(256);
            try
            {
                GetStatusStrDelegate fn = GetILTDelegate<GetStatusStrDelegate>(0x60);
                fn(ILTServerPtr, buf, 255);
                return ReadCStringSafe(buf);
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        internal static void NotifyGsmWindow(IntPtr hwndMgr, int slot, int code)
        {
            if (hwndMgr != IntPtr.Zero && NativeMethods.IsWindow(hwndMgr))
            {
                int wp = ((slot & 0xFFFF) << 16) | (code & 0xFFFF);
                NativeMethods.PostMessage(hwndMgr, 0x440, (IntPtr)wp, IntPtr.Zero);
            }
        }
    }
}
