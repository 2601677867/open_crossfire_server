using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace ServerAppHost
{
    /// <summary>
    /// GSM 消息接收桥 —— 复刻原版 ServerApp.exe 的 WM_COPYDATA 接收面 (0x41d8c0/0x406240)
    /// 与消费序列化链 (0x405010 房间块消费线程 / 0x405a80 用户块 / 0x20、0x21 同步分支)。
    ///
    /// 协议 (对照原版反汇编):
    ///   GSM (cf_hostsrv) -> 本桥隐藏窗口: SendMessage(WM_COPYDATA=0x4A, wp, &COPYDATASTRUCT)
    ///     dwData = 5    : 0x3AFC 开房块   -> 消息码 7   (0x405210..0x4058db)
    ///     dwData = 0xC  : 0x35C  用户块   -> 消息码 0xE (0x405bd1..0x405ecb)
    ///     dwData = 0x20 : 0x4B8  块       -> 消息码 0x1A (0x406755..0x40683b)
    ///     dwData = 0x21 : 0xB4   AIGACHA  -> 消息码 0x1B (0x4065a9..0x4066d2)
    ///   处理完成后向 GSM 窗口回发: PostMessageA(hwndMgr, 0x440, (slot<<16)|code, lParam)
    ///     code = 6  : 开房块处理完成 (原版 0x4059d9, lParam=0)
    ///     code = 0xD: 用户块处理完成 (原版 0x405f87, lParam=用户块首 dword)
    ///
    /// Writer API:
    ///   g_pILTCommonServer (server.dll 全局, 原版 ServerApp 存于 [0x43a208]):
    ///     vt+0x24 CreateWriter(&outWriter)   thiscall ret 4
    ///   writer 对象 (实例 vtable, 首次创建后解析):
    ///     vt+0x04 Begin()              thiscall ret 0
    ///     vt+0x08 Free()               thiscall ret 0
    ///     vt+0x1C GetBuffer()          thiscall ret 4 (返回消息 buffer 指针)
    ///     vt+0x24 WriteBits(v, nBits)  thiscall ret 8
    ///     vt+0x28 WriteBits64(lo,hi,n) thiscall ret 0xC
    ///     vt+0x38 WriteStrA(cstr)      thiscall ret 4
    ///   发送: ILTServer vtable+0x1C(buffer)  thiscall (server.dll 0x1003D73A)
    /// </summary>
    internal static class GsmBridge
    {
        private const uint WM_COPYDATA = 0x4A;
        private const uint WM_CLOSE = 0x0010;
        private const int DwDataRoom = 5;
        private const int DwDataUser = 0xC;
        private const int DwDataBlock20 = 0x20;
        private const int DwDataBlock21 = 0x21;
        /// <summary>cf_hostsrv 扩展：3/07 DESTROY_ROOM 通知。载荷 { u32 slot, u16 ch, u16 room, u32 matchKey }。</summary>
        private const int DwDataDestroyRoom = 0x64;

        private class MsgEntry
        {
            public int DwData;
            public byte[] Payload;
            /// <summary>true = GSM 控制消息 0x440（WpVal = 原 wParam），false = WM_COPYDATA 块。</summary>
            public bool IsCtrl440;
            public int WpVal;
            public int LpVal;
        }

        private static readonly ConcurrentQueue<MsgEntry> s_queue = new ConcurrentQueue<MsgEntry>();
        private static IntPtr s_hwnd = IntPtr.Zero;
        private static Thread s_windowThread;
        private static volatile bool s_running = false;
        private static IntPtr s_hwndMgr = IntPtr.Zero;
        private static int s_slot = 0;
        private static int s_port = 0;
        private static string s_dllDir = null;

        // ---- 委托 ----
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate IntPtr CreateWriterDelegate(IntPtr self, IntPtr outWriter);

        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate void VoidSlotDelegate(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate IntPtr GetBufferDelegate(IntPtr self);

        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate void WriteBitsDelegate(IntPtr self, int value, int nBits);

        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate void WriteBits64Delegate(IntPtr self, int lo, int hi, int nBits);

        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate void WriteStrDelegate(IntPtr self, IntPtr str);

        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate int SendToEngineDelegate(IntPtr self, IntPtr buffer);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int BindInterfaceDelegate(IntPtr api, string name, IntPtr version);

        // CServerMgr::DoStartWorld(this, worldName, flag, time) — server.dll RVA 0x47246, thiscall
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate int DoStartWorldDelegate(IntPtr self, string worldName, IntPtr flag, IntPtr time);

        // CServerMgr::GetFileList(this, dir) — vt+0x2C; FreeFileList — vt+0x30
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate IntPtr GetFileListDelegate(IntPtr self, string dir);
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate void FreeListDelegate(IntPtr head);

        // ServerInterface::AddResources(const char** pResources, uint32 nResources) — vt+0x20
        // server.dll 0x1003D79C: 引擎就绪屏障 → [0x100DD968] 检查 → pop ebp → jmp 0x10044015
        // 注意: stub 忽略 this（ecx），真实约定 = stdcall 两参 (pResources, nResources)。
        //   (nResources=0 → 错误 0x39; 注册失败 → 错误 0x1B + push pResources[0])
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int AddResourcesDelegate(IntPtr pResourcesArray, IntPtr nResources);

        // ServerInterface::LoadBinaries() — vt+0x28 (0x1003D7F1, 无参 stdcall)
        // 屏障 → call 0x10042D75(0,1,1)：真正打开 AddResources 挂链的 rez 并注册进 CRezMgr 档案链。
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int LoadBinariesDelegate();

        // server.dll 0x1003CEE1 thiscall(this=[0x100DD950], worldName, 0, 0)
        // 遍历 AddResources 挂的 rez 链逐包查文件，只读无副作用——完美的世界名探针。
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate int WorldExistsDelegate(IntPtr self, string worldName, IntPtr a, IntPtr b);

        // Object.dll 0x100E6D50 cdecl 无参：CreateGame 内取当前关卡对象（edi），
        // StartGame 从 [关卡+0x24] 取世界名。返回 0 = CreateGame 必败。
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr GetLevelDelegate();

        // ILTServer vt+0x3C (thiscall 1 参)：引擎状态查询。0x440 case1 里调用，
        // 返回值低 16 位回传给 GSM（0x440 回报 code=2 的 lParam 低半）。运行时语义待观察，
        // 疑似 GetServerState/IsGameRunning 类（0 = 空闲/未就绪）。
        [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
        private delegate int QueryStateDelegate(IntPtr self);

        // g_pILTCommonServer 的 vt+0x24 (CreateWriter)
        private static CreateWriterDelegate s_fnCreateWriter;
        private static IntPtr s_iltCommon = IntPtr.Zero;

        // writer 实例 vtable 槽 (首次 CreateWriter 成功后解析)
        private static VoidSlotDelegate s_fnBegin;
        private static VoidSlotDelegate s_fnFree;
        private static GetBufferDelegate s_fnGetBuffer;
        private static WriteBitsDelegate s_fnWriteBits;
        private static WriteBits64Delegate s_fnWriteBits64;
        private static WriteStrDelegate s_fnWriteStr;
        private static bool s_writerSlotsResolved = false;

        // ILTServer vt+0x1C (发送)
        private static SendToEngineDelegate s_fnSendToEngine;

        // shell 对象与其 vt+0x20 (CreateGame, 无参 thiscall)
        private static IntPtr s_shell;
        private static VoidSlotDelegate s_fnShellCreateGame;

        // server.dll RVA 0x1DE3F: BindInterface(dest, size, name) cdecl
        // 把 "ILTServer.Default" (0x194 字节接口, 对象=server.dll 0x100DD718) 绑定到引擎服务容器。
        // CRT 注册时 [0x100DC880]=0 绑定被跳过，导致 [0x100DD718+0x188] 函数指针为 0，
        // Object.dll CreateGame 调 [obj+0x188] AV。StartModules 后手动补绑。
        private static BindInterfaceDelegate s_fnBindInterface;
        private static DoStartWorldDelegate s_fnDoStartWorld;
        private static GetFileListDelegate s_fnGetFileList;
        private static AddResourcesDelegate s_fnAddResources;
        private static LoadBinariesDelegate s_fnLoadBinaries;
        private static bool s_worldLoaded = false;
        private static bool s_rezRegistered = false;
        private static WorldExistsDelegate s_fnWorldExists;
        private static GetLevelDelegate s_fnGetLevel;
        private static QueryStateDelegate s_fnQueryState;

        // ---- Win32 ----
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

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        private static extern bool PostMessageA(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);

        [DllImport("user32.dll")]
        private static extern void PostQuitMessage(int nExitCode);

        [DllImport("kernel32.dll")]
        private static extern IntPtr AddVectoredExceptionHandler(uint first, IntPtr handler);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern IntPtr GetModuleHandleA(string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtect(IntPtr lpAddress, UIntPtr dwSize, uint flNewProtect, out uint lpflOldProtect);

        /// <summary>在 server.dll 的指定 RVA 处写入字节（自动改页权限并在完成后恢复）。</summary>
        private static bool PatchServerBytes(long rva, byte[] patch, string tag)
        {
            long addr = s_serverBase + rva;
            uint oldProt;
            if (!VirtualProtect(new IntPtr(addr), (UIntPtr) patch.Length, 0x40, out oldProt))
            {
                EngineBridge.Log(string.Format("[PATCH] {0} VirtualProtect 失败 err={1}", tag, Marshal.GetLastWin32Error()));
                return false;
            }
            Marshal.Copy(patch, 0, new IntPtr(addr), patch.Length);
            uint tmp;
            VirtualProtect(new IntPtr(addr), (UIntPtr) patch.Length, oldProt, out tmp);
            EngineBridge.Log(string.Format("[PATCH] {0} @server+0x{1:X} 已写入 {2}", tag, rva, BitConverter.ToString(patch)));
            return true;
        }

        /// <summary>
        /// 放宽 CUDPDriver type2 握手会话密钥校验（1.0 客户端 JoinSession 发送自己的 16 字节
        /// 会话密钥，而引擎 driver+0x158 构造时清零且 SetSessionKey 无调用者，只接受全 0 key）。
        /// 0x1005031c 0F 85 8F000000(jne) -> E9 90000000 90 (jmp)；
        /// 0x1005055a 75 63(jne) -> EB 63 (jmp)。
        /// </summary>
        private static void PatchUdpSessionKeyCheck()
        {
            try
            {
                PatchServerBytes(0x5031C, new byte[] { 0xE9, 0x90, 0x00, 0x00, 0x00, 0x90 }, "UDP type2 key check A");
                PatchServerBytes(0x5055A, new byte[] { 0xEB, 0x63 }, "UDP type2 key check B");
            }
            catch (Exception ex) { EngineBridge.Log("[PATCH] sessionKey 校验放宽失败: " + ex.Message); }
        }

        // ---- 向量化异常处理（取证 AV 的精确地址） ----
        [StructLayout(LayoutKind.Sequential)]
        private struct EXCEPTION_POINTERS { public IntPtr ExceptionRecord; public IntPtr ContextRecord; }

        private delegate int VectoredHandlerDelegate(ref EXCEPTION_POINTERS ep);
        private static readonly VectoredHandlerDelegate s_vehProc = VectoredHandlerProc;
        private static IntPtr s_vehHandle;
        private static int s_vehAvCount;
        // 最近一次 AV 的寄存器快照（供托管 catch 拦截后做对象诊断）
        private static uint s_avEax, s_avEbx, s_avEcx, s_avEdx, s_avEsi, s_avEdi, s_avEbp, s_avEsp;
        private static long s_avAddr;
        private static bool s_avValid;
        private static long s_serverBase, s_objectBase;

        private static int VectoredHandlerProc(ref EXCEPTION_POINTERS ep)
        {
            try
            {
                int code = Marshal.ReadInt32(ep.ExceptionRecord, 0);
                if (code == unchecked((int)0xC0000005) && s_vehAvCount < 8)
                {
                    s_vehAvCount++;
                    IntPtr addr = Marshal.ReadIntPtr(ep.ExceptionRecord, 12);
                    int rw = Marshal.ReadInt32(ep.ExceptionRecord, 20);
                    IntPtr target = Marshal.ReadIntPtr(ep.ExceptionRecord, 24);
                    // x86 CONTEXT: ... SegDs=0x98, Edi=0x9C, Esi=0xA0, Ebx=0xA4, Edx=0xA8, Ecx=0xAC, Eax=0xB0, Ebp=0xB4, Eip=0xB8, Esp=0xC4
                    IntPtr ctx = ep.ContextRecord;
                    uint edi = (uint)Marshal.ReadInt32(ctx, 0x9C);
                    uint esi = (uint)Marshal.ReadInt32(ctx, 0xA0);
                    uint ebx = (uint)Marshal.ReadInt32(ctx, 0xA4);
                    uint ecx = (uint)Marshal.ReadInt32(ctx, 0xAC);
                    uint eax = (uint)Marshal.ReadInt32(ctx, 0xB0);
                    uint ebp = (uint)Marshal.ReadInt32(ctx, 0xB4);
                    uint esp = (uint)Marshal.ReadInt32(ctx, 0xC4);
                    uint edx = (uint)Marshal.ReadInt32(ctx, 0xA8);
                    // 保存快照供托管 catch 诊断
                    s_avEax = eax; s_avEbx = ebx; s_avEcx = ecx; s_avEdx = edx;
                    s_avEsi = esi; s_avEdi = edi; s_avEbp = ebp; s_avEsp = esp;
                    s_avAddr = addr.ToInt64(); s_avValid = true;
                    EngineBridge.Log(string.Format(
                        "[VEH] AV #{0}: at=0x{1:X} ({2}), access={3}, target=0x{4:X}{5}",
                        s_vehAvCount, addr.ToInt64(), ModuleOffsetOf(addr.ToInt64()),
                        rw == 0 ? "READ" : rw == 1 ? "WRITE" : rw.ToString(),
                        target.ToInt64(),
                        target.ToInt64() != 0 ? " (" + ModuleOffsetOf(target.ToInt64()) + ")" : ""));
                    string regInfo = string.Format(
                        "eax=0x{0:X8} ebx=0x{1:X8} ecx=0x{2:X8} edx=0x{3:X8} esi=0x{4:X8} edi=0x{5:X8} ebp=0x{6:X8} esp=0x{7:X8}",
                        eax, ebx, ecx, (uint)Marshal.ReadInt32(ctx, 0xA8), esi, edi, ebp, esp);
                    EngineBridge.Log("[VEH]   ctx: " + regInfo);
                    if (ecx > 0x10000 && ecx < 0x7FFF0000)
                    {
                        try
                        {
                            uint vt = (uint)Marshal.ReadInt32(new IntPtr(ecx));
                            uint f08 = (uint)Marshal.ReadInt32(new IntPtr(ecx + 0xF08));
                            EngineBridge.Log(string.Format(
                                "[VEH]   [ecx]: vt=0x{0:X} ({1}), [ecx+0xF08]=0x{2:X}",
                                vt, ModuleOffsetOf(vt), f08));
                        }
                        catch { }
                    }
                    // 栈上 [esp+0x20]（崩溃现场帧）
                    try
                    {
                        uint slot20 = (uint)Marshal.ReadInt32(new IntPtr(esp + 0x20));
                        uint slot24 = (uint)Marshal.ReadInt32(new IntPtr(esp + 0x24));
                        uint slot2c = (uint)Marshal.ReadInt32(new IntPtr(esp + 0x2C));
                        EngineBridge.Log(string.Format(
                            "[VEH]   [esp+0x20]=0x{0:X}, [esp+0x24]=0x{1:X}, [esp+0x2C]=0x{2:X}",
                            slot20, slot24, slot2c));
                        // 栈回溯：从 esp 向上找前几个像返回地址的值（落在 server/Object 代码段内）
                        var sb = new System.Text.StringBuilder("[VEH]   stack:");
                        for (int i = 0; i < 48 && sb.Length < 1800; i++)
                        {
                            uint v = (uint)Marshal.ReadInt32(new IntPtr(esp + i * 4));
                            string m = ModuleOffsetOf(v);
                            if (m.StartsWith("server.dll") || m.StartsWith("Object.dll"))
                                sb.AppendFormat(" esp+{0:X}=({1})", i * 4, m);
                        }
                        EngineBridge.Log(sb.ToString());
                    }
                    catch { }
                }
            }
            catch { }
            return 0; // EXCEPTION_CONTINUE_SEARCH
        }

        /// <summary>
        /// AV 后关卡对象诊断：CreateGame(Object.dll 0x1002A3F0) 里 StartGame(edi, &req) 返回 0
        /// → mov [eax+0x3AFC] AV。edi = 0x100E6D50 返回的关卡对象候选。
        /// 失败两环：0x1003ACFC([关卡+0x24]) 打开世界失败 / game->vt+0xC(&req) 返回 0。
        /// </summary>
        private static void DumpLastAvLevelObjects(string tag)
        {
            if (!s_avValid)
            {
                EngineBridge.Log("[GsmBridge] " + tag + ": 无 AV 快照");
                return;
            }
            s_avValid = false;
            EngineBridge.Log(string.Format(
                "[GsmBridge] {0}: AV快照 eax=0x{1:X8} ebx=0x{2:X8} ecx=0x{3:X8} edx=0x{4:X8} esi=0x{5:X8} edi=0x{6:X8} esp=0x{7:X8}",
                tag, s_avEax, s_avEbx, s_avEcx, s_avEdx, s_avEsi, s_avEdi, s_avEsp));
            // 1) edi = 关卡对象候选：dump vt 与 [edi+0x24]（StartGame push 的世界名）
            if (s_avEdi > 0x10000 && s_avEdi < 0x7FFF0000)
            {
                try
                {
                    long ediVt = Marshal.ReadIntPtr(new IntPtr(s_avEdi)).ToInt64();
                    EngineBridge.Log(string.Format(
                        "[GsmBridge] 关卡候选 edi=0x{0:X}: vt=0x{1:X} ({2})",
                        s_avEdi, ediVt, ModuleOffsetOf(ediVt)));
                    long entry = Marshal.ReadIntPtr(new IntPtr(s_avEdi + 0x24)).ToInt64();
                    if (entry > 0x10000 && entry < 0x7FFF0000)
                    {
                        // 条目结构：[+0] 可能是文件名字符串指针，[+8] 是标志 DWORD（StartGame 检查 &0x20）
                        long flag8 = Marshal.ReadIntPtr(new IntPtr(entry + 8)).ToInt64();
                        string nm = "";
                        long nameStrPtr = Marshal.ReadIntPtr(new IntPtr(entry)).ToInt64();
                        if (nameStrPtr > 0x10000 && nameStrPtr < 0x7FFF0000)
                            nm = Marshal.PtrToStringAnsi(new IntPtr(nameStrPtr)) ?? "";
                        byte[] head = new byte[0x20];
                        Marshal.Copy(new IntPtr(entry), head, 0, 0x20);
                        EngineBridge.Log(string.Format(
                            "[GsmBridge]   [edi+0x24]=条目0x{0:X}: [+0]=\"{1}\", [+8]标志=0x{2:X} (&0x20={3})",
                            entry, nm, flag8, (flag8 & 0x20)));
                        EngineBridge.Log("[GsmBridge]   条目前0x20=" + BitConverter.ToString(head).Replace("-", " "));
                        // StartGame 链：pool = [entry + [core+0x64C]*4 + 0x24]，game 从 pool+0x18 free 链取
                        long coreP = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD968)).ToInt64();
                        long idx = coreP > 0x10000 ? Marshal.ReadIntPtr(new IntPtr(coreP + 0x64C)).ToInt64() : -1;
                        for (int t = 0; t < 4; t++)
                        {
                            long pool = Marshal.ReadIntPtr(new IntPtr(entry + 0x24 + t * 4)).ToInt64();
                            string extra = "";
                            if (pool > 0x10000 && pool < 0x7FFF0000)
                            {
                                long freeHead = Marshal.ReadIntPtr(new IntPtr(pool + 0x18)).ToInt64();
                                extra = string.Format(" [pool+0x18]free=0x{0:X}", freeHead);
                            }
                            EngineBridge.Log(string.Format(
                                "[GsmBridge]   条目[+0x24+{0}*4]=池0x{1:X}{2}{3}",
                                t, pool, extra, t == idx ? "  ←当前idx" : ""));
                        }
                    }
                    // dump edi 对象前 0x40 字节
                    byte[] obj = new byte[0x40];
                    Marshal.Copy(new IntPtr(s_avEdi), obj, 0, 0x40);
                    EngineBridge.Log("[GsmBridge]   edi前0x40=" + BitConverter.ToString(obj).Replace("-", " "));
                }
                catch (Exception ex) { EngineBridge.Log("[GsmBridge]   edi 读取异常: " + ex.Message); }
            }
            // 2) esi 候选（上轮=0x06C585B0，疑似 shell/mgr 动态实例）
            if (s_avEsi > 0x10000 && s_avEsi < 0x7FFF0000)
            {
                try
                {
                    long esiVt = Marshal.ReadIntPtr(new IntPtr(s_avEsi)).ToInt64();
                    EngineBridge.Log(string.Format("[GsmBridge] esi=0x{0:X}: vt=0x{1:X} ({2})",
                        s_avEsi, esiVt, ModuleOffsetOf(esiVt)));
                }
                catch { }
            }
            // 3) 引擎全局状态：关卡计数 / core 世界索引
            try
            {
                if (s_objectBase != 0)
                {
                    long lvCount = Marshal.ReadIntPtr(new IntPtr(s_objectBase + 0x1CC6FC)).ToInt64();
                    EngineBridge.Log("[GsmBridge] 关卡计数 [0x101CC6FC]=" + lvCount);
                }
                if (s_serverBase != 0)
                {
                    long core = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD968)).ToInt64();
                    if (core > 0x10000)
                    {
                        long idx = Marshal.ReadIntPtr(new IntPtr(core + 0x64C)).ToInt64();
                        EngineBridge.Log(string.Format("[GsmBridge] core=0x{0:X}, 世界索引 [core+0x64C]={1}", core, idx));
                    }
                }
            }
            catch { }
        }

        private static string ModuleOffsetOf(long addr)
        {
            if (s_serverBase != 0 && addr >= s_serverBase && addr < s_serverBase + 0x800000)
                return "server.dll+0x" + (addr - s_serverBase).ToString("X");
            if (s_objectBase != 0 && addr >= s_objectBase && addr < s_objectBase + 0x800000)
                return "Object.dll+0x" + (addr - s_objectBase).ToString("X");
            // 全模块扫描
            if (s_modList == null) s_modList = EnumModules();
            for (int i = 0; i < s_modList.Length; i += 2)
            {
                long b = s_modList[i], e = s_modList[i + 1];
                if (addr >= b && addr < e)
                    return s_modNames[i / 2] + "+0x" + (addr - b).ToString("X");
            }
            return "堆/未映射";
        }

        private static long[] s_modList;
        private static string[] s_modNames;

        [DllImport("kernel32.dll")]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern bool Module32First(IntPtr snap, ref MODULEENTRY32 me);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)]
        private static extern bool Module32Next(IntPtr snap, ref MODULEENTRY32 me);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        private struct MODULEENTRY32
        {
            public uint dwSize;
            public uint th32ModuleID;
            public uint th32ProcessID;
            public uint GlblcntUsage;
            public uint ProccntUsage;
            public IntPtr modBaseAddr;
            public uint modBaseSize;
            public IntPtr hModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szModule;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExePath;
        }

        private static long[] EnumModules()
        {
            var bases = new List<long>(); var ends = new List<long>(); var names = new List<string>();
            try
            {
                IntPtr snap = CreateToolhelp32Snapshot(0x8 | 0x1, 0); // TH32CS_SNAPMODULE
                if (snap != IntPtr.Zero && snap != new IntPtr(-1))
                {
                    MODULEENTRY32 me = new MODULEENTRY32();
                    me.dwSize = (uint)Marshal.SizeOf(typeof(MODULEENTRY32));
                    if (Module32First(snap, ref me))
                    {
                        do
                        {
                            long b = me.modBaseAddr.ToInt64();
                            bases.Add(b); ends.Add(b + me.modBaseSize); names.Add(me.szModule);
                        } while (Module32Next(snap, ref me));
                    }
                    // 合并
                    long[] arr = new long[bases.Count * 2];
                    for (int i = 0; i < bases.Count; i++) { arr[i * 2] = bases[i]; arr[i * 2 + 1] = ends[i]; }
                    s_modNames = names.ToArray();
                    return arr;
                }
            }
            catch { }
            s_modNames = new string[0];
            return new long[0];
        }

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

        private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp);
        private static readonly WndProcDelegate s_wndProc = WndProcThunk;

        // ================= 生命周期 =================

        /// <summary>启动桥：创建隐藏窗口线程与消费线程，并把窗口句柄写给 cf_hostsrv。</summary>
        internal static bool Start(IntPtr hwndMgr, int slot, int port, string dllDir)
        {
            if (s_running) return true;
            s_hwndMgr = hwndMgr;
            s_slot = slot;
            s_port = port;
            s_dllDir = dllDir;

            // 清掉可能残留的旧 hwnd 文件（上次运行的死窗口会误导 cf_hostsrv）
            TryDeleteHwndFile();

            // AV 取证：缓存模块基址并安装向量化异常处理器
            try
            {
                IntPtr srv = EngineBridge.ServerDllModule;
                s_serverBase = srv != IntPtr.Zero ? srv.ToInt64() : GetModuleHandleA("server.dll").ToInt64();
                s_objectBase = GetModuleHandleA("Object.dll").ToInt64();
                s_vehHandle = AddVectoredExceptionHandler(1, Marshal.GetFunctionPointerForDelegate(s_vehProc));
                EngineBridge.Log(string.Format("[VEH] 已安装: server.dll=0x{0:X}, Object.dll=0x{1:X}", s_serverBase, s_objectBase));
            }
            catch (Exception ex) { EngineBridge.Log("[VEH] 安装失败: " + ex.Message); }

            // CUDPDriver 调试级别 [server.dll+0xDC2E0]（0=关 1=常规 2=详细）。
            // 打开后引擎会把 UDP 层日志写进 [Engine] 通道：
            //   "UDP: Received conn request from a.b.c.d:port, sending response"（收到客户端 type2 握手）
            //   "UDP: Dropping packet ..." / "Resent frame ..."（已连接帧收发）
            // 真实客户端卡"和主机的连接延迟了"时，凭此判断是没发包、握手被拒还是连上后超时。
            try
            {
                Marshal.WriteInt32(new IntPtr(s_serverBase + 0xDC2E0), 1);
                EngineBridge.Log("[GsmBridge] UDP 日志级别 [server+0xDC2E0] = 1 已开启");
            }
            catch (Exception ex) { EngineBridge.Log("[GsmBridge] 开启 UDP 日志失败: " + ex.Message); }

            // 真实 1.0 客户端 JoinSession 带的 16 字节会话密钥与服务端 driver+0x158（恒 0）不一致时，
            // 引擎会回 type3 accepted=0 静默拒绝，客户端重试到超时（"和主机的连接延迟了"）。放宽这个比较。
            PatchUdpSessionKeyCheck();

            EngineBridge.Log("[GsmBridge] Start: 解析 writer/sender API...");
            try
            {
                if (!ResolveCreateWriterAndSend())
                {
                    EngineBridge.Log("[GsmBridge] writer/sender API 解析失败，桥未启动（开房/进人链路不可用）");
                    return false;
                }
            }
            catch (Exception ex)
            {
                EngineBridge.Log("[GsmBridge] ResolveCreateWriterAndSend 异常: " + ex);
                return false;
            }

            s_running = true;
            EngineBridge.Log("[GsmBridge] Start: 启动窗口线程...");
            s_windowThread = new Thread(WindowThreadProc);
            s_windowThread.IsBackground = true;
            s_windowThread.SetApartmentState(ApartmentState.STA);
            s_windowThread.Name = "GsmBridgeWindow";
            s_windowThread.Start();

            for (int i = 0; i < 200 && s_hwnd == IntPtr.Zero; i++) Thread.Sleep(10);
            if (s_hwnd == IntPtr.Zero)
            {
                EngineBridge.Log("[GsmBridge] 隐藏窗口创建失败");
                s_running = false;
                return false;
            }

            // 队列由 ServerUpdate 线程每帧泵出（GsmBridge.PumpQueue）—— 与原版一致：
            // 原版消费线程等待 ServerApp 对象事件（0x4050ae WaitForSingleObject [this+0x88]）
            // 与引擎更新串行化；引擎的 writer/ILTServer 调用不允许与 Update 并发。
            WriteHwndFile();
            EngineBridge.Log(string.Format("[GsmBridge] 已启动: hwnd=0x{0:X}, slot={1}, port={2}", s_hwnd.ToInt64(), s_slot, s_port));
            return true;
        }

        internal static void Stop()
        {
            if (!s_running) return;
            s_running = false;
            if (s_hwnd != IntPtr.Zero)
            {
                PostMessageA(s_hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            if (s_windowThread != null && s_windowThread.IsAlive) s_windowThread.Join(1500);
            TryDeleteHwndFile();
            s_hwnd = IntPtr.Zero;
            EngineBridge.Log("[GsmBridge] 已停止");
        }

        private static string HwndFilePath()
        {
            // 按端口区分：多个 slot 的 ServerAppHost 实例各写各的文件，cf_hostsrv 按端口读取。
            return Path.Combine(s_dllDir ?? Environment.CurrentDirectory,
                string.Format("gsm_bridge_hwnd_{0}.txt", s_port));
        }

        private static void WriteHwndFile()
        {
            try
            {
                File.WriteAllText(HwndFilePath(),
                    string.Format("hwnd=0x{0:X}\r\nslot={1}\r\nport={2}\r\npid={3}\r\n",
                        s_hwnd.ToInt64(), s_slot, s_port, ProcessId),
                    new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                EngineBridge.Log("[GsmBridge] 写 hwnd 文件失败: " + ex.Message);
            }
        }

        private static void TryDeleteHwndFile()
        {
            try { File.Delete(HwndFilePath()); } catch { }
        }

        private static int ProcessId
        {
            get { return Process.GetCurrentProcess().Id; }
        }

        // ================= API 解析 =================

        /// <summary>
        /// g_pILTCommonServer 位于 server.dll 模块内全局，两个候选 RVA：0xD7D9C / 0xDD668。
        /// 校验：读出的指针非零、其 vtable 指针落在 server.dll 模块内即采用。
        /// </summary>
        private static bool ResolveCreateWriterAndSend()
        {
            IntPtr mod = EngineBridge.ServerDllModule;
            if (mod == IntPtr.Zero || EngineBridge.ILTServerPtr == IntPtr.Zero) return false;

            long modBase = mod.ToInt64();
            long vtILT = Marshal.ReadIntPtr(EngineBridge.ILTServerPtr).ToInt64();
            long modEnd = modBase + 0x4000000; // 宽松窗口
            if (vtILT < modBase || vtILT > modEnd)
            {
                modBase = vtILT - 0x2000000;
                modEnd = vtILT + 0x2000000;
            }

            // 上一轮实测: g_pILTCommonServer = 0x100D7D9C = 基址 0x10000000 + RVA 0xD7D9C，
            // 对象本体在 .data 内，其首 4 字节即 vtable (0x100BCB98)。
            // 候选 1: RVA 0xD7D9C —— 对象本体 (非指针)
            // 候选 2: RVA 0xDD668 —— 存指针的全局 (值 = 对象地址)
            long objVa = modBase + 0xD7D9C;
            IntPtr vt = Marshal.ReadIntPtr(new IntPtr(objVa));
            long v = vt.ToInt64();
            EngineBridge.Log(string.Format("[GsmBridge] 对象@RVA 0xD7D9C=0x{0:X}, vtable=0x{1:X} (modBase=0x{2:X})", objVa, v, modBase));
            if (v >= modBase && v <= modEnd)
            {
                s_iltCommon = new IntPtr(objVa);
            }
            else
            {
                IntPtr p = Marshal.ReadIntPtr(new IntPtr(modBase + 0xDD668));
                if (p != IntPtr.Zero)
                {
                    vt = Marshal.ReadIntPtr(p);
                    v = vt.ToInt64();
                    EngineBridge.Log(string.Format("[GsmBridge] 指针@RVA 0xDD668=0x{0:X}, vtable=0x{1:X}", p.ToInt64(), v));
                    if (v >= modBase && v <= modEnd)
                        s_iltCommon = p;
                }
            }

            if (s_iltCommon != IntPtr.Zero)
            {
                s_fnCreateWriter = (CreateWriterDelegate)Marshal.GetDelegateForFunctionPointer(
                    Marshal.ReadIntPtr(new IntPtr(v + 0x24)), typeof(CreateWriterDelegate));

                s_fnSendToEngine = (SendToEngineDelegate)Marshal.GetDelegateForFunctionPointer(
                    Marshal.ReadIntPtr(new IntPtr(vtILT + 0x1C)), typeof(SendToEngineDelegate));

                // shell 接口指针: server.dll RVA 0xDD5D8 (ILTServer+0x1C 转发即用它)
                // shell 对象 vtable (Object.dll 0x1017D114) vt+0x20 = 无参 thiscall CreateGame:
                //   销毁旧 [shell+0xF08] -> [0x101c8554]->vt+0x188(关卡) 创建房间参数对象 -> [shell+0xF08]=新对象
                // 房间块(码7)/用户块(码0xE) handler 均直接读 [shell+0xF08], 未创建则 AV at Object.dll+0x2DE26/0x2EE9C。
                s_fnBindInterface = (BindInterfaceDelegate)Marshal.GetDelegateForFunctionPointer(
                    new IntPtr(modBase + 0x1DE3F), typeof(BindInterfaceDelegate));

                IntPtr shell = Marshal.ReadIntPtr(new IntPtr(modBase + 0xDD5D8));
                if (shell != IntPtr.Zero)
                {
                    IntPtr shellVt = Marshal.ReadIntPtr(shell);
                    s_shell = shell;
                    s_fnShellCreateGame = (VoidSlotDelegate)Marshal.GetDelegateForFunctionPointer(
                        Marshal.ReadIntPtr(new IntPtr(shellVt.ToInt64() + 0x20)), typeof(VoidSlotDelegate));
                    EngineBridge.Log(string.Format(
                        "[GsmBridge] shell=0x{0:X}, vtable=0x{1:X}, vt+0x20(CreateGame)=0x{2:X}",
                        shell.ToInt64(), shellVt.ToInt64(),
                        Marshal.ReadIntPtr(new IntPtr(shellVt.ToInt64() + 0x20)).ToInt64()));
                }
                else
                {
                    EngineBridge.Log("[GsmBridge] shell 指针@RVA 0xDD5D8 为零（StartModules 后应非零），CreateGame 不可用");
                }

                // 补注册 "ILTServer.Default" 接口实现（CRT 注册可能被时序跳过）
                // AddAPI(IBase* api, const char* name, int version)，cdecl
                try
                {
                    IntPtr obj = new IntPtr(modBase + 0xDD718);
                    IntPtr before = Marshal.ReadIntPtr(new IntPtr(obj.ToInt64() + 0x188));
                    int brc = s_fnBindInterface(obj, "ILTServer.Default", new IntPtr(0x194));
                    IntPtr after = Marshal.ReadIntPtr(new IntPtr(obj.ToInt64() + 0x188));
                    EngineBridge.Log(string.Format(
                        "[GsmBridge] AddAPI(ILTServer.Default): rc={0}, [obj+0x188]: 0x{1:X} -> 0x{2:X}",
                        brc, before.ToInt64(), after.ToInt64()));
                }
                catch (Exception exb)
                {
                    EngineBridge.Log("[GsmBridge] AddAPI 异常: " + exb.Message);
                }

                // 补世界加载：CServerMgr::DoStartWorld(this, worldName, flag, time) @ RVA 0x47246
                // this = pServerMgr = CreateServer 输出对象（RVA 0xD539C，vtable 0x100B9098）
                // StartWorld(vt+0x38) 内部: DoStartWorld(this, &req->WorldName, 3, time)
                // 世界名不带 .dat 会自动补 "%s.dat"（0x1004741E）。
                try
                {
                    s_fnDoStartWorld = (DoStartWorldDelegate)Marshal.GetDelegateForFunctionPointer(
                        new IntPtr(modBase + 0x47246), typeof(DoStartWorldDelegate));
                    // vt+0x20 = AddResources(const char**, uint32) @ 0x1003D79C
                    IntPtr pMgrVt = Marshal.ReadIntPtr(new IntPtr(modBase + 0xD539C));
                    s_fnAddResources = (AddResourcesDelegate)Marshal.GetDelegateForFunctionPointer(
                        Marshal.ReadIntPtr(new IntPtr(pMgrVt.ToInt64() + 0x20)), typeof(AddResourcesDelegate));
                    s_fnLoadBinaries = (LoadBinariesDelegate)Marshal.GetDelegateForFunctionPointer(
                        Marshal.ReadIntPtr(new IntPtr(pMgrVt.ToInt64() + 0x28)), typeof(LoadBinariesDelegate));
                    s_fnWorldExists = (WorldExistsDelegate)Marshal.GetDelegateForFunctionPointer(
                        new IntPtr(modBase + 0x3CEE1), typeof(WorldExistsDelegate));
                    if (s_objectBase != 0)
                    {
                        s_fnGetLevel = (GetLevelDelegate)Marshal.GetDelegateForFunctionPointer(
                            new IntPtr(s_objectBase + 0xE6D50), typeof(GetLevelDelegate));
                    }
                    // ILTServer vt+0x3C 状态查询（0x440 case1 转录用，运行时解析）
                    try
                    {
                        IntPtr pILT = EngineBridge.ILTServerPtr;
                        if (pILT != IntPtr.Zero)
                        {
                            long vtILTq = Marshal.ReadIntPtr(pILT).ToInt64();
                            s_fnQueryState = (QueryStateDelegate)Marshal.GetDelegateForFunctionPointer(
                                Marshal.ReadIntPtr(new IntPtr(vtILTq + 0x3C)), typeof(QueryStateDelegate));
                        }
                    }
                    catch (Exception exq)
                    {
                        EngineBridge.Log("[GsmBridge] QueryState(vt+0x3C) 解析失败: " + exq.Message);
                    }
                }
                catch (Exception exs)
                {
                    EngineBridge.Log("[GsmBridge] DoStartWorld 解析失败: " + exs.Message);
                }

                EngineBridge.Log(string.Format(
                    "[GsmBridge] API 已解析: gILTCommon=0x{0:X}, vtable=0x{1:X}, ILTServer+0x1C=0x{2:X}",
                    s_iltCommon.ToInt64(), v, Marshal.ReadIntPtr(new IntPtr(vtILT + 0x1C)).ToInt64()));
                return true;
            }
            EngineBridge.Log("[GsmBridge] server.dll 内未找到有效 g_pILTCommonServer (尝试 RVA 0xD7D9C/0xDD668)");
            return false;
        }

        /// <summary>
        /// 确保 shell+0xF08（房间参数对象）已创建。房间块（码 7）与用户块（码 0xE）的
        /// 引擎 handler 均直接解引用 [shell+0xF08]，未创建时 AV（Object.dll+0x2DE26/0x2EE9C）。
        /// shell vt+0x20 = CreateGame（无参 thiscall，幂等：先销毁旧对象再创建）。
        /// </summary>
        [System.Runtime.ExceptionServices.HandleProcessCorruptedStateExceptions]
        [System.Security.SecurityCritical]
        private static void EnsureGameCreated(string tag)
        {
            if (s_shell == IntPtr.Zero || s_fnShellCreateGame == null) return;
            try
            {
                IntPtr cur = Marshal.ReadIntPtr(new IntPtr(s_shell.ToInt64() + 0xF08));
                if (cur != IntPtr.Zero) return; // 已存在，无需重建

                // 世界加载（CreateGame 前置条件）：CreateGame → StartGame 依赖关卡计数>0，
                // 无世界时 0x100e6d50 返回垃圾值 → StartGame 失败 → [0+0x3AFC] AV。
                // 世界名 TRANSPORTSHIP 来自 rez 包内 TRANSPORTSHIP.DAT（RF022.REZ），
                // 不带后缀，server.dll 内部 "%s.dat"（0x1004741E）自动补齐。
                if (!s_worldLoaded && s_fnDoStartWorld != null)
                {
                    try
                    {
                        // 真 CServerMgr 实例 = [0x100DD968]（引擎启动时创建、0x1003DCBA 写入）。
                        // 0xD539C 只是 ILTServer 转发接口（其 stub 多数忽略 this 走全局），
                        // 之前把静态接口当 this 传，导致 [core+0x4C0]=1（世界运行标志）写错对象，
                        // StartGame 内 0x10046737 检查 [core+0x4C0]==0 → LT_NOTINWORLD(21) → return 0。
                        IntPtr pMgr = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD968));
                        if (pMgr == IntPtr.Zero) pMgr = new IntPtr(s_serverBase + 0xD539C);
                        long mgrVt = Marshal.ReadIntPtr(pMgr).ToInt64();
                        EngineBridge.Log(string.Format(
                            "[GsmBridge] {0}: pMgr=0x{1:X} ([0x100DD968] 真实例), vtable=0x{2:X} ({3})",
                            tag, pMgr.ToInt64(), mgrVt, ModuleOffsetOf(mgrVt)));

                        // 1) 注册 rez 档案链（原版 ServerApp.exe 的 "%s\*.rez" FindFirstFile 循环等价实现）
                        if (!s_rezRegistered && s_fnAddResources != null)
                        {
                            try
                            {
                                string rezDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rez");
                                string[] rezFiles = Directory.Exists(rezDir)
                                    ? Directory.GetFiles(rezDir, "*.rez")
                                    : new string[0];
                                if (rezFiles.Length > 0)
                                {
                                    // 转相对路径（与原版 exe "rez\<name>" 一致），手工封送 char** 数组
                                    for (int i = 0; i < rezFiles.Length; i++)
                                    {
                                        string fn = Path.GetFileName(rezFiles[i]);
                                        rezFiles[i] = "rez\\" + fn;
                                    }
                                    IntPtr[] strPtrs = new IntPtr[rezFiles.Length];
                                    GCHandle arrH = GCHandle.Alloc(strPtrs, GCHandleType.Pinned);
                                    try
                                    {
                                        for (int i = 0; i < rezFiles.Length; i++)
                                            strPtrs[i] = Marshal.StringToHGlobalAnsi(rezFiles[i]);
                                        int arc = s_fnAddResources(arrH.AddrOfPinnedObject(), new IntPtr(rezFiles.Length));
                                        EngineBridge.Log("[GsmBridge] AddResources(" + rezFiles.Length + " 个 rez) rc=" + arc);
                                    }
                                    finally
                                    {
                                        arrH.Free();
                                        for (int i = 0; i < strPtrs.Length; i++)
                                            if (strPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(strPtrs[i]);
                                    }
                                }
                                else
                                {
                                    EngineBridge.Log("[GsmBridge] rez 目录不存在或为空: " + rezDir);
                                }
                                // LoadBinaries：打开挂链的 rez 并注册进 CRezMgr（ipgra 序列 AddResources→LoadBinaries→StartWorld）
                                if (s_fnLoadBinaries != null)
                                {
                                    int lrc = s_fnLoadBinaries();
                                    EngineBridge.Log("[GsmBridge] LoadBinaries rc=" + (lrc & 0xFF));
                                }
                                s_rezRegistered = true;
                            }
                            catch (Exception exr)
                            {
                                EngineBridge.Log("[GsmBridge] AddResources 异常: " + exr.GetType().Name + " " + exr.Message);
                            }
                        }

                        // 世界名探针：0x1003CEE1 遍历 rez 链只读查询，找到 rc=1 的名字后再 DoStartWorld
                        if (!s_worldLoaded && s_fnDoStartWorld != null && s_fnWorldExists != null)
                        {
                            try
                            {
                                IntPtr rezMgr = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD950));
                                if (rezMgr == IntPtr.Zero) rezMgr = new IntPtr(s_serverBase + 0xDD950);
                                EngineBridge.Log("[GsmBridge] rezMgr(0x100DD950)=0x" + rezMgr.ToInt64().ToString("X"));

                                // 修复客户端链表头未初始化：原版静态实例 [pMgr+0x610]=0 会导致
                                // DoStartWorld 内 0x10046FDC 读 [edi+8] AV。标准空双向链表 = 自环。
                                long clHead = pMgr.ToInt64() + 0x60C;
                                long clNext = Marshal.ReadIntPtr(new IntPtr(pMgr.ToInt64() + 0x610)).ToInt64();
                                if (clNext == 0)
                                {
                                    Marshal.WriteIntPtr(new IntPtr(pMgr.ToInt64() + 0x610), new IntPtr(clHead));
                                    Marshal.WriteIntPtr(new IntPtr(pMgr.ToInt64() + 0x60C), new IntPtr(clHead));
                                    EngineBridge.Log("[GsmBridge] 客户端链表头 [pMgr+0x60C/0x610] 已初始化为自环");
                                }
                                string[] candidates = new string[] {
                                    "TRANSPORTSHIP", "transportship", "TRANSPORTSHIP.dat", "TRANSPORTSHIP.DAT",
                                    "Worlds\\TRANSPORTSHIP", "Worlds/TRANSPORTSHIP", "worlds\\transportship",
                                    "Worlds\\TRANSPORTSHIP.dat", "maps\\TRANSPORTSHIP.dat"
                                };
                                string found = null;
                                foreach (string cand in candidates)
                                {
                                    int p;
                                    try { p = s_fnWorldExists(rezMgr, cand, IntPtr.Zero, IntPtr.Zero); }
                                    catch { p = -1; }
                                    EngineBridge.Log("[GsmBridge] WorldExists(\"" + cand + "\") = " + p);
                                    if (p == 1) { found = cand; break; }
                                }
                                if (found != null)
                                {
                                    // DoStartWorld 前基线：类型索引 / 关卡计数 / 游戏类型注册表
                                    try
                                    {
                                        long coreP = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD968)).ToInt64();
                                        long idx0 = coreP > 0x10000 ? Marshal.ReadIntPtr(new IntPtr(coreP + 0x64C)).ToInt64() : -1;
                                        long lv0 = s_objectBase != 0 ? Marshal.ReadIntPtr(new IntPtr(s_objectBase + 0x1CC6FC)).ToInt64() : -1;
                                        EngineBridge.Log(string.Format(
                                            "[GsmBridge] DoStartWorld 前: [core+0x64C]={0}, 关卡计数={1}", idx0, lv0));
                                    }
                                    catch { }
                                    // flag 是 DoStartWorld(server.dll 0x10047246) 的位掩码(非 SDK STARTGAME 枚举):
                                    //   bit0(1)=加载世界  bit1(2)=运行世界(调 DoRunWorld 0x10044e8d 清 [core+0x190])  bit2(4)=重载比较
                                    // 官方 StartWorld stub(0x1003D880) 与 0x1003d8c5 都传 3; 之前传 1 只加载不运行 -> [core+0x190] 恒为 1 -> Update 每帧直接 return。
                                    int wrc = s_fnDoStartWorld(pMgr, found, new IntPtr(3), IntPtr.Zero);
                                    EngineBridge.Log("[GsmBridge] DoStartWorld(\"" + found + "\") rc=" + wrc +
                                        (wrc == 0 ? " (LT_OK)" : ""));
                                    if (wrc == 0)
                                    {
                                        s_worldLoaded = true;
                                        if (s_objectBase != 0)
                                        {
                                            long lv = Marshal.ReadIntPtr(new IntPtr(s_objectBase + 0x1CC6FC)).ToInt64();
                                            EngineBridge.Log("[GsmBridge] 关卡计数 [0x101CC6FC]=" + lv);
                                        }
                                    }
                                }
                                else
                                {
                                    EngineBridge.Log("[GsmBridge] 所有候选世界名在 rez 链中都不存在");
                                }
                            }
                            catch (Exception exw)
                            {
                                // AV 可能发生在 DoStartWorld 内部（corrupting-state，需属性标记才能拦截）
                                EngineBridge.Log("[GsmBridge] 世界加载异常: " + exw.GetType().Name + " " + exw.Message);
                                DumpLastAvLevelObjects("世界加载异常");
                            }
                        }
                    }
                    catch (Exception exw)
                    {
                        EngineBridge.Log("[GsmBridge] DoStartWorld 异常: " + exw.GetType().Name + " " + exw.Message);
                        DumpLastAvLevelObjects("DoStartWorld异常");
                    }
                }

                EngineBridge.Log("[GsmBridge] " + tag + ": [shell+0xF08]=0，调用 shell vt+0x20 CreateGame...");
                // CreateGame 前置诊断：分步复刻 StartGame 内部流程定位失败点
                if (s_fnGetLevel != null && s_serverBase != 0 && s_objectBase != 0)
                {
                    try
                    {
                        IntPtr lvl = s_fnGetLevel();
                        EngineBridge.Log("[GsmBridge] 关卡诊断: 0x100E6D50()=0x" + lvl.ToInt64().ToString("X"));
                        if (lvl != IntPtr.Zero)
                        {
                            IntPtr core = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD968));
                            long idx = Marshal.ReadIntPtr(new IntPtr(core.ToInt64() + 0x64C)).ToInt64();
                            EngineBridge.Log("[GsmBridge] 世界索引 [core+0x64C]=" + idx);
                            // nameEntry = [lvl + idx*4 + 0x24]
                            IntPtr nameEntry = Marshal.ReadIntPtr(new IntPtr(lvl.ToInt64() + 0x24 + idx * 4));
                            EngineBridge.Log("[GsmBridge] 世界名条目 [lvl+0x24+idx*4]=0x" + nameEntry.ToInt64().ToString("X"));
                            if (nameEntry != IntPtr.Zero)
                            {
                                IntPtr nameStr = Marshal.ReadIntPtr(new IntPtr(nameEntry.ToInt64() + 8));
                                string nm = nameStr != IntPtr.Zero ? (Marshal.PtrToStringAnsi(nameStr) ?? "") : "";
                                long flags = Marshal.ReadIntPtr(new IntPtr(nameEntry.ToInt64() + 8 - 8)).ToInt64();
                                // dump nameEntry 头部（名字对象 [+8] 通常是字符串指针, [+8-8] 标志区）
                                byte[] head = new byte[0x20];
                                Marshal.Copy(nameEntry, head, 0, 0x20);
                                EngineBridge.Log("[GsmBridge] nameEntry+8 名字=\"" + nm + "\", 头部=" +
                                    BitConverter.ToString(head).Replace("-", " "));
                            }
                        }
                    }
                    catch (Exception exl)
                    {
                        EngineBridge.Log("[GsmBridge] 关卡诊断异常: " + exl.Message);
                    }
                }
                // 调用前 dump 数据库机制状态（SetMasterDatabase/CAPIHolder 机制）
                if (s_objectBase != 0)
                {
                    try
                    {
                        // server.dll: [0x100DC880] = CDatabasePtrs 单例 {+0 local, +0xC master, +0x18 use}
                        IntPtr ptrs = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDC880));
                        if (ptrs != IntPtr.Zero)
                        {
                            long dbLocal = Marshal.ReadIntPtr(new IntPtr(ptrs.ToInt64() + 0x00)).ToInt64();
                            long dbMaster = Marshal.ReadIntPtr(new IntPtr(ptrs.ToInt64() + 0x0C)).ToInt64();
                            long dbUse = Marshal.ReadIntPtr(new IntPtr(ptrs.ToInt64() + 0x18)).ToInt64();
                            EngineBridge.Log(string.Format(
                                "[GsmBridge] DB单例=0x{0:X}: local=0x{1:X}, master=0x{2:X}, use=0x{3:X}",
                                ptrs.ToInt64(), dbLocal, dbMaster, dbUse));
                            object[][] slots = new object[][] { new object[] { "local", dbLocal }, new object[] { "use", dbUse } };
                            foreach (object[] kv in slots)
                            {
                                if ((long)kv[1] > 0x10000)
                                {
                                    IntPtr dbObj = new IntPtr((long)kv[1]);
                                    IntPtr dbVt = Marshal.ReadIntPtr(dbObj);
                                    long vtSlot10 = Marshal.ReadIntPtr(new IntPtr(dbVt.ToInt64() + 0x10)).ToInt64();
                                    long vtSlot14 = Marshal.ReadIntPtr(new IntPtr(dbVt.ToInt64() + 0x14)).ToInt64();
                                    // database 对象 +4 = interfaces 容器指针
                                    long ifaces = Marshal.ReadIntPtr(new IntPtr(dbObj.ToInt64() + 4)).ToInt64();
                                    EngineBridge.Log(string.Format(
                                        "[GsmBridge] DB[{0}]=0x{1:X}: vt=0x{2:X} ({3}), vt+0x10=0x{4:X}, vt+0x14=0x{5:X}, ifaces=0x{6:X}",
                                        kv[0], (long)kv[1], dbVt.ToInt64(), ModuleOffsetOf(dbVt.ToInt64()), vtSlot10, vtSlot14, ifaces));
                                }
                            }
                        }
                        else
                        {
                            EngineBridge.Log("[GsmBridge] DB单例 [0x100DC880]=0（CRT 未初始化数据库机制！）");
                        }
                        // CAPIHolder("ILTServer.Default") @ 0x100DD8FC: {+0 impl=0x100DD718, +4 size=0x194}
                        long h0 = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD8FC)).ToInt64();
                        long h4 = Marshal.ReadIntPtr(new IntPtr(s_serverBase + 0xDD900)).ToInt64();
                        EngineBridge.Log(string.Format(
                            "[GsmBridge] Holder(ILTServer.Default) @0x100DD8FC: impl=0x{0:X} (期望0x100DD718), size=0x{1:X}",
                            h0, h4));
                        // 发块时刻的 [0x101C8554]（CreateGame 的 mgr 指针来源，Object.dll 全局）
                        long mgrPtr = Marshal.ReadIntPtr(new IntPtr(s_objectBase + 0x1C8554)).ToInt64();
                        long mgrF188 = 0;
                        if (mgrPtr > 0x10000)
                            mgrF188 = Marshal.ReadIntPtr(new IntPtr(mgrPtr + 0x188)).ToInt64();
                        EngineBridge.Log(string.Format(
                            "[GsmBridge] 发块时刻: [0x101C8554]=0x{0:X}, [mgr+0x188]=0x{1:X} ({2})",
                            mgrPtr, mgrF188, ModuleOffsetOf(mgrF188)));
                    }
                    catch (Exception ex0) { EngineBridge.Log("[GsmBridge] 预诊断异常: " + ex0.Message); }
                }
                try
                {
                    s_fnShellCreateGame(s_shell);
                }
                catch (Exception exCall)
                {
                    EngineBridge.Log("[GsmBridge] " + tag + ": CreateGame 调用异常: " + exCall.GetType().Name + " " + exCall.Message);
                    DumpLastAvLevelObjects(tag + " CreateGame异常");
                }
                IntPtr now = Marshal.ReadIntPtr(new IntPtr(s_shell.ToInt64() + 0xF08));
                EngineBridge.Log("[GsmBridge] " + tag + ": CreateGame 完成, [shell+0xF08]=0x" + now.ToInt64().ToString("X"));
                if (now == IntPtr.Zero && s_objectBase != 0)
                {
                    // 诊断: [0x101c8554] 管理器 vt+0x188 返回 NULL 的条件
                    try
                    {
                        IntPtr mgr = Marshal.ReadIntPtr(new IntPtr(s_objectBase + 0x1C8554));
                        if (mgr != IntPtr.Zero)
                        {
                            IntPtr mvt = Marshal.ReadIntPtr(mgr);
                            IntPtr f188 = Marshal.ReadIntPtr(new IntPtr(mvt.ToInt64() + 0x188));
                            EngineBridge.Log(string.Format(
                                "[GsmBridge] 诊断: mgr=0x{0:X}, vt=0x{1:X} ({2}), vt+0x188=0x{3:X} ({4})",
                                mgr.ToInt64(), mvt.ToInt64(), ModuleOffsetOf(mvt.ToInt64()),
                                f188.ToInt64(), ModuleOffsetOf(f188.ToInt64())));
                        }
                        else
                        {
                            EngineBridge.Log("[GsmBridge] 诊断: 管理器 [0x101c8554]=0（未初始化）");
                        }
                    }
                    catch (Exception ex2) { EngineBridge.Log("[GsmBridge] 诊断异常: " + ex2.Message); }
                }
            }
            catch (Exception ex)
            {
                EngineBridge.Log("[GsmBridge] " + tag + ": CreateGame 异常: " + ex.Message);
            }
        }

        /// <summary>首次创建 writer 后从实例 vtable 解析各写槽。</summary>
        private static bool EnsureWriterSlots(IntPtr writer)        {
            if (s_writerSlotsResolved) return true;
            if (writer == IntPtr.Zero) return false;

            IntPtr vt = Marshal.ReadIntPtr(writer);
            s_fnBegin = (VoidSlotDelegate)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x04)), typeof(VoidSlotDelegate));
            s_fnFree = (VoidSlotDelegate)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x08)), typeof(VoidSlotDelegate));
            s_fnGetBuffer = (GetBufferDelegate)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x1C)), typeof(GetBufferDelegate));
            s_fnWriteBits = (WriteBitsDelegate)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x24)), typeof(WriteBitsDelegate));
            s_fnWriteBits64 = (WriteBits64Delegate)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x28)), typeof(WriteBits64Delegate));
            s_fnWriteStr = (WriteStrDelegate)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x38)), typeof(WriteStrDelegate));
            s_writerSlotsResolved = true;

            EngineBridge.Log(string.Format(
                "[GsmBridge] writer 槽已解析: writer=0x{0:X}, vtable=0x{1:X}", writer.ToInt64(), vt.ToInt64()));
            return true;
        }

        // ================= 隐藏窗口 =================

        private static void WindowThreadProc()
        {
            const string className = "ServerAppHostGsmBridgeWnd";
            IntPtr hInst = Marshal.GetHINSTANCE(typeof(GsmBridge).Module);

            WNDCLASSA wc = new WNDCLASSA();
            wc.style = 0;
            wc.lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc);
            wc.hInstance = hInst;
            wc.hbrBackground = IntPtr.Zero;
            wc.lpszMenuName = null;
            wc.lpszClassName = className;
            ushort atom = RegisterClassA(ref wc);
            if (atom == 0)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != 1410) // ERROR_CLASS_ALREADY_EXISTS
                {
                    EngineBridge.Log("[GsmBridge] RegisterClass 失败 err=" + err);
                    return;
                }
            }

            s_hwnd = CreateWindowExA(0, className, "ServerAppHost GSM Bridge", 0,
                0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
            if (s_hwnd == IntPtr.Zero)
            {
                EngineBridge.Log("[GsmBridge] CreateWindow 失败 err=" + Marshal.GetLastWin32Error());
                return;
            }

            MSG msg;
            while (s_running)
            {
                int r = GetMessageA(out msg, IntPtr.Zero, 0, 0);
                if (r <= 0) break;
                TranslateMessage(ref msg);
                DispatchMessageA(ref msg);
            }

            if (s_hwnd != IntPtr.Zero)
            {
                DestroyWindow(s_hwnd);
                s_hwnd = IntPtr.Zero;
            }
            EngineBridge.Log("[GsmBridge] 窗口线程退出");
        }

        private static IntPtr WndProcThunk(IntPtr hwnd, uint msg, IntPtr wp, IntPtr lp)
        {
            if (msg == WM_COPYDATA)
            {
                try
                {
                    COPYDATASTRUCT cds = (COPYDATASTRUCT)Marshal.PtrToStructure(lp, typeof(COPYDATASTRUCT));
                    int dwData = (int)cds.dwData;
                    int cb = (int)cds.cbData;
                    if (cb > 0 && cb <= 0x10000 && cds.lpData != IntPtr.Zero)
                    {
                        byte[] payload = new byte[cb];
                        Marshal.Copy(cds.lpData, payload, 0, cb);
                        s_queue.Enqueue(new MsgEntry { DwData = dwData, Payload = payload });
                        EngineBridge.Log(string.Format("[GsmBridge] WM_COPYDATA dwData={0} cb={1} 已入队", dwData, cb));
                    }
                    return (IntPtr)1;
                }
                catch (Exception ex)
                {
                    EngineBridge.Log("[GsmBridge] WM_COPYDATA 处理异常: " + ex.Message);
                    return IntPtr.Zero;
                }
            }
            if (msg == 0x440)
            {
                // GSM -> ServerApp 控制消息 (原版 handler 0x4039F0, wParam=1..14)。
                // 与 WM_COPYDATA 一样只入队，实际处理统一在 PumpQueue（引擎线程）上执行，
                // 因为 case 3/14 需要经 CreateWriter 向引擎写位流（跨线程不安全）。
                s_queue.Enqueue(new MsgEntry { IsCtrl440 = true, WpVal = (int)wp, LpVal = (int)lp });
                return IntPtr.Zero;
            }
            if (msg == WM_CLOSE)
            {
                PostQuitMessage(0);
                return IntPtr.Zero;
            }
            return DefWindowProcA(hwnd, msg, wp, lp);
        }

        // ================= 队列泵（在 ServerUpdate 线程上执行） =================

        /// <summary>
        /// 每帧由 ServerUpdate 线程调用，处理所有已入队的 WM_COPYDATA 负载。
        /// 必须在引擎线程上执行：原版 0x405010 消费线程通过事件与引擎更新串行化。
        /// </summary>
        internal static void PumpQueue()
        {
            if (!s_running) return;
            MsgEntry e;
            while (s_queue.TryDequeue(out e))
            {
                try
                {
                    Dispatch(e);
                }
                catch (Exception ex)
                {
                    EngineBridge.Log("[GsmBridge] 分派 dwData=" + e.DwData + " 异常: " + ex);
                }
            }
        }

        private static void Dispatch(MsgEntry e)
        {
            if (e.IsCtrl440)
            {
                try { ProcessCtrlMessage(e.WpVal, e.LpVal); }
                catch (Exception exc)
                {
                    EngineBridge.Log("[GsmBridge] 0x440 控制码处理异常: " + exc.Message);
                }
                return;
            }
            switch (e.DwData)
            {
                case DwDataRoom: ProcessRoomBlock(e.Payload); break;
                case DwDataUser: ProcessUserBlock(e.Payload); break;
                case DwDataBlock20: ProcessBlock20(e.Payload); break;
                case DwDataBlock21: ProcessBlock21(e.Payload); break;
                case DwDataDestroyRoom: ProcessDestroyRoom(e.Payload); break;
                default:
                    EngineBridge.Log("[GsmBridge] 未知 dwData=" + e.DwData + " cb=" + e.Payload.Length + "，忽略");
                    break;
            }
        }

        // ================= 发送会话 =================

        /// <summary>按原版模式：CreateWriter -> Begin -> fill(writer) -> GetBuffer -> ILTServer+0x1C -> Free。</summary>
        /// 返回 ILTServer+0x1C 的返回值（0 = LT_OK 成功）。
        private static int SendBlock(string tag, Action<IntPtr> fill)
        {
            if (s_iltCommon == IntPtr.Zero)
                throw new InvalidOperationException("CreateWriter API 未解析");

            IntPtr outSlot = Marshal.AllocHGlobal(4);
            IntPtr writer = IntPtr.Zero;
            try
            {
                Marshal.WriteInt32(outSlot, 0);
                IntPtr w = s_fnCreateWriter(s_iltCommon, outSlot);
                writer = Marshal.ReadIntPtr(outSlot);
                if (writer == IntPtr.Zero)
                {
                    EngineBridge.Log("[GsmBridge] " + tag + ": CreateWriter 失败 (ret=0x" + w.ToInt64().ToString("X") + ")");
                    return -1;
                }

                if (!EnsureWriterSlots(writer))
                {
                    EngineBridge.Log("[GsmBridge] " + tag + ": writer 槽解析失败");
                    return -1;
                }

                s_fnBegin(writer);
                EngineBridge.Log("[GsmBridge] " + tag + ": Begin ok");
                fill(writer);
                EngineBridge.Log("[GsmBridge] " + tag + ": 位流写入完成");

                IntPtr buf = s_fnGetBuffer(writer);
                EngineBridge.Log("[GsmBridge] " + tag + ": GetBuffer=0x" + buf.ToInt64().ToString("X"));
                if (buf != IntPtr.Zero)
                {
                    // msgObj 头部取证: +0 vtable, +4 忙标志(0x1003d376 自旋等待此字段==0), +8.. 位流状态
                    byte[] head = new byte[64];
                    Marshal.Copy(buf, head, 0, 64);
                    long vt = BitConverter.ToInt64(head, 0) & 0xFFFFFFFF;
                    EngineBridge.Log(string.Format(
                        "[GsmBridge] {0}: msgObj head: vt=0x{1:X}, +4={2}, +8={3}, +C={4}, +10={5}, +14={6}, +18={7}, +1C={8}",
                        tag, vt,
                        BitConverter.ToInt32(head, 4),
                        BitConverter.ToInt32(head, 8), BitConverter.ToInt32(head, 12),
                        BitConverter.ToInt32(head, 16), BitConverter.ToInt32(head, 20),
                        BitConverter.ToInt32(head, 24), BitConverter.ToInt32(head, 28)));
                }
                if (buf == IntPtr.Zero)
                {
                    EngineBridge.Log("[GsmBridge] " + tag + ": GetBuffer 返回空");
                    s_fnFree(writer);
                    return -2;
                }

                int rc = s_fnSendToEngine(EngineBridge.ILTServerPtr, buf);
                EngineBridge.Log("[GsmBridge] " + tag + ": ILTServer+0x1C 返回 rc=" + rc);
                s_fnFree(writer);
                EngineBridge.Log("[GsmBridge] " + tag + ": 已发送至 ILTServer+0x1C, rc=" + rc);
                return rc;
            }
            catch
            {
                if (writer != IntPtr.Zero && s_writerSlotsResolved) { try { s_fnFree(writer); } catch { } }
                throw;
            }
            finally
            {
                Marshal.FreeHGlobal(outSlot);
            }
        }

        // ================= GSM 控制消息 0x440（原版 handler 0x4039F0, stdcall ret 8） =================
        // thiscall(this=宿主对象, wParam, lParam)。wParam = (slot<<16)|code，14 个控制码中
        // 只有 1/3/8/9/14 有实际分支（跳转表 0x403DC4/索引表 0x403DDC，其余落 0x403DA3 空尾）。
        // 原版宿主对象状态槽映射：+0x7C=ILTServer 接口, +0x90=hwndMgr, +0x98=slot, +0xA0/0xA4=标志,
        // +0xA8=残留, +0xB4=屏蔽位, +0xB8=端口(word)；全局 [0x436B20]=tick 配置(u32)。
        // 注意：处理必须在引擎线程（PumpQueue），与原版 0x405010 消费线程的串行化语义一致。

        // ---- 原版宿主对象状态槽的等价字段 ----
        private static bool s_flagA0;          // [+0xA0] case8 置位
        private static bool s_flagUserBusy;    // [+0xA4] 用户块/控制处理中
        private static bool s_flagB4;          // [+0xB4] 非零则 case1 不回报
        private static int s_tickMs = 50;      // [0x436B20] 全局 tick 配置（case1=10000, case3=50/100）

        /// <summary>ILTServer vt+0x3C 状态查询（case1）。失败返回 0。</summary>
        private static int EngineQueryState()
        {
            if (s_fnQueryState == null) return 0;
            try { return s_fnQueryState(EngineBridge.ILTServerPtr); }
            catch { return 0; }
        }

        /// <summary>
        /// 0x440 控制码分派（转录自 0x403A3D/0x403AE0/0x403C13/0x403C7C/0x403CD5）。
        /// wParam = (slot<<16)|code；除 case1 外 slot 半字不参与逻辑（原版未校验）。
        /// </summary>
        private static void ProcessCtrlMessage(int wpv, int lParam)
        {
            int slot = (wpv >> 16) & 0xFFFF;
            int code = wpv & 0xFFFF;
            EngineBridge.Log(string.Format("[GsmBridge] 0x440: slot={0}, code={1} (0x{1:X})", slot, code));

            switch (code)
            {
                case 1: // 0x403A3D —— GSM 状态查询 → 回报 code=2
                    {
                        // 0x403a5a: 若 [esi+0xA4]!=0 且 vt+0x3C()==0：tick=10000, 清 [esi+0xA4]
                        if (s_flagUserBusy && EngineQueryState() == 0)
                        {
                            s_tickMs = 10000;
                            s_flagUserBusy = false;
                        }
                        // 0x403a8e: 若 [esi+0xB4]==0：回报 (slot<<16)|2, (port<<16)|(vt+0x3C 低16位)
                        if (!s_flagB4)
                        {
                            int st = EngineQueryState() & 0xFFFF;
                            int lp = ((s_port & 0xFFFF) << 16) | (st & 0xFFFF);
                            int wp2 = ((s_slot & 0xFFFF) << 16) | 2;
                            if (s_hwndMgr != IntPtr.Zero && NativeMethods.IsWindow(s_hwndMgr))
                                PostMessageA(s_hwndMgr, 0x440, (IntPtr)wp2, (IntPtr)lp);
                            EngineBridge.Log(string.Format(
                                "[GsmBridge] 0x440 case1 回报 code=2: port={0}, state=0x{1:X}", s_port, st));
                        }
                        // 0x403ad1: [esi+0xA8]=0
                        EngineBridge.Log("[GsmBridge] 0x440 case1 完成 ([+0xA8]=0)");
                        break;
                    }

                case 3: // 0x403AE0 —— GSM 命令 → 引擎消息码 0（s16 + u8 + 1bit + 0xFF）
                    ProcessCtrlCase3(lParam);
                    break;

                case 8: // 0x403C13 —— 置处理标志
                    {
                        // InterlockedExchange(&[esi+0xA4], 1)
                        s_flagUserBusy = true;
                        // 0x4080f0(0x2A) 取日志文案 → 0x407680 写日志（等价 Log）
                        EngineBridge.Log("[GsmBridge] 0x440 case8: [+0xA4]=1 (资源串 0x2A 日志)");
                        // InterlockedExchange(&[esi+0xA0], 1)
                        s_flagA0 = true;
                        break;
                    }

                case 9: // 0x403C7C —— 日志 + 宿主对象虚调用 vt+0x158
                    {
                        EngineBridge.Log("[GsmBridge] 0x440 case9: 资源串 0x2B 日志 (this->vt+0x158 钩子待定)");
                        // 原版调宿主 C++ 对象 this->vt+0x158()，无引擎副作用；预留观察。
                        break;
                    }

                case 14: // 0x403CD5 —— GSM 命令 → 引擎消息码 0x10 + u32(lParam)
                    ProcessCtrlCase14(lParam);
                    break;

                default:
                    // 0x403DA3 = 原版空尾（wParam 2,4,5,6,7,10,11,12,13 都落这里）
                    EngineBridge.Log("[GsmBridge] 0x440 code=" + code + " 无分支，忽略（原版空尾）");
                    break;
            }
        }

        /// <summary>case 3 实现：向引擎写消息码 0 位流（lParam 低16 s16 + 低8 u8 + 1bit + 0xFF）。</summary>
        private static void ProcessCtrlCase3(int lParam)
        {
            // 0x403aed: InterlockedExchange(&[esi+0xA4], 0)
            s_flagUserBusy = false;
            // 0x403b00: ebx=lParam>>16（高16位）；==0xB 或 0xF → tick=100，否则 50
            int hi16 = (lParam >> 16) & 0xFFFF;
            s_tickMs = (hi16 == 0xB || hi16 == 0xF) ? 100 : 50;

            int rc = SendBlock("0x440 case3(消息码0)", delegate(IntPtr writer)
            {
                W(writer, 0, 8);                          // 0x403b51 消息码 0
                W(writer, (short)lParam, 0x10);           // 0x403b62 movsx di (s16)
                W(writer, lParam & 0xFF, 8);              // 0x403b73 movzx bl (u8)
                W(writer, 1, 1);                          // 0x403b82 常量 1 位
                W(writer, -1, 8);                         // 0x403b91 0xFF
            });
            if (rc == 0)
                EngineBridge.Log("[GsmBridge] 0x440 case3: 引擎消息码0 已发 (资源串 0x29 成功日志)");
            else
                EngineBridge.Log("[GsmBridge] 0x440 case3: 引擎发送失败 rc=" + rc);
        }

        /// <summary>case 14 实现：向引擎写消息码 0x10 + u32(lParam)。</summary>
        private static void ProcessCtrlCase14(int lParam)
        {
            int rc = SendBlock("0x440 case14(消息码0x10)", delegate(IntPtr writer)
            {
                W(writer, 0x10, 8);                       // 0x403d0c 消息码 0x10
                W(writer, lParam, 0x20);                  // 0x403d21 [esp+0xA0] (u32 lParam)
            });
            if (rc == 0)
                EngineBridge.Log("[GsmBridge] 0x440 case14: 引擎消息码0x10 已发 lParam=0x" +
                    lParam.ToString("X") + " (资源串 0x2C 成功日志)");
            else
                EngineBridge.Log("[GsmBridge] 0x440 case14: 引擎发送失败 rc=" + rc);
        }

        // ================= 3/07 DESTROY_ROOM 通知（cf_hostsrv 扩展 dwData=0x64） =================
        // 载荷 { u32 slot, u16 ch, u16 room, u32 matchKey }（cf_hostsrv OnDestroyRoom 构造）。
        // 语义：slot 最后一个房间销毁时 cf_hostsrv 会回收进程（CtrlBreak）——本处理只做
        // 状态记录 + ACK(code=0x12)，不主动卸世界（原版 1.0 一房一进程，无引擎内卸载路径）。

        /// <summary>销毁 ACK 码：cf_hostsrv 收到后回收该 slot 进程。</summary>
        internal const int NotifyRoomDestroyed = 0x12;

        private static void ProcessDestroyRoom(byte[] raw)
        {
            if (raw == null || raw.Length < 8)
            {
                EngineBridge.Log("[GsmBridge] dwData=0x64 载荷过短 len=" + (raw == null ? 0 : raw.Length));
                return;
            }
            int slot = I32(raw, 0);
            int ch = I16U(raw, 4);
            int room = I16U(raw, 6);
            uint matchKey = (uint)I32(raw, 8);
            EngineBridge.Log(string.Format(
                "[GsmBridge] 3/07 DESTROY_ROOM: slot={0} ch={1} room={2} matchKey={3} —— 记录并 ACK",
                slot, ch, room, matchKey));

            // 当前 game 对象引用（诊断观测，不销毁）
            try
            {
                long f08 = s_shell != IntPtr.Zero
                    ? Marshal.ReadIntPtr(new IntPtr(s_shell.ToInt64() + 0xF08)).ToInt64() : 0;
                EngineBridge.Log(string.Format("[GsmBridge]   [shell+0xF08]=0x{0:X} (进程将被 GSM 回收, 保留现场)", f08));
            }
            catch { }

            NotifyGsm(NotifyRoomDestroyed, IntPtr.Zero);
        }

        private static void NotifyGsm(int code, IntPtr lParam)
        {
            if (s_hwndMgr != IntPtr.Zero && NativeMethods.IsWindow(s_hwndMgr))
            {
                int wp = ((s_slot & 0xFFFF) << 16) | (code & 0xFFFF);
                PostMessageA(s_hwndMgr, 0x440, (IntPtr)wp, lParam);
            }
        }

        // ---- 位流写入小工具 ----

        /// <summary>
        /// 原版 vt+0x38 (WriteStrA)。maxLen 对应原版写入前的清零截断：
        ///   如 0x405427 把 [S+0x1F] 置 0 后再写 [S+0x11]，等效最多写 (0x1F-0x11)=14 字符。
        /// </summary>
        private static void WriteStr(IntPtr writer, byte[] b, int off, int maxLen)
        {
            if (off >= b.Length) { s_fnWriteStr(writer, Marshal.StringToHGlobalAnsi("")); return; }
            int avail = b.Length - off;
            if (maxLen >= 0 && maxLen < avail) avail = maxLen;
            int len = 0;
            while (len < avail && b[off + len] != 0) len++;
            IntPtr p = Marshal.AllocHGlobal(len + 1);
            try
            {
                if (len > 0) Marshal.Copy(b, off, p, len);
                Marshal.WriteByte(p, len, 0);
                s_fnWriteStr(writer, p);
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }
        }

        private static int I32(byte[] b, int off) { return BitConverter.ToInt32(b, off); }
        private static int I16S(byte[] b, int off) { return BitConverter.ToInt16(b, off); }
        private static int I16U(byte[] b, int off) { return BitConverter.ToUInt16(b, off); }
        private static int I8S(byte[] b, int off) { return (sbyte)b[off]; }
        private static int BoolBit(byte[] b, int off) { return b[off] != 0 ? 1 : 0; }

        private static void W(IntPtr writer, int value, int nBits) { s_fnWriteBits(writer, value, nBits); }
        private static void W64(IntPtr writer, int lo, int hi) { s_fnWriteBits64(writer, lo, hi, 0x40); }

        /// <summary>1.0 引擎按定长字节读字符串 (Object.dll 0x1002D4F4 vt+0x4C ReadBytes 0x10/0xD/0xF)，
        /// 必须逐字节定长写入，不能使用变长 WriteString API。</summary>
        private static void WriteBytesFixed(IntPtr writer, byte[] b, int off, int len)
        {
            for (int i = 0; i < len; i++)
                W(writer, off + i < b.Length ? b[off + i] : 0, 8);
        }

        /// <summary>原版固定序列 (0x4055c1..0x40561f 与 0x405da3..0x405e0a)。</summary>
        private static void WriteFixedTrailer(IntPtr writer)
        {
            W(writer, -1, 8);
            W(writer, -1, 8);
            W(writer, 5, 8);
            W(writer, -1, 8);
            W(writer, -1, 8);
            W(writer, 1, 8);
            W(writer, 0, 8);
        }

        /// <summary>
        /// 1.0 引擎 6 组读取 (Object.dll 0x1002DC70..0x1002DDB3)：外层 6 大组、每大组内层 6 项、
        /// 每项 2×32 位，无每组头的 8 位字段 —— 比原版 3.0 序列每组少 8 位。
        /// </summary>
        private static void WriteSixGroups(IntPtr writer, byte[] b, int baseOff)
        {
            for (int g = 0; g < 6; g++)
            {
                int p = baseOff + g * 0x34;
                for (int i = 0; i < 6; i++)
                {
                    W(writer, I32(b, p + 4 + i * 4), 0x20);     // [edi-0x18]
                    W(writer, I32(b, p + 0x1C + i * 4), 0x20);  // [edi]
                }
            }
        }

        /// <summary>原版 30 组循环 (0x405548..0x4055b6 / 0x405d50..0x405da1)。</summary>
        private static void WriteThirtyEntries(IntPtr writer, byte[] b, int baseOff)
        {
            for (int i = 0; i < 30; i++)
            {
                W(writer, I32(b, baseOff + 0x61 + i * 4), 0x20);        // [ebx]
                W(writer, I16U(b, baseOff + 0xD9 + i * 2), 0x10);       // [edx] word
                W64(writer, I32(b, baseOff + 0x115 + i * 8),            // vt+0x28 0x40 位
                        I32(b, baseOff + 0x115 + i * 8 + 4));
            }
        }

        /// <summary>
        /// 房间块 16 个子结构共用的 0x35C 结构序列化体
        /// (转录自 0x4053ed..0x40577a；用户块 0x405c13..0x405ecb 与之同构但顺序略异，单独展开)。
        /// </summary>
        private static void WriteSubStructBody(IntPtr writer, byte[] b, int s)
        {
            // bool([S+0]==-1 && [S+5]==0) -> 1 位 (0x4053ed: 均成立写 0，否则 1)
            bool valid = !(I32(b, s) == -1 && b[s + 5] == 0);
            W(writer, valid ? 1 : 0, 1);
            W(writer, I32(b, s), 0x20);            // 0x405413 [S+0]
            // 1.0 引擎定长读: 名字 16B (0x1002D4E8 ReadBytes16 -> base+0x10)、
            // 昵称 13B (0x1002D4FF ReadBytes13 -> base+0x1C)、第三串 15B (0x1002D51E ReadBytes15 -> base+0x2E)。
            // 布局: s+0x11..0x20 名字 / s+0x21..0x2D 昵称 / s+0x2E..0x3C 第三串, 0x3D=startTime。
            WriteBytesFixed(writer, b, s + 0x11, 0x10);   // 名字 16 字节定长
            WriteBytesFixed(writer, b, s + 0x21, 0x0D);   // 昵称 13 字节定长
            WriteBytesFixed(writer, b, s + 0x2E, 0x0F);   // 第三串 15 字节定长
            W(writer, I32(b, s + 0x3D), 0x20);     // 0x405458
            W(writer, I8S(b, s + 9), 8);           // 0x405469 movsx byte -> 8 位
            W(writer, BoolBit(b, s + 6), 1);       // 0x40547d setne -> 1 位
            W(writer, BoolBit(b, s + 5), 1);       // 0x405495 setne -> 1 位
            W(writer, I8S(b, s + 8), 8);           // 0x4054ad movsx byte -> 8 位
            W(writer, I32(b, s + 0x41), 0x20);     // 0x4054c1
            for (int i = 0; i < 7; i++)
                W(writer, I32(b, s + 0x45 + i * 4), 0x20);  // 0x4054d2 7×u32
            WriteThirtyEntries(writer, b, s);      // 0x405548 30 组
            WriteFixedTrailer(writer);             // 0x4055c1 固定 7 字段
            WriteSixGroups(writer, b, s + 0x20E);  // 0x405621 6 组 (步 0x34)
            W(writer, I8S(b, s + 0x209), 0x20);    // 0x405723 movsx byte -> 32 位
            W(writer, I32(b, s + 0x20A), 0x20);    // 0x405738
            W(writer, BoolBit(b, s + 7), 1);       // 0x40574c setne -> 1 位
            W(writer, I32(b, s + 0x350), 0x20);    // 0x405768
        }

        // ================= dwData=5 开房块 (0x3AFC, 消息码 7) =================

        /// <summary>
        /// 逐级增加用户块字段，每级完整走 SendBlock（独立 writer）。
        /// AV 发生在哪一级，即该级新增字段与引擎期望不符。
        /// </summary>
        internal static void SelfTestProbe()
        {
            // 1) dump 运行时 shell 对象 ([0x100dd5d8]) 与其 vtable+0x10 目标函数
            IntPtr mod = EngineBridge.ServerDllModule;
            IntPtr pShell = Marshal.ReadIntPtr(new IntPtr(mod.ToInt64() + 0xDD5D8));
            EngineBridge.Log("[SelfTest] shell [0x100DD5D8]=0x" + pShell.ToInt64().ToString("X"));
            if (pShell != IntPtr.Zero)
            {
                IntPtr vt = Marshal.ReadIntPtr(pShell);
                IntPtr fnSend = Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x10));
                IntPtr fnReg = Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + 0x04));
                EngineBridge.Log(string.Format(
                    "[SelfTest] shell vtable=0x{0:X}, vt+0x04=0x{1:X}, vt+0x10=0x{2:X}", vt.ToInt64(), fnReg.ToInt64(), fnSend.ToInt64()));
                // dump vt+0x10 函数前 0x60 字节供离线反汇编
                byte[] code = new byte[0x60];
                Marshal.Copy(fnSend, code, 0, 0x60);
                EngineBridge.Log("[SelfTest] shell+0x10 code: " + BitConverter.ToString(code).Replace("-", " "));
                // dump vtable 前 0x20 项
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 0x20; i++)
                    sb.Append("+" + (i * 4).ToString("X2") + "=0x" + Marshal.ReadIntPtr(new IntPtr(vt.ToInt64() + i * 4)).ToInt64().ToString("X") + " ");
                EngineBridge.Log("[SelfTest] shell vtable: " + sb.ToString());
            }
            // 2) 注册状态 [0x100dd968]
            int regFlag = Marshal.ReadInt32(new IntPtr(mod.ToInt64() + 0xDD968));
            EngineBridge.Log("[SelfTest] [0x100DD968]=" + regFlag);

            byte[] b = new byte[0x35C];
            // 填入可辨识值
            for (int i = 0; i < 0x35C; i++) b[i] = (byte)(i & 0xFF);

            // step 定义: (标签, 是否包含到该步的所有字段)
            string[] steps =
            {
                "S01 code",
                "S02 +U9",
                "S03 +validBit",
                "S04 +U0",
                "S05 +3strings",
                "S06 +U3D",
                "S07 +U9again",
                "S08 +U6,U5,U8",
                "S09 +U41",
                "S10 +7xu32",
                "S11 +30entries",
                "S12 +fixedTrailer",
                "S13 +6groups",
                "S14 +tail4"
            };

            for (int step = 0; step < steps.Length; step++)
            {
                int upto = step;
                try
                {
                    int rc = SendBlock("UserProbe " + steps[step], delegate(IntPtr writer)
                    {
                        WriteUserBlockPartial(writer, b, upto);
                    });
                    EngineBridge.Log("[SelfTest] " + steps[step] + " -> rc=" + rc);
                }
                catch (Exception ex)
                {
                    EngineBridge.Log("[SelfTest] " + steps[step] + " -> 异常: " + ex.Message);
                    throw;
                }
            }
        }

        /// <summary>按 upto 累积写用户块的前缀。字段顺序与 ProcessUserBlock 完全一致。</summary>
        private static void WriteUserBlockPartial(IntPtr writer, byte[] b, int upto)
        {
            if (upto >= 0) W(writer, 0xE, 8);
            if (upto >= 1) W(writer, I8S(b, 0x09), 8);
            if (upto >= 2) W(writer, (I32(b, 0) == -1 && b[5] == 0) ? 0 : 1, 1);
            if (upto >= 3) W(writer, I32(b, 0), 0x20);
            if (upto >= 4)
            {
                WriteStr(writer, b, 0x11, 0x1F - 0x11);
                WriteStr(writer, b, 0x21, 0x2D - 0x21);
                WriteStr(writer, b, 0x2E, -1);
            }
            if (upto >= 5) W(writer, I32(b, 0x3D), 0x20);
            if (upto >= 6) W(writer, I8S(b, 0x09), 8);
            if (upto >= 7)
            {
                W(writer, BoolBit(b, 0x06), 1);
                W(writer, BoolBit(b, 0x05), 1);
                W(writer, I8S(b, 0x08), 8);
            }
            if (upto >= 8) W(writer, I32(b, 0x41), 0x20);
            if (upto >= 9)
            {
                for (int i = 0; i < 7; i++)
                    W(writer, I32(b, 0x45 + i * 4), 0x20);
            }
            if (upto >= 10) WriteThirtyEntries(writer, b, 0);
            if (upto >= 11) WriteFixedTrailer(writer);
            if (upto >= 12) WriteSixGroups(writer, b, 0x20E);
            if (upto >= 13)
            {
                W(writer, I8S(b, 0x209), 0x20);
                W(writer, I32(b, 0x20A), 0x20);
                W(writer, BoolBit(b, 0x07), 1);
                W(writer, I32(b, 0x350), 0x20);
            }
        }

        // 块布局: 头部 0x3E 字节 + 16 个 0x35C 子结构 (起始 R+0x3E) + 尾部区 (R+0x3630 起)。
        // 转录自 0x405210..0x4058db。
        // 2026-12-31 重大勘误: 原实现把栈引用直接当块偏移 (子结构 0x1E 起、头 0x06/0x08/...),
        // 全部错位 0x20 —— 引擎把 room/map/maxUser 当"用户0"写进世界, 客户端进世界时
        // 身份对不上, 表现为"与主机的连接延迟了"。反汇编定案: 栈缓冲与块基址差 0x60C
        // (esi=[esp+0x64a] = 用户区起点 = 块+0x3E; [esp+0x634]=块+0x28=eRoundType)。
        // 正确块偏移 = 原版 [esp+X] - 0x60C:
        //   [esp+0x632]=0x26  [esp+0x634]=0x28  [esp+0x640]=0x34  [esp+0x644]=0x38
        //   [esp+0x648]=0x3C   [esp+0x3c3c]=0x3630  [esp+0x3c3d]=0x3631
        //   [esp+0x3c40]=0x3634(float)  [esp+0x3c44]=0x3638  [esp+0x3c46]=0x363A
        //   [esp+0x3c47]=0x363B  [esp+0x3c48]=0x363C  [esp+0x3c4c]=0x3640
        //   [esp+0x638]=0x2C(eWeaponType)  [esp+0x639]=0x2D(eItemDropType)
        // 与 cf_gamesrv GmsLink10.BuildStartHost10 的 1.0 布局完全吻合。

        private static void ProcessRoomBlock(byte[] raw)
        {
            byte[] b = new byte[0x3AFC];
            Array.Copy(raw, b, Math.Min(raw.Length, 0x3AFC));

            EnsureGameCreated("房间块");

            int rc = SendBlock("房间块(dwData=5)", delegate(IntPtr writer)
            {
                // 1.0 引擎读取序列实证 (Object.dll msg7->case1 0x1002CFD7..0x1002DFxx):
                //   R(1) ctx+0 / R(1) ctx+4 / R(32) iMaxUserNum / R(32) ctx+0x18 /
                //   R(32) ctx+8(mode) / R(1) ctx+0xC / R(32) ctx+0x1C(rounds) /
                //   R(32) ctx+0x20(mode!=0xB 才读) / R(16) ctx+0x30(dmGoal) / 16x用户 / 块尾。
                // 1.0 块布局: 0x22 roomMaxUser / 0x24 observerMax / 0x26 u16 / 0x28 eRoundType /
                //   0x34 rounds / 0x38 dmType / 0x3C dmGoal / 0x3E 用户区。
                W(writer, 7, 8);                       // 消息码 7 (引擎 0x1002CAAE ReadBits(8) 消费)
                W(writer, BoolBit(b, 0x3630), 1);      // -> ctx+0
                W(writer, BoolBit(b, 0x3631), 1);      // -> ctx+4
                W(writer, I16S(b, 0x22), 0x20);        // ★ roomMaxUser -> iMaxUserNum (原写 0x26=0, 减有效用户后为负, 引擎走错误路径)
                W(writer, I16S(b, 0x24), 0x20);        // observerMax -> ctx+0x18
                W(writer, I32(b, 0x28), 0x20);         // eRoundType -> ctx+8 (引擎 cmp 4/6/2/9/0xB)
                W(writer, 0, 1);                       // -> ctx+0xC (0 = 物品 30 组走 112 位/项分支)
                W(writer, I16S(b, 0x34), 0x20);        // roundsPerLevel -> ctx+0x1C (ctx+0x74 = 值-5)
                if (I32(b, 0x28) != 0xB)               // 引擎 mode==0xB 时跳过该 32 位 (0x1002D37A je)
                    W(writer, I32(b, 0x38), 0x20);     // eDeathMatchType -> ctx+0x20
                W(writer, I16U(b, 0x3C), 0x10);        // nDeathMatchGoal -> ctx+0x30 (原写 0x3638, 语义错位)
                for (int i = 0; i < 16; i++)
                {
                    WriteSubStructBody(writer, b, 0x3E + i * 0x35C);   // 0x4057dd esi+=0x35c, 起点=块+0x3E
                }
                // 尾部字段 (0x405841..0x4058db, 每块一次)
                W(writer, I32(b, 0x3634), 0x20);       // 0x405841 fld dword 块+0x3634 (float 位模式)
                W(writer, BoolBit(b, 0x363A), 1);      // 0x405867 块+0x363A -> 1 位
                W(writer, I8S(b, 0x2C), 8);            // 0x405878 块+0x2C eWeaponType -> 8 位
                W(writer, BoolBit(b, 0x2D), 1);        // 0x405899 块+0x2D eItemDropType -> 1 位
                W(writer, BoolBit(b, 0x363B), 1);      // 0x4058b3 块+0x363B -> 1 位
                W(writer, I32(b, 0x363C), 0x20);       // 0x4058c8 块+0x363C dword
                W(writer, I32(b, 0x3640), 0x20);       // 0x4058db 块+0x3640 dword
            });

            // 完成回报 (0x4059c0..0x4059d9): PostMessageA(hwndMgr, 0x440, (slot<<16)|6, 0)
            if (rc == 0)
                NotifyGsm(6, IntPtr.Zero);
        }

        // ================= dwData=0xC 用户块 (0x35C, 消息码 0xE) =================
        // 转录自 0x405bd1..0x405ecb。U 基址即块基址。

        private static void ProcessUserBlock(byte[] raw)
        {
            byte[] b = new byte[0x35C];
            Array.Copy(raw, b, Math.Min(raw.Length, 0x35C));

            EnsureGameCreated("用户块");

            int firstDword = I32(b, 0); // 完成回报 lParam (0x405f6f mov ecx,[esp+0x2ac]=U+0)

            int rc = SendBlock("用户块(dwData=0xC)", delegate(IntPtr writer)
            {
                W(writer, 0xE, 8);                     // 0x405bf7 消息码 0xE
                W(writer, I8S(b, 0x09), 8);            // 0x405c01 [U+9] s8 -> 8 位
                // 0x405c13: [U+0]==-1 && [U+5]==0 -> 0，否则 1 (与房间子结构同逻辑)
                bool valid = !(I32(b, 0) == -1 && b[5] == 0);
                W(writer, valid ? 1 : 0, 1);
                W(writer, I32(b, 0), 0x20);            // 0x405c47 [U+0]
                WriteStr(writer, b, 0x11, 0x1F - 0x11);// 0x405c67 ([U+0x1F]=0 截断)
                WriteStr(writer, b, 0x21, 0x2D - 0x21);// 0x405c7f ([U+0x2D]=0 截断)
                WriteStr(writer, b, 0x2E, -1);         // 0x405c95 (无截断)
                W(writer, I32(b, 0x3D), 0x20);         // 0x405ca5
                W(writer, I8S(b, 0x09), 8);            // 0x405cb8 [U+9] 第二次 (与原版一致)
                W(writer, BoolBit(b, 0x06), 1);        // 0x405cd5
                W(writer, BoolBit(b, 0x05), 1);        // 0x405cef
                W(writer, I8S(b, 0x08), 8);            // 0x405d02
                W(writer, I32(b, 0x41), 0x20);         // 0x405d1a
                for (int i = 0; i < 7; i++)
                    W(writer, I32(b, 0x45 + i * 4), 0x20);   // 0x405d30 7×u32
                WriteThirtyEntries(writer, b, 0);      // 0x405d50 30 组
                WriteFixedTrailer(writer);             // 0x405da3 固定 7 字段
                WriteSixGroups(writer, b, 0x20E);      // 0x405e0c 6 组 (步 0x34)
                W(writer, I8S(b, 0x209), 0x20);        // 0x405e73 movsx byte -> 32 位
                W(writer, I32(b, 0x20A), 0x20);        // 0x405e8f
                W(writer, BoolBit(b, 0x07), 1);        // 0x405ea9
                W(writer, I32(b, 0x350), 0x20);        // 0x405ebc
            });

            // 完成回报 (0x405f68..0x405f87): PostMessageA(hwndMgr, 0x440, (slot<<16)|0xD, firstDword)
            if (rc == 0)
                NotifyGsm(0xD, (IntPtr)firstDword);
        }

        // ================= dwData=0x20 块 (0x4B8, 消息码 0x1A) =================
        // 转录自 0x406755..0x40683b (同步分支)。
        // 布局: [+0] u32 count; 每项 0x28 字节 { u32 a; u32 b; 4×double }。

        private static void ProcessBlock20(byte[] raw)
        {
            byte[] b = new byte[0x4B8];
            Array.Copy(raw, b, Math.Min(raw.Length, 0x4B8));
            int countRaw = I32(b, 0);
            if (countRaw < 0) countRaw = 0;
            int count = Math.Min(countRaw, (raw.Length - 4) / 0x28);

            int rc = SendBlock("块0x20", delegate(IntPtr writer)
            {
                W(writer, 0x1A, 8);                    // 0x4067c9 消息码 0x1A
                W(writer, countRaw, 0x20);             // 0x4067df 原始 count
                for (int i = 0; i < count; i++)
                {
                    int off = 4 + i * 0x28;
                    W(writer, I32(b, off), 0x20);      // 0x4067f7 [edi-4]
                    W(writer, I32(b, off + 4), 0x20);  // 0x406808 [edi]
                    for (int d = 0; d < 4; d++)        // 0x406820 4×double -> vt+0x28 0x40 位
                    {
                        int doff = off + 8 + d * 8;
                        W64(writer, I32(b, doff), I32(b, doff + 4));
                    }
                }
            });
            if (rc != 0)
                EngineBridge.Log("[GsmBridge] 块0x20 发送失败 rc=" + rc);
        }

        // ================= dwData=0x21 AIGACHA 块 (0xB4, 消息码 0x1B) =================
        // 转录自 0x4065a9..0x4066d2 (同步分支)。
        // 布局: [+0] u32; [+4] u32 count; [+0x10..] count×0xC { u64; u16 }; [+0x80..] u32 数组。

        private static void ProcessBlock21(byte[] raw)
        {
            byte[] b = new byte[0xB4];
            Array.Copy(raw, b, Math.Min(raw.Length, 0xB4));
            uint countRaw = BitConverter.ToUInt32(b, 4);
            int count = (int)Math.Min(countRaw, (uint)((raw.Length - 0x10) / 0xC));

            int rc = SendBlock("块0x21(AIGACHA)", delegate(IntPtr writer)
            {
                W(writer, 0x1B, 8);                    // 0x40661d 消息码 0x1B
                W(writer, I32(b, 0), 0x20);            // 0x406629 [B+0] -> 32 位
                W(writer, I16U(b, 4), 0x10);           // 0x406648 movzx bx (B+4 低 16 位) -> 16 位
                W(writer, I32(b, 0x80), 0x20);         // 0x406656 [B+0x80] -> 32 位
                for (int i = 0; i < count; i++)        // 0x406667..0x4066bf
                {
                    int off = 0x10 + i * 0xC;
                    W(writer, I32(b, 0x84 + i * 4), 0x20);   // 0x40667d [B+0x84+i*4]
                    W64(writer, I32(b, off), I32(b, off + 4)); // 0x406697 [esi-8]/[esi-4] 64 位
                    W(writer, I16U(b, off + 8), 0x10);       // 0x4066a3 movzx word [esi]
                }
                W(writer, -1, 8);                      // 0x4066d0
            });
            if (rc != 0)
                EngineBridge.Log("[GsmBridge] 块0x21 发送失败 rc=" + rc);
        }
    }
}
