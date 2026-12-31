using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using cf_hostsrv.Config;
using cf_hostsrv.Log;

namespace cf_hostsrv.Net
{
    /// <summary>
    ///     方案 A 桥：cf_hostsrv (GSM 角色) 与 ServerAppHost.exe (原版 server.dll/Object.dll 宿主) 之间的
    ///     WM_COPYDATA / 0x440 消息通道，复刻原版 GameServerManager.exe 的 GSM→ServerApp 窗口协议。
    ///
    ///     下行 (GSM → ServerAppHost):
    ///       SendMessageTimeoutA(hwndBridge, WM_COPYDATA=0x4A, 0, &COPYDATASTRUCT)
    ///         dwData = 5   : 0x3AFC 开房块   (来自 3/04 GAMESTART body+4)
    ///         dwData = 0xC : 0x35C  用户块   (来自 3/0B GAMEJOIN body+8)
    ///         dwData = 0x21: 0xB4   AIGACHA  (来自 3/17)
    ///     上行 (ServerAppHost → 本窗口): PostMessageA(hwndMgr, 0x440, (slot&lt;&lt;16)|code, lp)
    ///         code 0x00 = 启动中 / 0x13 = 引擎就绪 / 0x16 = 启动或运行失败
    ///         code 6    = 房间块处理完成 (原版 ServerApp 0x4059d9) → 触发 3/05 回包
    ///         code 0xD  = 用户块处理完成 (原版 ServerApp 0x405f87, lp=用户首 dword)
    ///
    ///     ServerAppHost 启动后把桥窗口句柄写入 gsm_bridge_hwnd_&lt;port&gt;.txt 供本类读取。
    /// </summary>
    internal sealed class CServerAppHostBridge
    {
        private const uint WM_COPYDATA = 0x4A;
        private const uint MSG_GSM_CODE = 0x440;
        private const int DwDataRoom = 5;
        private const int DwDataUser = 0xC;
        private const int DwDataAigacha = 0x21;
        /// <summary>cf_hostsrv 扩展：3/07 DESTROY_ROOM 通知（载荷 { u32 slot, u16 ch, u16 room, u32 matchKey }）。</summary>
        private const int DwDataDestroyRoom = 0x64;

        private const int CodeStarting = 0x00;
        private const int CodeReady = 0x13;
        private const int CodeFailed = 0x16;
        private const int CodeRoomDone = 6;
        private const int CodeUserDone = 0xD;
        /// <summary>宿主 ACK：3/07 销毁通知已处理，slot 无活房间，可回收进程。</summary>
        private const int CodeRoomDestroyed = 0x12;

        internal sealed class HostInstance
        {
            public int Slot;
            public int Port;
            public Process Process;
            public IntPtr BridgeHwnd = IntPtr.Zero;
            public volatile bool Ready;
        }

        private readonly object m_pLock = new object();
        private readonly Dictionary<int, HostInstance> m_gHosts = new Dictionary<int, HostInstance>();
        private readonly string m_szExePath;
        private readonly string m_szWorkDir;

        private IntPtr m_hMgrWnd = IntPtr.Zero;
        private Thread m_pWndThread;
        private volatile bool m_bRunning;

        // ---- 事件回调 (由 GmsLink 挂接) ----
        public Action<int> OnRoomBlockDone;              // (slot)
        public Action<int, uint> OnUserBlockDone;        // (slot, firstDword)
        public Action<int> OnHostFailed;                 // (slot)
        public Action<int> OnRoomDestroyed;              // (slot) — 宿主 ACK 3/07 已处理，可回收进程

        // ---- Win32 ----
        private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);

        [DllImport("user32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern ushort RegisterClassA(ref WNDCLASSA wc);

        [DllImport("user32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr CreateWindowExA(uint exStyle, string cls, string name, uint style,
            int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetMessageA(out MSG msg, IntPtr hwnd, uint min, uint max);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG msg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessageA(ref MSG msg);

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr DefWindowProcA(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);

        [DllImport("user32.dll")]
        private static extern void PostQuitMessage(int nExitCode);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeoutA(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [StructLayout(LayoutKind.Sequential)]
        private struct WNDCLASSA
        {
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            [MarshalAs(UnmanagedType.LPStr)] public string lpszMenuName;
            [MarshalAs(UnmanagedType.LPStr)] public string lpszClassName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct COPYDATASTRUCT
        {
            public IntPtr dwData;
            public IntPtr cbData;
            public IntPtr lpData;
        }

        private static readonly WndProcDelegate s_wndProc = WndProcThunk;
        private static CServerAppHostBridge sm_pInstance;

        public CServerAppHostBridge(string szExePath, string szWorkDir)
        {
            m_szExePath = szExePath;
            m_szWorkDir = szWorkDir;
            sm_pInstance = this;
        }

        public static CServerAppHostBridge GetInstance()
        {
            return sm_pInstance;
        }

        // ================= 生命周期 =================

        public bool Start()
        {
            if (m_bRunning) return true;

            var hInst = Marshal.GetHINSTANCE(typeof(CServerAppHostBridge).Module);
            var wc = new WNDCLASSA
            {
                style = 0,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc),
                hInstance = hInst,
                hbrBackground = IntPtr.Zero,
                lpszMenuName = null,
                lpszClassName = "CfHostsrvGsmMgrWnd"
            };
            if (RegisterClassA(ref wc) == 0)
            {
                var err = Marshal.GetLastWin32Error();
                if (err != 1410)
                {
                    CServerLog.Error("[Bridge] RegisterClass failed err={0}", err);
                    return false;
                }
            }

            m_bRunning = true;
            m_pWndThread = new Thread(WndThreadProc) { IsBackground = true, Name = "GsmMgrWindow" };
            m_pWndThread.Start();

            for (var i = 0; i < 200 && m_hMgrWnd == IntPtr.Zero; i++) Thread.Sleep(10);
            if (m_hMgrWnd == IntPtr.Zero)
            {
                CServerLog.Error("[Bridge] manager window creation failed");
                m_bRunning = false;
                return false;
            }

            CServerLog.Info("[Bridge] GSM manager window ready: hwnd=0x{0:X}", m_hMgrWnd.ToInt64());
            return true;
        }

        public void Stop()
        {
            m_bRunning = false;
            if (m_hMgrWnd != IntPtr.Zero)
                PostMessageW(m_hMgrWnd, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE → PostQuitMessage
            if (m_pWndThread != null && m_pWndThread.IsAlive) m_pWndThread.Join(1500);

            lock (m_pLock)
            {
                foreach (var h in m_gHosts.Values)
                {
                    try
                    {
                        if (h.Process != null && !h.Process.HasExited)
                        {
                            // Ctrl+Break 触发 ServerAppHost 的正常退出路径 (DeleteServer(1))
                            SendCtrlBreak(h.Process);
                        }
                    }
                    catch { }
                }
                foreach (var h in m_gHosts.Values)
                {
                    try
                    {
                        if (h.Process != null && !h.Process.HasExited)
                        {
                            h.Process.WaitForExit(3000);
                            if (!h.Process.HasExited) h.Process.Kill();
                        }
                    }
                    catch { }
                }
                m_gHosts.Clear();
            }
            CServerLog.Info("[Bridge] stopped");
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);

        private static void SendCtrlBreak(Process p)
        {
            try
            {
                // GenerateConsoleCtrlEvent(CTRL_BREAK_EVENT=1, processGroupId)
                // 子进程以 CREATE_NEW_PROCESS_GROUP 启动，groupId = 其 pid。
                GenerateConsoleCtrlEvent(1, (uint) p.Id);
            }
            catch { }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GenerateConsoleCtrlEvent(uint dwCtrlEvent, uint dwProcessGroupId);

        // ================= GSM 管理窗口 =================

        private void WndThreadProc()
        {
            var hInst = Marshal.GetHINSTANCE(typeof(CServerAppHostBridge).Module);
            m_hMgrWnd = CreateWindowExA(0, "CfHostsrvGsmMgrWnd", "cf_hostsrv GSM Manager", 0,
                0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
            if (m_hMgrWnd == IntPtr.Zero)
            {
                CServerLog.Error("[Bridge] CreateWindow failed err={0}", Marshal.GetLastWin32Error());
                return;
            }

            MSG msg;
            while (m_bRunning)
            {
                var r = GetMessageA(out msg, IntPtr.Zero, 0, 0);
                if (r <= 0) break;
                TranslateMessage(ref msg);
                DispatchMessageA(ref msg);
            }

            if (m_hMgrWnd != IntPtr.Zero)
            {
                DestroyWindow(m_hMgrWnd);
                m_hMgrWnd = IntPtr.Zero;
            }
        }

        private static IntPtr WndProcThunk(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp)
        {
            if (msg == MSG_GSM_CODE)
            {
                sm_pInstance?.OnGsmCode((int) wp, lp);
                return IntPtr.Zero;
            }
            if (msg == 0x0010) // WM_CLOSE
            {
                PostQuitMessage(0);
                return IntPtr.Zero;
            }
            return DefWindowProcA(hwnd, msg, wp, lp);
        }

        private void OnGsmCode(int wp, IntPtr lp)
        {
            var nSlot = (wp >> 16) & 0xFFFF;
            var nCode = wp & 0xFFFF;

            switch (nCode)
            {
                case CodeStarting:
                    CServerLog.Info("[Bridge] slot {0}: engine starting", nSlot);
                    break;
                case CodeReady:
                    CServerLog.Info("[Bridge] slot {0}: engine ready (0x13)", nSlot);
                    lock (m_pLock)
                    {
                        HostInstance h;
                        if (m_gHosts.TryGetValue(nSlot, out h)) h.Ready = true;
                    }
                    break;
                case CodeFailed:
                    CServerLog.Warn("[Bridge] slot {0}: engine reported failure (0x16)", nSlot);
                    OnHostFailed?.Invoke(nSlot);
                    break;
                case CodeRoomDone:
                    CServerLog.Info("[Bridge] slot {0}: room block processed (code 6)", nSlot);
                    OnRoomBlockDone?.Invoke(nSlot);
                    break;
                case CodeUserDone:
                    CServerLog.Info("[Bridge] slot {0}: user block processed (code 0xD, lp=0x{1:X})", nSlot, lp.ToInt64());
                    OnUserBlockDone?.Invoke(nSlot, (uint) lp.ToInt64());
                    break;
                case CodeRoomDestroyed:
                    CServerLog.Info("[Bridge] slot {0}: room destroyed ack (code 0x12), reclaiming host process", nSlot);
                    lock (m_pLock)
                    {
                        HostInstance h;
                        if (m_gHosts.TryGetValue(nSlot, out h))
                        {
                            h.Ready = false;
                            h.BridgeHwnd = IntPtr.Zero;
                            var pProc = h.Process;
                            // 后台线程回收进程。注意：不能用 GenerateConsoleCtrlEvent——
                            // ServerAppHost 未以 CREATE_NEW_PROCESS_GROUP 启动时，CtrlBreak
                            // 会广播到调用者的整个共享 console（把 cf_hostsrv/上层进程一起杀掉）。
                            // 直接 Kill，EnsureHost 下次检测 HasExited 自动重启新实例。
                            ThreadPool.QueueUserWorkItem(_ =>
                            {
                                try
                                {
                                    if (pProc != null && !pProc.HasExited) pProc.Kill();
                                }
                                catch { }
                            });
                        }
                    }
                    OnRoomDestroyed?.Invoke(nSlot);
                    break;
                default:
                    CServerLog.Debug("[Bridge] slot {0}: code 0x{1:X}", nSlot, nCode);
                    break;
            }
        }

        // ================= 进程管理 =================

        /// <summary>确保 slot 的 ServerAppHost 进程在跑并返回其实例（失败返回 null）。</summary>
        /// <remarks>
        ///     2026-12-31 加固：实测开局时子进程可能死在映像加载层（exit rc=5=ERROR_ACCESS_DENIED，
        ///     engine 日志一行未写——典型为杀软扫描/exe 瞬时占用的瞬态拦截）。原实现一次失败即让整个
        ///     开局链路报"无法转发"（客户端表现"服务器已达到高负载"）。现改为最多重试 3 次启动；
        ///     进程活着但 hwnd 未写出时保持原行为（返回实例，由调用方判断 BridgeHwnd）。
        /// </remarks>
        public HostInstance EnsureHost(int nSlot)
        {
            const int nMaxAttempts = 3;
            for (int nAttempt = 1; ; nAttempt++)
            {
                if (nAttempt > nMaxAttempts)
                {
                    CServerLog.Error("[Bridge] slot {0}: host launch failed {1} times in a row, giving up " +
                        "(若持续 rc=5 请检查杀软是否拦截 {2})", nSlot, nMaxAttempts, m_szExePath);
                    return null;
                }
                if (nAttempt > 1)
                    CServerLog.Warn("[Bridge] slot {0}: host launch attempt {1}/{2}", nSlot, nAttempt, nMaxAttempts);

                // 清理已退出的旧实例；活实例直接复用
                lock (m_pLock)
                {
                    HostInstance h;
                    if (m_gHosts.TryGetValue(nSlot, out h))
                    {
                        if (h.Process != null && h.Process.HasExited)
                        {
                            CServerLog.Warn("[Bridge] slot {0}: process exited rc={1}, restarting", nSlot,
                                h.Process.ExitCode);
                            m_gHosts.Remove(nSlot);
                        }
                        else
                        {
                            return h;
                        }
                    }
                }

                var nPort = CServerConfig.GetGameServerPortBase() + nSlot;
                CServerLog.Info("[Bridge] slot {0}: launching {1} port={2} mgrHwnd=0x{3:X}",
                    nSlot, m_szExePath, nPort, m_hMgrWnd.ToInt64());

                HostInstance hNew;
                lock (m_pLock)
                {
                    // 并发场景：另一线程刚拉起
                    HostInstance cur;
                    if (m_gHosts.TryGetValue(nSlot, out cur)) return cur;

                    var pStart = new ProcessStartInfo
                    {
                        FileName = m_szExePath,
                        WorkingDirectory = m_szWorkDir,
                        // GSM 五参数格式: <mgrHwnd> <port> <slot> <tokenA> <tokenB>
                        Arguments = string.Format("{0} {1} {2} 0 0", m_hMgrWnd.ToInt64(), nPort, nSlot),
                        UseShellExecute = false,
                        CreateNoWindow = false,
                        RedirectStandardOutput = false,
                        RedirectStandardError = false
                    };

                    Process p;
                    try
                    {
                        p = Process.Start(pStart);
                    }
                    catch (Exception e)
                    {
                        CServerLog.Error("[Bridge] slot {0}: launch failed: {1}", nSlot, e.Message);
                        return null;
                    }

                    hNew = new HostInstance { Slot = nSlot, Port = nPort, Process = p };
                    m_gHosts[nSlot] = hNew;
                }

                // 等待 ServerAppHost 写出桥窗口句柄文件（引擎初始化完成、0x13 已发之后）。
                // 注意必须锁外等待：SendMessageTimeoutA 与窗口线程 WndProc 持 m_pLock 存在死锁面。
                if (WaitBridgeHwnd(hNew, 30000))
                {
                    CServerLog.Info("[Bridge] slot {0}: bridge hwnd=0x{1:X} ready",
                        nSlot, hNew.BridgeHwnd.ToInt64());
                    return hNew;
                }

                if (hNew.Process == null || hNew.Process.HasExited)
                {
                    var nRc = hNew.Process != null ? hNew.Process.ExitCode : -1;
                    var szHint = nRc == 5 ? " (rc=5=ACCESS_DENIED: 进程未跑到 Main 即被杀, 多为杀软/文件占用瞬态)" : "";
                    CServerLog.Error("[Bridge] slot {0}: host process died rc={1}{2} before bridge hwnd",
                        nSlot, nRc, szHint);
                    lock (m_pLock) { m_gHosts.Remove(nSlot); }
                    continue; // 自动重试
                }

                CServerLog.Error("[Bridge] slot {0}: bridge hwnd file never appeared (process alive pid={1})",
                    nSlot, hNew.Process.Id);
                return hNew;
            }
        }

        private bool WaitBridgeHwnd(HostInstance h, int nTimeoutMs)
        {
            var szPath = Path.Combine(m_szWorkDir, string.Format("gsm_bridge_hwnd_{0}.txt", h.Port));
            var nEnd = Environment.TickCount + nTimeoutMs;
            while (Environment.TickCount < nEnd && m_bRunning)
            {
                if (h.Process != null && h.Process.HasExited)
                {
                    CServerLog.Error("[Bridge] slot {0}: process exited rc={1} while waiting for bridge hwnd",
                        h.Slot, h.Process.ExitCode);
                    return false;
                }

                try
                {
                    if (File.Exists(szPath))
                    {
                        var szText = File.ReadAllText(szPath);
                        long nHwnd = ParseIniLong(szText, "hwnd");
                        var nPid = (int) ParseIniLong(szText, "pid");
                        // 仅接受本次拉起进程写的 hwnd（陈旧文件属于上一个实例）
                        if (nHwnd != 0 && nPid == h.Process.Id)
                        {
                            h.BridgeHwnd = new IntPtr(nHwnd);
                            return true;
                        }
                    }
                }
                catch { }

                Thread.Sleep(100);
            }
            return false;
        }

        private static long ParseIniLong(string szText, string szKey)
        {
            foreach (var szLine in szText.Split('\n'))
            {
                var sz = szLine.Trim();
                var nEq = sz.IndexOf('=');
                if (nEq <= 0) continue;
                if (!string.Equals(sz.Substring(0, nEq).Trim(), szKey, StringComparison.OrdinalIgnoreCase)) continue;
                var szVal = sz.Substring(nEq + 1).Trim();
                try
                {
                    return szVal.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                        ? Convert.ToInt64(szVal.Substring(2), 16)
                        : Convert.ToInt64(szVal);
                }
                catch
                {
                    return 0;
                }
            }
            return 0;
        }

        // ================= WM_COPYDATA 转发 =================

        /// <summary>转发开房块 (dwData=5)。返回 true 表示 ServerAppHost 已接收。</summary>
        public bool ForwardRoomBlock(int nSlot, byte[] pBlock)
        {
            return SendCopyData(nSlot, DwDataRoom, pBlock);
        }

        /// <summary>转发用户块 (dwData=0xC)。</summary>
        public bool ForwardUserBlock(int nSlot, byte[] pUser)
        {
            return SendCopyData(nSlot, DwDataUser, pUser);
        }

        /// <summary>转发 AIGACHA 结果 (dwData=0x21)。</summary>
        public bool ForwardAigacha(int nSlot, byte[] pData)
        {
            return SendCopyData(nSlot, DwDataAigacha, pData);
        }

        /// <summary>
        ///     转发 3/07 DESTROY_ROOM 通知 (dwData=0x64)。载荷 { u32 slot, u16 ch, u16 room, u32 matchKey }。
        ///     slot 上最后一个房间销毁时调用；宿主 ACK(code=0x12) 后回收该 slot 进程。
        /// </summary>
        public bool ForwardDestroyRoom(int nSlot, int nChannel, int nRoom, uint nMatchKey)
        {
            var pData = new byte[12];
            WriteU32(pData, 0, (uint) nSlot);
            pData[4] = (byte) (nChannel & 0xFF);
            pData[5] = (byte) ((nChannel >> 8) & 0xFF);
            pData[6] = (byte) (nRoom & 0xFF);
            pData[7] = (byte) ((nRoom >> 8) & 0xFF);
            WriteU32(pData, 8, nMatchKey);
            return SendCopyData(nSlot, DwDataDestroyRoom, pData);
        }

        private static void WriteU32(byte[] pBuf, int nOff, uint nVal)
        {
            pBuf[nOff] = (byte) (nVal & 0xFF);
            pBuf[nOff + 1] = (byte) ((nVal >> 8) & 0xFF);
            pBuf[nOff + 2] = (byte) ((nVal >> 16) & 0xFF);
            pBuf[nOff + 3] = (byte) ((nVal >> 24) & 0xFF);
        }

        /// <summary>slot 是否有可用的桥窗口。</summary>
        public bool IsSlotReady(int nSlot)
        {
            lock (m_pLock)
            {
                HostInstance h;
                return m_gHosts.TryGetValue(nSlot, out h) && h.BridgeHwnd != IntPtr.Zero && h.Ready;
            }
        }

        /// <summary>列出所有已就绪的 slot。</summary>
        public List<int> ReadySlots()
        {
            var g = new List<int>();
            lock (m_pLock)
            {
                foreach (var h in m_gHosts.Values)
                    if (h.BridgeHwnd != IntPtr.Zero && h.Ready && h.Process != null && !h.Process.HasExited)
                        g.Add(h.Slot);
            }
            return g;
        }

        private bool SendCopyData(int nSlot, int nDwData, byte[] pData)
        {
            HostInstance h = EnsureHost(nSlot);
            if (h == null || h.BridgeHwnd == IntPtr.Zero)
            {
                CServerLog.Error("[Bridge] slot {0}: cannot forward dwData={1}, no bridge hwnd", nSlot, nDwData);
                return false;
            }

            if (!NativeMethods.IsWindow(h.BridgeHwnd))
            {
                CServerLog.Warn("[Bridge] slot {0}: bridge hwnd 0x{1:X} no longer valid", nSlot, h.BridgeHwnd.ToInt64());
                h.BridgeHwnd = IntPtr.Zero;
                h.Ready = false;
                // 进程已死时移除实例记录，下次 EnsureHost 会拉起新实例（而非复用僵尸记录）
                if (h.Process != null && h.Process.HasExited)
                {
                    lock (m_pLock) { m_gHosts.Remove(nSlot); }
                }
                return false;
            }

            var hData = Marshal.AllocHGlobal(Math.Max(pData.Length, 1));
            var pCds = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(COPYDATASTRUCT)));
            try
            {
                Marshal.Copy(pData, 0, hData, pData.Length);
                var cds = new COPYDATASTRUCT
                {
                    dwData = (IntPtr) nDwData,
                    cbData = (IntPtr) pData.Length,
                    lpData = hData
                };
                Marshal.StructureToPtr(cds, pCds, false);

                IntPtr pResult;
                // SMTO_NORMAL=0, 5 秒超时 (原版 GSM SendMessageTimeoutA 0x403132)
                var ok = SendMessageTimeoutA(h.BridgeHwnd, WM_COPYDATA, IntPtr.Zero, pCds, 0, 5000, out pResult);
                if (ok == IntPtr.Zero)
                {
                    CServerLog.Warn("[Bridge] slot {0}: WM_COPYDATA dwData={1} timed out or failed (err={2})",
                        nSlot, nDwData, Marshal.GetLastWin32Error());
                    return false;
                }

                CServerLog.Info("[Bridge] slot {0}: forwarded WM_COPYDATA dwData={1} cb={2}",
                    nSlot, nDwData, pData.Length);
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(hData);
                Marshal.FreeHGlobal(pCds);
            }
        }
    }

    internal static class NativeMethods
    {
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindow(IntPtr hWnd);
    }
}
