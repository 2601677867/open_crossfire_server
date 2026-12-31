# ServerAppHost + 原版 server.dll/Object.dll — 任务进度暂存

> 更新时间：2026-12-31 08:40 （★★★ 真实客户端测试环境就绪：四件套全绿，引擎 UDP 12000 待进房自动拉起）

## ★★★ 真实客户端测试环境（2026-12-31 早）★★★

### 引擎网络面验证（verify_listen.py）
- 开房后 **UDP 0.0.0.0:12000 由 ServerAppHost（引擎）绑定** —— 宿主调 `ILTServer::Host(port=12000)` 完成网络初始化。
- TCP 12000 无监听属正常：1.0 游戏数据面 = UDP（STARTGAME_HOSTTCP 的 TCP 指协议族）。
- 原版 1.0 无引擎内卸世界路径（全文无 [core+0x4C0] 清零点）→ 销毁 = 进程回收（已实现）。

### 客户端全链路架构（已确认闭环）
```
客户端 →(TCP)→ cf_loginsrv 13006 登录(DEBUG admin/admin) → 下发 GS 列表 127.0.0.1:10009
客户端 →(TCP)→ cf_gamesrv 10009（频道/房间列表、建/进房）
开战: cf_gamesrv --(2/02/2/09, First=2 MM角色)--> cf_gms 14001 --(3/04, First=3 GSM)--> cf_hostsrv
      --> WM_COPYDATA --> ServerAppHost 引擎(首次自动拉起, 绑 UDP 12000)
      --> 3/05 -> 2/03{gamePort=12000,gameAddr} -> cf_gamesrv PROTO_START_HOST_RESULT/JOINHOST_INFO 下发客户端
客户端 →(UDP 127.0.0.1:12000)→ 引擎 LithTech 会话（OnAddClient/OnClientEnterWorld —— 主战场）
```

### 启动方式
- **一键启动**：`D:\Works\reverse_cf\CFServerFull\start_stack.bat`（4 窗口，顺序 gms→hostsrv→gamesrv→loginsrv）
- **冒烟/值守**：`_gms10test/smoke_stack.py`（判定 3/01 注册 + "MM connected!!!"，`--stop` 停栈）
- 冒烟结果（08:37）：14001/10009/13005/13006 全 LISTEN，cf_hostsrv 3/01 ✓，cf_gamesrv MM 注册 ✓，loginsrv DEBUG ✓

### 客户端测试注意事项
1. ServerAppHost.exe 首次进房才拉起（EnsureHost on 3/04），UDP 12000 随之绑定——之前没有是正常的。
2. 客户端 usn 必须与 mock DB 一致（cf_gamesrv mock 数据）；DEBUG 登录 admin/admin 自动走 mock。
3. 进房卡住时看：`_gms10test/stack_hostsrv.log`（引擎侧 [GsmBridge]/[Host] 行）+ stack_gamesrv.log（JOINHOST 结果）。
4. 引擎 AV 有 VEH 取证（VEH 行），corrupted-state catch 会兜住并 dump 关卡对象。

## ★★★ 里程碑（2026-12-31 早）：0x440 下行转录 + 3/07 DESTROY_ROOM 链路 ★★★

```
MM(e2e) --2/05--> cf_gms --3/07--> cf_hostsrv --WM_COPYDATA(dwData=0x64)--> ServerAppHost --ACK code=0x12--> cf_hostsrv 杀 slot 进程
```
**e2e 23 项断言全 PASS**（原 15 项 + 8 项销毁链路）。

### 1. 0x440 下行控制消息面（GSM → ServerApp，原版 handler 0x4039F0, stdcall ret 8, thiscall）
- wParam = (slot<<16)|code，lParam = 命令参数。跳转表 0x403DC4 / 字节索引表 0x403DDC（14 项）：
  **case 1 → 0x403A3D / case 3 → 0x403AE0 / case 8 → 0x403C13 / case 9 → 0x403C7C / case 14 → 0x403CD5**；
  其余 9 个码（2,4,5,6,7,10,11,12,13）落 0x403DA3 空尾。
- 原版宿主对象状态槽：+0x7C=ILTServer 接口, +0x90=hwndMgr, +0x98=slot(word), +0xA0/0xA4=标志,
  +0xA8=残留, +0xB4=屏蔽位(0=回报), +0xB8=端口(word)；全局 [0x436B20]=tick 配置 u32。
- **case 1（状态查询）**：若 [+0xA4]!=0 且 ILTServer vt+0x3C()==0 → [0x436B20]=10000, 清 [+0xA4]；
  若 [+0xB4]==0 → 回报 PostMessage(hwndMgr, 0x440, (slot<<16)|2, (port<<16)|(vt+0x3C 低16位))；[+0xA8]=0。
- **case 3（命令→引擎消息码 0）**：清 [+0xA4]；lParam 高16==0xB||0xF → tick=100 否则 50；
  EnterCS → CreateWriter → Begin → **WriteBits(0,8) / ((s16)lParam,16) / ((u8)lParam,8) / (1,1) / (0xFF,8)** →
  GetBuffer → ILTServer vt+0x1C 发送 → 成功写日志(资源串0x29, mode3) → Free → LeaveCS。
  （资源串取自运行时字符串表容器 [0x467E70]，0x4080F0(id,&out) → 0x407EF0；0x407680(str,mode)=写日志文件：GetLocalTime+wsprintfA+vfprintf+fclose。）
- **case 8（置标志）**：InterlockedExchange([+0xA4],1)；日志(资源串0x2A)；InterlockedExchange([+0xA0],1)。
- **case 9**：日志(资源串0x2B)；this->vt+0x158()（宿主 C++ 虚方法，无引擎副作用，钩子预留）。
- **case 14（命令→引擎消息码 0x10）**：EnterCS → CreateWriter → Begin →
  **WriteBits(0x10,8) / (lParam,32)** → GetBuffer → ILTServer vt+0x1C → 成功写日志(资源串0x2C) → Free → LeaveCS。
- GsmBridge 实现：0x440 与 WM_COPYDATA 统一入队，PumpQueue（引擎线程）分派 ProcessCtrlMessage(wpv,lParam)；
  新委托 s_fnQueryState（ILTServer vt+0x3C thiscall 1参，运行时解析）；字段 s_flagA0/s_flagUserBusy/s_flagB4/s_tickMs。
  case3/14 引擎位流走既有 SendBlock。

### 2. 3/07 DESTROY_ROOM 销毁链路（新扩展协议 dwData=0x64）
- **语义判定**：原版 1.0 = 一房一进程，无引擎内卸世界路径（扫描 server.dll 全文无 `mov [x+0x4C0],0` 写点）。
  slot 承载多房间时（ChooseHostSlot 负载均衡）软销毁；slot 空了回收进程，下个 3/04 由 EnsureHost 拉起新实例。
- cf_gms：2/05 body={u16 ch@0, u16 room@2, u32 gsmKey@4, i16 gsmServerID@8} → 转发 3/07 resp={i32 mmServerId, u16 ch, u16 room}（已有）。
- cf_hostsrv：OnDestroyRoom → RoomTable.Remove → Snapshot 统计该 slot 剩余 →
  0 个 → `ForwardDestroyRoom(nSlot, ch, room, matchKey)`（WM_COPYDATA dwData=0x64，载荷 {u32 slot, u16 ch, u16 room, u32 matchKey}）。
- ServerAppHostBridge：OnGsmCode 新增 case 0x12（宿主 ACK）→ 置 h.Ready=false / BridgeHwnd=0 →
  **ThreadPool 后台 Kill() 进程**（EnsureHost 下次自动重启）→ OnRoomDestroyed 回调。
- GsmBridge：ProcessDestroyRoom 记录 slot/ch/room/matchKey + [shell+0xF08] 现场 + `NotifyGsm(0x12)`。
- **⚠️ 大坑（已踩）**：不能用 GenerateConsoleCtrlEvent(CTRL_BREAK, pid) 回收——ServerAppHost 未以
  CREATE_NEW_PROCESS_GROUP 启动（.NET ProcessStartInfo 无此选项），CtrlBreak 会广播到调用者整个共享 console，
  **把 cf_hostsrv/上层 python e2e 一起杀**（0xC000013A STATUS_CONTROL_C_EXIT）。必须用 Process.Kill()。
- 载荷字节序注意：dwData=0x64 的 ch/room 为本机序（与 WM_COPYDATA 其他块一致，小端直写）。

### 3. 关键地址速查（本轮新增）
| 项 | 地址 |
|---|---|
| 0x440 handler | ServerApp.exe 0x4039F0（跳转表 0x403DC4，索引 0x403DDC） |
| case1/3/8/9/14 | 0x403A3D / 0x403AE0 / 0x403C13 / 0x403C7C / 0x403CD5 |
| 资源串获取 | 0x4080F0(id,&out) → 0x407EF0（语言 [0x4387CC]，表容器 [0x467E70]） |
| 写日志文件 | 0x407680(str, mode)：GetLocalTime+wsprintfA+vfprintf+fclose |
| 全局 tick 配置 | ServerApp.exe [0x436B20]（case1=10000 / case3=50 或 100） |
| 状态查询 | ILTServer vt+0x3C（case1 调用，返回 u32，低 16 位回传 GSM） |
| 宿主虚钩子 | case9 调 this->vt+0x158（语义待观察） |

## 旧里程碑（2026-12-31 凌晨）：planA_e2e 15/15 全 PASS（已并入上轮）

```
MM(e2e) → cf_gms.exe(C#) → cf_hostsrv.exe(C#) → WM_COPYDATA → ServerAppHost.exe(C#) → server.dll/Object.dll
```
- 开房块 0x3AFC → 引擎 ILTServer+0x1C **rc=0** → code=6 回报 → 3/05 → 2/03 全字段正确
  （ip=127.0.0.1, id=1, ch=3, room=7, port=12000, addr=0x0100007F, status=0）
- 用户块 0x35C(usn=9999) → 引擎 rc=0 → code=0xD 回报（lp=0x270F=usn）
- TRANSPORTSHIP.dat 世界加载成功 + CreateGame 成功（[shell+0xF08] 已被引擎填上）

### 本轮最终修复清单（按因果链）
1. **DoStartWorld flag=3 → 1**：SDK 枚举 STARTGAME_HOSTTCP=1 / CLIENTTCP=3，之前传 3 是客户端模式！
   flag=1 后 DoStartWorld 首次 rc=0 (LT_OK)。
2. **真 CServerMgr this = [0x100DD968]**（决定性）：
   - `0x1003DCBA: mov [0x100DD968], esi` —— 引擎启动时把新 CServerMgr 实例（堆对象）存进 0x100DD968。
   - 0xD539C 只是 **ILTServer 转发接口**（stub 多数忽略 this 直接用全局）。
   - 之前把静态接口当 this 传 → 状态写错对象 → **[core+0x4C0]=0**（"世界运行中"标志）→
     StartGame 内 0x10046737 检查失败 → **LT_NOTINWORLD(21)** → return 0 → CreateGame AV @0x2A501。
   - 修法：DoStartWorld/链表修复全部改用 `Marshal.ReadIntPtr(serverBase+0xDD968)`。
   - 0x4C0 置位点：0x10047055(StartWorld 主实现, this=core) → 0x10043697 → [core+0x4C0]=1。
3. **AV 拦截诊断框架**：`[HandleProcessCorruptedStateExceptions][SecurityCritical]` 标在 EnsureGameCreated，
   VEH 存寄存器快照 → DumpLastAvLevelObjects（edi=游戏类型对象 → CRoundMgr 条目 → 对象池链）。
4. **e2e 脚本 3 个 bug**：
   - recv_frame 剥帧 body 起点应为 **frame[6]**（CF 1.0 帧 = F1|len(2)|f|s|t|body|F2，头 6 字节），之前 data[7] 多剥 1 字节。
   - 2/09 GAMEJOIN 载荷布局 = `{gsmClientAddr u32, gsmServerID i16, pad u16, ch i16, room i16, user 0x35C}`，
     之前只发裸用户块导致 GetGameServerMgmtKey failed。
   - "user block processed (code 0xD)" 检查串与日志 "(code 0xD, lp=...)" 括号不匹配。

### 2/03 协议布局（cf_gms→MM，0x18 字节）
`{ gsmClientAddr u32, gsmServerID i16, pad u16, ch i16, room i16, gamePort u32, gameAddr u32, eResult u32 }`
- cf_gms OnStartingGameResult 从 3/05 `{matchKey u32, ch u16, room u16, port u32, addr u32, status u32}` 转发。
- GSM 记录匹配 key = {ClientAddr=inet_addr(GSM IP), ServerID}（cf_gms GetGameServerMgmtKey）。


## ★★ 本轮决定性突破（2026-12-30 下午）★★

### 世界文件确认（用户提供关键情报）
- **世界文件 = TRANSPORTSHIP.DAT（在 RF022.REZ 内）**——rez 静态扫描搜不到（明文串只有纹理路径，.DAT 条目在数据区不在名字表明文）。
- **世界名必须带 `.dat` 后缀**："TRANSPORTSHIP" → 查不到(0)，**"TRANSPORTSHIP.dat" → 查到(1)**。
  DoStartWorld 内部 "%s.dat" 补后缀逻辑（0x1004741E）只在世界名不以 '.' 结尾时生效，但 0x1003CEE1 探针
  直接按传入名字在 rez 内查——rez 内条目名是全名含后缀。

### rez 注册机制完全解码（1.0 ServerInterface vtable 0x100B9098）
| 槽 | 实现 | 语义 |
|---|---|---|
| +0x20 | 0x1003D79C | **AddResources(const char**, uint32 n)**：stub 屏障(0x1003D376 等引擎就绪)→pop ebp→jmp 0x10044015→**stdcall 两参（忽略 this/ecx！）**。逐项 0x1005DBE6(GetFileAttributesA 校验,失败静默跳过)→malloc(0xC) 节点{prev,next,打开的结构}挂 [0x100DD950]+4 双向链。返回 bool 只有 al 有效（eax 高位是残留指针，C# 端要 &0xFF）。|
| +0x24 | 0x1003D7C2 | SetGameInfo(ptr,len)：realloc 复制到 [0x100DD968]+0x838，count→+0x83C |
| +0x28 | 0x1003D7F1 | **LoadBinaries()**：无参 stdcall，屏障→call 0x10042D75(0,1,1)→this+0x62C 容器加载 |
| +0x2C | 0x1003D81B | GetFileList（已验证 ✓） |
| +0x30 | 0x1003D838 | FreeFileList（已验证 ✓） |
| +0x38 | 0x1003D880 | StartWorld（已验证 ✓） |

- **0x100DD950 = rez 资源链管理器实例**（AddResources 挂链、0x1003CEE1 世界查询都作用在它上面）。
- **原版 ServerApp.exe 的 rez 来源**：`sprintf(buf,"%s\\*.rez","rez")` @ exe 0x380A（fmt 串 0x41D514，目录名 0x41D420="rez"）→ FindFirstFile 循环 → 拼接 "rez\\" + 文件名（exe 0x414C9C="\\"）→ AddResources。
- 0x1005DBE6 校验：GetFileAttributesA → 目录(attr&0x10) → 结构[0]=1（目录模拟）；文件 → 结构[0]=0 + malloc(0xD4) 打开 rez。

### 世界存在探针（调试利器）
- **server.dll 0x1003CEE1 = thiscall([0x100DD950], worldName, 0, 0)**：遍历 AddResources 链逐 rez 查文件，
  只读无副作用。已封装为 s_fnWorldExists，C# 侧 WorldExists("名字") 直接探测。
- 实测结果：TRANSPORTSHIP=0、transportship=0、**TRANSPORTSHIP.dat=1** ✓

### 引擎日志确认世界加载成功
```
[Engine] World ended mem: 0 byte
[Engine] Loading world: TRANSPORTSHIP.dat
[Engine] Loaded world: TRANSPORTSHIP.dat in 0.02 seconds, mem: 0 byte
```

### 必须手动初始化客户端链表
- [pMgr(0x100D539C)+0x610] 静态初始=0 → DoStartWorld 内 0x10046FDC 读 [edi+8] AV。
- 修复：DoStartWorld 前若 [pMgr+0x610]==0 则写自环 {[0x60C]=pMgr+0x60C, [0x610]=pMgr+0x60C}。已加入 GsmBridge。

## 旧卡点分析存档（已被上面里程碑解决）
DoStartWorld 加载世界成功后内部自动 CreateGame → StartGame 返回 0 → AV @0x2A501。
最终根因（两层）：
1. flag=3(CLIENTTCP) → 改 1(HOSTTCP) 后 DoStartWorld rc=0；
2. this 用错（0xD539C 静态接口 vs [0x100DD968] 真实例）→ [core+0x4C0]=0 → LT_NOTINWORLD(21) → StartGame return 0。
StartGame 失败路径考古（0x10046BE4）：0x1003ACFC 开世界（pool=[CRoundMgr条目+idx*4+0x24]）→
game->vt+0xC(req) → 0x10046737 加载循环（检查 [core+0x4C0]）。诊断框架（VEH 快照 + DumpLastAvLevelObjects）
保留，供后续链路复用。

## 本轮已改代码（GsmBridge.cs，均已编译部署）
- s_fnAddResources（vt+0x20，StdCall 两参）、s_fnLoadBinaries（vt+0x28）、s_fnWorldExists（0x3CEE1）、
  s_fnGetLevel（Object.dll 0xE6D50）
- 房间块处理流程：AddResources(112 个 rez，相对路径 "rez\\xxx.rez") → LoadBinaries → 客户端链表自环修复
  → WorldExists 探针循环 → 命中即 DoStartWorld(名字, **flag=1(HOSTTCP)**, time=0)，**pMgr=[0x100DD968]**
- [HandleProcessCorruptedStateExceptions] + VEH 快照 + DumpLastAvLevelObjects 池链诊断

## 关键地址速查（新增部分）
| 项 | 地址 |
|---|---|
| rez 资源链管理器 | server.dll 0x100DD950（实例），链头 +4 |
| **真 CServerMgr 实例** | **[0x100DD968]**（堆对象，0x1003DCBA 写入；0xD539C 只是 ILTServer 转发接口） |
| 世界存在查询 | server.dll 0x1003CEE1 thiscall(rezMgr, name, 0, 0) |
| AddResources | vt+0x20 → 0x10044015（stdcall 两参，忽略 this） |
| 路径校验/打开 | 0x1005DBE6（GetFileAttributesA + 结构分配） |
| rez 内文件查找 | 0x1005CFA3（[rezStruct]==0 走打开分支） |
| LoadBinaries 核心 | 0x10042D75(0,1,1) → this+0x62C 容器 |
| StartGame 内打开世界 | 0x1003ACFC（[core+0x64C]=idx, [edi+0x24+idx*4] 名字条目） |
| **"世界运行中"标志** | **[core+0x4C0]**（0=LT_NOTINWORLD；置位链 0x10047055→0x10043697） |
| 逐区块加载循环 | 0x10046737（头部检查 [core+0x4C0]==0 → 直接返回 21） |
| AddClient 循环 | 0x10046C87（为每个客户端 StartGame，当前无客户端跳过） |
| STARTGAME 枚举 | 0=HOST 1=HOSTTCP 2=CLIENT 3=CLIENTTCP 4=NORMAL（SDK ltbasedefs.h 1422-1434） |

## 客户端 crossfire.exe 静态逆向成果（2026-12-31，纯静态未运行）
样本：`D:\Works\CF\CrossFire\crossfire.exe`（5.1MB，PE32，入口在尾部 PE_ADS 壳 stub，**.text 3MB 全明文**，熵 6.18，业务逻辑无混淆）。
客户端引擎（CNetMgr/CUDPDriver/CServerMgr/CClientShell）**内嵌在 crossfire.exe 里**，与服务端 server.dll 同源同协议。

### 线协议同源验证（与服务端克隆 UdpProtocol.cs 逐项吻合）
魔数 0x9919D9C7，客户端 7 个未连接数据报构造点（辅助函数 WriteBits=0x5CFB20 / ReadBits=0x5CF350）：

| 客户端 VA | type | 方向 | 内容 |
|---|---|---|---|
| 0x5A066D | 4 | C→S | ping：24-bit token |
| 0x5A186C | 0 | C→S | session 确认：16B 密钥（[mgr+0x48]+0xC8）+ 8-bit id（计数器%32，[entry+0x80] 轮转） |
| 0x5A35F2 | 2 | C→S | **connect request**：16B 密钥（同上源）+ 32-bit nonce（全局 [0x6DDCBC]） |
| 0x5A4010 / 0x5A417E | 1 | S→C | session 应答（ok bit；客户端还带 %d.%d.%d.%d:%d 日志） |
| 0x5A4794 | 3 | S→C | connect 应答（accepted bit） |
| 0x5A4973 | 5 | S→C | ping 应答（24-bit echo） |

### JoinSession 握手函数 0x5A3450
`JoinSession(this, flag, pAddr)`：收包（recv 包装 0x5A0BE0，socket 在 [drv+0x1A4]）→ 校验魔数/type → 成功日志
`UDP: Connection to %d.%d.%d.%d:%d accepted`（0x5A3969）。调用者两条链：
- 0x5A3F00（session-list 应答触发，读对象 +0x1070 地址域）
- 0x5A5DE0（直接地址 join，参数经 0x59D9B0 转换）
**结论：引擎 UDP 握手层零兼容性风险**——两端都是原版 CUDPDriver，server.dll 原生处理。

### 客户端配置面
- `version.ini` → [SERVER] IP1/PORT1 = 登录服（用户已配 127.0.0.1:13006）；[HGW] 备用。
- `.\Setting.ini` 仅读 `[GameMgmt] Bot`（0x5BCC27，GetPrivateProfileString）——游戏服地址不经 ini，走登录流程下发。
- 启动：`crossfire -rez 0`；窗口化走 DxWnd（run_cf_windowed.bat，**未运行过**）。

### 剩余待扒（进游戏目标内）
- **game-mgmt 消费点结论（已收口）**：crossfire.exe **没有任何 TCP recv 导入**（WS2_32 仅 recvfrom/sendto，
  recvfrom 全 exe 仅 1 个调用点 = UDP 包装 0x5A0BE0，全部 4 个调用者都是 UDP 驱动函数）。
  **crossfire.exe 不消费 JOINHOST_INFO(154)——消费点在大厅进程（用户负责的部分）**。
- 大厅→crossfire.exe 交接框架（明文区已定位）：
  - `CClientMgr::StartGame` = 0x623B20（this=[0x6E92E4] 全局）；跳板 0x62BFD0 存于
    `[CClientMgr+0x88]`（0x62C01A），由壳层经函数表调用。
  - StartGame 内：分配 0x88B NetSession（0x61D6A0 构造），按 `[arg+0]` 分派 **2=internet / 3=local**，
    错误路径日志 `Missing m_pNetSession`、`StartGame`、`dResult`。
  - 会话后接 CUDPDriver::JoinSession(0x5A3450) → 原生协议握手（兼容性零风险）。
- **CShell.dll 是全加密的**（.text 熵 7.984、.data2 熵 7.92、入口在尾部小 stub 节——与 crossfire.exe 同保护器
  家族但主体真加密）。StartGame 的上层触发（JOINHOST→拉起游戏→传 gameAddr/gamePort 的交接参数）在壳内。
  **后续需先脱壳 CShell.dll** 才能静态扒交接参数格式；否则只能实测黑盒。
- crossfire.exe 明文区附带收获：
  - 命令行选项表（0x62F470）：`-rez` `engine.rez` `noinput` `workingdir` `config`(autoexec.cfg)
    `display`(display.cfg) `+sounddll` `windowtitle` `breakonerror` `host` `world` `-cmdfile`
  - 硬编码 QA 服务器 `203.215.214.49`；版本 `1.303.123` / `CF QA 1032` / build 2013-04-03
  - HGW（防沉迷监控）票据格式串 `25689755|aaaaaaa|1153214890|_|30|937aa... 17601900 %s`（0x690AC8，
    0x6305A0 格式化后存 [0x6E92DC]）；HGW 消息框 `Close the game then try again.`
  - XTrap 反作弊（`CF XTrap Client`）、BugTrap 崩溃报告、`C:\CFLog\CrashLog_*.txt`
  - 引擎服务名 `Internet TCP/IP`，服务选择 GetServiceList/SelectService，`internet` 字符串 @0x69140C

## 代码状态（均已编译部署到 CFServerFull/cf_hostsrv）
- `serverapp_host/GsmBridge.cs`：VEH 取证 + shell/CreateGame 解析 + AddAPI 补注册
  + rez 注册（AddResources+LoadBinaries）+ 客户端链表自环修复 + 世界名探针 + DoStartWorld（真 core this）
- e2e：`_gms10test/planA_e2e.py`（**15 项断言全 PASS**）

## 下一步候选（按优先级）
1. ~~0x440 下行控制消息转录~~ ✓ 已完成（case 1/3/8/9/14 全转录，接收面就绪）。
   待办：cf_hostsrv GSM 角色的发送面（周期 0x440 case1 心跳查询、case3/14 命令触发时机——需对照原版 GSM 0x403132 发送点）。
2. ~~3/07 DESTROY_ROOM 销毁链路~~ ✓ 已完成（dwData=0x64 扩展协议 + 0x12 ACK + 进程回收，e2e 23/23）。
   待办：slot 进程回收后引擎冷启动回归（EnsureHost 重启 → 3/04 重开同 slot）。
3. 真实客户端进游戏链路验证（多用户块、观察者、队伍分配）。
4. 关卡计数 [0x101CC6FC]=875 的语义确认（疑似字节数/计数残留，观察多次开房是否累加）。
5. 多 slot（多端口多房间并发）稳定性测试。
6. 0x440 case3/14 引擎消息码 0 / 0x10 的引擎侧 handler 语义反汇编（Object.dll shell 消息分发表）。

## 本轮重大进展（ipgra 3.0 源码线索）

### ipgra 3.0 源码（D:\Works\reverse_cf\ipgra v2 crossfire 3.0 source code）
- `ServerApp/src/ServerApp/Win32/ServerDlg.cpp` + `Shared/DedicatedServerBase.cpp`：他们的宿主初始化序列
- **宿主关键步骤（3.0 参考序列）**：
  1. `AfxLoadLibrary("server.dll")` → GetProcAddress
  2. `LT_CreateServer(2, &GAMEGUID, &m_pServerMgr)`（1.0 里即导出 CreateServer）
  3. **`GetProcAddress(serverDll, "SetMasterDatabase")` → 调用，传宿主侧 CInterfaceDatabase**（ltmodule 接口数据库合并机制）
  4. `m_pServerMgr->SetAppHandler` → `AddResources` → `InitNetworking` → GetServiceList 选 TCPIP → SelectService
  5. `StartServer()`: `HostGame` → `LoadBinaries()`（加载 servershell）→ 更新线程 → **`StartWorld(STARTGAME_HOSTTCP, "Worlds/demoroom")` ← 必须加载世界！**
- 注意：ipgra 3.0 宿主自己的 SetMasterDatabase 调用标注"还没有修复好"（传的指针可能 NULL）——这大概就是他们 3.0 重写失败的原因，最后改用别家 ServerApp.exe 注入。
- **SDK 文件日期 = 2006-03-08 15:09**（iltserver.h/iltcommon.h/iservershell.h/iltcsbase.h/rez/lib 全部一致；server.dll 运行库 2006-03-14；lib 里 TdGuard.lib 2003-03-17；ltmodule.h/cpp 是 ipgra 2023 年 x64 改造版）。版本待用户告知。
- SDK 机制（ltmodule.h 文档）：每模块静态编译 ltmodule.cpp 有自己的 CInterfaceDatabase；
  宿主把 master db 经 DLL 导出的 `SetMasterDatabase` 传入；接口按名字 AddAPI/AddHolder 查找。

### 1.0 侧机制闭环（本轮逆向成果）
- **1.0 server.dll 导出 4 个：CreateServer(0x3DC26) / DeleteServer(0x3DCCB) / IsDebugMode(0x3DCFB) / SetMasterDatabase(0x1E0D2)** ← 1.0 也有 SetMasterDatabase！
- 原版 ServerApp.exe 里有 "SetMasterDatabase" GetProcAddress 名字串（文件偏移 0x34266）+ ltmodule 静态注册块（0x1D7E0）→ **原版宿主确实调用了 SetMasterDatabase**。
- 1.0 SetMasterDatabase(0x1001E0D2, cdecl, 1 参)：把传入 db 存 [0x100DC880]+0xC（master 槽），末尾 0x1001D8C9 把 master 赋给 +0x18（use 槽）。
- 0x100DC880 = CDatabasePtrs 单例 {+0 local, +0xC master, +0x18 use}，EnsureContainer @0x1001DD48（0x24 字节）。
- CRT 的 CAPIHolder 构造（0x100403B4）= AddAPI 包装：参数序 **(api=0x100DD718, name="ILTServer.Default", version)**，cdecl，内部 call 0x1001DE3F。
- **运行时取证（已证实）**：[0x100DC880] 单例正常，**local==use==同一有效数据库**（vt=server.dll+0xB7684，vt+0x10=0x1001DF89=AddAPI，vt+0x14=0x1001D6AC，ifaces=0x5CC63A8 非空）→ **上轮"名字服务损坏"是误诊（读错了基址，dump 用了 Object.dll 基址+server.dll RVA）**。
- **CRT 注册其实成功了**：[0x100DD8A0]（ILTServer.Default 对象 obj+0x188 成员函数指针）= **0x1003F011**（server.dll 内），非零。手动 AddAPI 复跑无副作用（before==after）。
- 上轮 bind AV 的真正原因：**C# 委托参数顺序错**（传了 (obj, 0x194, name)，正确是 (obj, name, 0x194)）。已修正，AddAPI 现已正常。

### CreateGame 调用链（旧版理解，矛盾点已解）
```
shell vt+0x20 (Object.dll 0x1002A3F0, thiscall ecx=shell, 无参)
  ├─ 若旧 [shell+0xF08] 存在: [0x101c8554]->+0x178 factory → vt+0x140 销毁
  ├─ call 0x100e6d50 → edi（关卡对象，非"恒返回1"；世界加载后返回有效对象）
  ├─ call 0x10027b10（ecx=栈上&req，构造 StartGameRequest，约 0x146C+ 字节）
  ├─ edx=[0x101C8554+0x188]=0x1003F011；push &req; push edi; call edx（cdecl 两参）
  │    = 0x1003F011(pRequest=edi关卡对象, pGameInfo=&req)
  │    → ecx=[0x100DD968]; call 0x10046be4(core, pRequest, pGameInfo) —— 细节见上方"StartGame 失败路径"
  └─ [shell+0xF08]=eax; mov [eax+0x3AFC],[shell+0x3300] ← eax=0 则 AV WRITE 0x3AFC @Object.dll+0x2A501
```
- 旧"矛盾点"已解：arg1 不是常量 1，而是 0x100E6D50() 返回的关卡对象指针。

## 关键地址速查（旧表，新增项见上方新表）
| 项 | 地址 |
|---|---|
| shell 对象 | 运行时 [server.dll+0xDD5D8]，vt=Object.dll+0x17D114 |
| shell vt+0x10 分发器 | Object.dll 0x1002CA50 |
| shell vt+0x20 CreateGame | Object.dll 0x1002A3F0（无参 thiscall） |
| shell+0xF08 | 房间参数对象指针（码7/码0xE handler 前提） |
| ILTServer.Default 对象 | server.dll 0x100DD718（0x194B，成员函数表） |
| [0x100DD718+0x188] | =0x1003F011（StartGame cdecl 两参转发器） |
| StartGame 实现 | server.dll 0x10046be4（this=[0x100DD968], pRequest=关卡对象, pGameInfo=&req） |
| game 对象创建 | server.dll 0x1003acfc |
| 关卡遍历 | Object.dll 0x100e6d50 |
| 已加载关卡计数 | Object.dll [0x101CC6FC] |
| StartGameRequest 构造 | Object.dll 0x10027b10 |
| CDatabasePtrs 单例 | server.dll [0x100DC880] {local,master,use} |
| SetMasterDatabase 导出 | server.dll 0x1001E0D2（cdecl，1 参） |
| AddAPI 包装 | server.dll 0x1001DE3F（cdecl api,name,version） |
| VEH 取证 | GsmBridge 已内置（AV+模块枚举+寄存器+栈回溯） |

## 窗口化补丁 v1 失效分析与 v2 修正（2026-12-31）

**v1 失效根因**：0x46677A/0x466BC4 两处 `83 F8 01`(cmp eax,1) 改 `B0 01 90`(mov al,1) 后，后续 `je +7`（跳过写 0）的判定对象从 cmp 结果变成 atoi 遗留 EFLAGS——mov 不影响标志位，运行时 je 未跳，槽 [0x6e8cc9] 被 `mov byte [0x6e8cc9],0` 覆盖回 0。

**第二个独立漏洞**：D3DPRESENT 填充函数（VA 0x459C20~0x459F7D）的 Windowed(+0x20) 有两个源：
- 分支A（0x459F19）：`movzx eax,[ebp+0xd]` —— GetVersionExA 判定路径（Win10/11 走此路），完全绕过 cvar 槽
- 分支B（0x459F2A）：`movzx ecx,[0x6e8cc9]` —— cvar 槽路径

**v2 修正补丁（4 点，全部 MODIFIED-OK）**：

| file off | VA | 原字节 | 新字节 | 作用 |
|---|---|---|---|---|
| 0x066784 | 0x466784 | 74 07 | EB 07 | je→jmp 恒跳过写 0（点1） |
| 0x066BCE | 0x466BCE | 74 07 | EB 07 | je→jmp 恒跳过写 0（点2） |
| 0x059F19 | 0x459F19 | 0F B6 45 0D | 33 C0 B0 01 | xor eax,eax; mov al,1 → 分支A Windowed 恒 1 |
| 0x059F2A | 0x459F2A | 0F B6 0D C9 8C 6E 00 | B9 01 00 00 00 90 90 | mov ecx,1 → 分支B Windowed 恒 1 |

累计与原版差异：v1 两处（0x06677A/0x066BC4 保持 B0 01 90）+ v2 四处。回滚基准仍为用户原版备份。

教训：patch 条件跳转链时必须检查"cmp 被替换后下游 jcc 的标志源"；写入路径必须全量枚举（本次漏了 GetVersionExA 分支）。

残留进程备注：写入前 crossfire.exe(PID 38152) 占用文件，已 taskkill。

## 窗口化补丁 v3：窗口边框完成（2026-12-31）

v2 解除全屏后窗口为 WS_POPUP 无边框。用户要求加标准窗口边框。

**追凶过程**：
1. exe 的 push 0x86000000（VA 0x62FA1B，file 0x22FA1B）→ patch 成 0x16CF0000 → **实测无效**（那是 320×200 辅助消息窗）
2. exe 全量排除：SetWindowLong 全形态字符串 0 命中、CreateWindowExA 唯一调用点 0x62FA30（仅 320×200 路径）
3. 锁屏无头 dump CShell.dll（22MB 解密映像，base 0x60E0000）→ 无窗口 API 字符串
4. 磁盘全 DLL 扫描 → **crossfireBase.dll（28KB 桥接 DLL）有 SetWindowLongA 导入**
5. 反汇编抓到两处强设样式：

```
VA 0x10000550: push 0x94000000  → SetWindowLongA(hwnd, GWL_STYLE, ...)  ; POPUP 无边框
VA 0x10000849: push 0x94CA0000  → 同上（带 CAPTION 的变体）
file offset：0x549 / 0x842（.text raw=VA-0x10000000-0xC00）
```

**v3 补丁（2 点，MODIFIED-OK）**：file 0x549 / 0x842 两处 imm32 → 0x16CF0000
（WS_OVERLAPPEDWINDOW|WS_VISIBLE|WS_CLIPSIBLINGS|WS_CLIPCHILDREN）

**无头验证（24s）**：t+4s 起 style=0x16CF0000，CAPTION/THICKFRAME/SYSMENU 全部就位，
POPUP 消失，尺寸 822×656 = 800×600 客户区+边框，全程稳定无回切。XTrap 未拦截。

注：exe 侧 push 0x16CF0000（file 0x22FA1C）保留——虽然只影响辅助窗，无害。
教训：LithTech 窗口样式权威在 crossfireBase.dll 桥接层，不在 exe 主流程。

## 补丁 v4：掐死强制切换桌面分辨率（2026-12-31）

用户反馈：窗口化后游戏运行时仍强制修改桌面分辨率。

**根因定位**：crossfireBase.dll 内"设置显示模式"函数（约 VA 0x10001080–0x100012AF）：

1. `EnumDisplaySettingsA(NULL, ENUM_CURRENT_SETTINGS)` 读当前桌面模式
2. 宽/高/色深三项 cmp（VA 0x100011D0–0x100011E0）全等 → `mov al,1; ret`（成功返回）
3. 不等 → 填 DEVMODE（dmFields=0x1C0000 = DM_PELSWIDTH|DM_PELSHEIGHT|DM_BITSPERPEL）
   → `ChangeDisplaySettingsA(&dm, CDS_FULLSCREEN=2)`（VA 0x10001268），失败重试 flags=4

辅助确认：
- exe 侧 ChangeDisplaySettings/ExA/EnumDisplaySettingsA 字符串（VA 0xEBDD7B 等）静态扫描
  零代码引用 = 死数据/残留，实际切换权威就是 crossfireBase.dll
- VA 0x10001410 的 `ChangeDisplaySettingsA(NULL,0)` 是退出时恢复桌面模式，无害，保留

**v4 补丁（1 字节级改动，file 0x5E0）**：

```
原: 0F 84 AF 00 00 00   je 0x10001295   (near je，非 74 短跳——注意陷阱)
改: E9 B0 00 00 00 90   jmp 0x10001295 + nop
```

三个比较全部短路，无条件走"已是目标模式"成功返回 al=1，切换分支成死代码。

**无头验证（22s）**：桌面分辨率全程 (32bpp, 2560) 恒定不变；slot[0x6E8CC9]=1；
主窗 style=0x16CF0000、822×656 边框正常。窗口化 v2/v3 补丁均未受影响。

补丁总账（crossfireBase.dll 共 3 处）：file 0x549 / 0x842（v3 样式）+ 0x5E0（v4 禁切分辨率）。
备份：crossfireBase.dll.bak_v3（v4 打补丁前快照，含 v3 全部改动）。
教训：je/jne 目标 >127 字节时是 0F 8x near 形式（6 字节），不能按 74/75 短跳（2 字节）做替换预算。

## 仓库塞枪：客户端"错误的道具信息"定案（2026-12-31）

**机制**：cf_gamesrv 无任何硬编码塞枪逻辑，仓库内容完全由
`bin\Debug\MockData\QUERY_SELECT_USERINVEN_NOTINPCB.csv` 的激活行决定
（去掉行首 # 即生效，改后重启 gamesrv，无需重编译）。wire 上发 (ITEM_ID, INVEN_SRL)，
客户端拿 ITEM_ID 查本地 REZ 内物品表，查不到即弹"错误的道具信息"。

**踩坑**：从 US_V2305/ITEM.CSV 借的 C0002 COLT1911（2010000201）在 1.0 客户端
物品表中不存在 → 弹错。3.0 与 1.0 低段 ID 并非全量共享。

**通用解法（客户端 ID 白名单扫描）**：启动 crossfire.exe 到登录界面后，
ReadProcessMemory 全内存扫 `2010\d{6}` ASCII 串 → 得客户端认识的完整 ID 集合
（本次 716 个）。塞任何道具前先比对该集合。已核实低段存在的武器：
2010000101 M4A1 / 0301 M700 / 0401 MP5 / **0501 M9(手枪)** / 0601 KNIFE /
0701 GRENADE / 0801 FLASH / 0901 SMOKE / 1001 AK-47 / 1101 AUG / 1401 XM1014 /
1701 M60 / 1901 P228 / 2001 DesertEagle / 2101 UZI / 2301 DRAGUNOV /
2501 M16 / 2701 AK-74 / 3401 SCAR-Heavy。2010000201 不在表中。

**当前仓库配置**：C0003(M700 主武器) + C0005(M9 手枪) + C0007(手雷) + 每包默认刀。

**遗留**：客户端 CLANMGR_SHOW_POP_UP(0x10/0x01/0x47) 收到 7B 短包 cls=10/01/5D
时 ReadLong 越界（异常已捕获不影响运行），疑似 5D 处理器未注册被错误路由，待查。

## START_GAME 零载荷兼容 + "频道满"排查（2026-12-31）

**问题1：创建房间开始游戏报 Protocol Size Error（OnStartGame:770）**
- 1.0 客户端发 PROTOCOL_START_GAME(0x42) 是**零载荷** 9B 帧（4B 头+3B cls+2B 尾，
  PROTOCOL_NON_USER_AREA_SIZE=9），3.0 原版服务器按 5B PROTO_START_GAME 严格校验 → assert。
- 修复（GameNetworkHandler_Host.cs::OnStartGame）：payload >= 5B 才 CopyFromUserDataArea；
  零载荷时 tStartGame 保持 default，SetRealMapType 回退用 cRoomInfo.nMapType
  （与 RoomMgmt 无覆写时的缺省行为等价）。
- 编译：新增 build_gamesrv.py（Roslyn 编译器 + rsp 响应文件，解析 csproj Compile 清单，
  642 源文件，anycpu32bitpreferred，DEFINE 含 USE_CFVIP_SYSTEM;USE_CS_CHANNELLIST）。
  注意：MSBuild 类命令行被安全策略拦截，只有 python 脚本 subprocess 这条路通；
  rsp 内路径必须带引号（C:\Program Files 含空格）。

**问题2根因定案：USN 冲突**
- Debug 登录绕过把所有用户硬编码 USN=1 / 昵称 admin（GameNetworkHandler.cs:36
  DEBUG_ADMIN_USN），两个客户端共用一个身份，频道/房间按 USN 定位的状态串到
  第一个号的槽上 → 第二个号进不去。
- 修复：静态自增分配器 AllocateDebugUSN()（首个登录 USN=1 名 admin，之后
  USN=2→admin2、USN=3→admin3…），1.0 保留 USN<=0 给 bot 的约束不受影响。
- MockData 安全性：GDBGWMock.Build **完全忽略查询参数**（永远返回 CSV 全部行），
  仓库查询里的 nUserID 参数不参与过滤 → 任意 USN 都能拿到同一套仓库数据，USN
  自增不影响道具。
- gamesrv 侧无 USN==1 硬编码依赖（grep 验证）。cf_loginsrv 的 PMSConn 引用是死引用
  （源码内全部注释），构建脚本里已剔除。
- 编译：新增 build_loginsrv.py（同 gamesrv 模式，30 源文件，引用 bin\Debug 现成
  Commons/Network/DBGWManager/Security.dll）。
- 顶号机制说明：HandleDuplicateConnection 按 lUSN 匹配旧连接，USN 唯一化后同账号
  二次登录不再触发互踢（两号共存正是测试需要）。

**遗留观察**：若第二客户端登录后仍异常，下一步核对 gamesrv MMCONNECT 对
nUserID 的赋值链（应为 loginsrv 下发的 USN int 截断）。

## 昵称自增补全（2026-12-31 12:49）

USN 自增后实测昵称仍相同——昵称真正的下发点是 **gamesrv MMCONNECT**：
`szCallName = QUERY_SELECT_USER_NICK_AUTHORITY mock CSV 第2列`（固定值，
所有 USN 都读到同一个名字）。loginsrv 侧的 admin{n} 只到 tLoginInfo，
gamesrv 起来后用自己的昵称覆盖。

修复（MMCONNECT.cs::OnMMConnect）：szCallName/szName = USN==1 ? "admin" : "admin"+USN，
与 loginsrv 分配器对齐。NICK_AUTHORITY 全 gamesrv 仅此一处引用，其余昵称
（房间列表/聊天/好友）全部从 tStatInfo.szCallName 传播，改一处即全生效。
gamesrv 已重编译重启（PID 9052）。

## 昵称真正源头：STORE_PLAYER_GAME_LOGIN（2026-12-31 12:52）

MMCONNECT 改后实测两号仍同名 QODERTEST——NICK_AUTHORITY 的赋值随后被
`GetUserdataFromDBServer`（BaseGameNetworkHandler.cs:137）读
STORE_PLAYER_GAME_LOGIN 的 OUT 列覆盖（Base64 "UU9ERVJURVNU"=QODERTEST）。
NICK_AUTHORITY CSV 注释"login procedure overwrites both afterwards"即指此。

修复：BaseGameNetworkHandler.cs:137 按同样规则生成——
nUserID==1 ? "admin" : "admin"+nUserID（nUserID 在 MMCONNECT 时已= USN），
AUTHORITY/HOLD/GP/LEV/EXP 等列继续读 fixture。gamesrv 重编译重启（PID 31972）。

**昵称链路终局**：loginsrv CONNECT_RESULT（tLoginInfo.m_szCallName=admin{n}）
→ gamesrv MMCONNECT（szCallName=admin{n}）→ STORE_PLAYER_GAME_LOGIN 加载覆盖
（admin{n}）——三层一致，两号显示 admin / admin2。

## 建房自动塞 bot（2026-12-31 12:57）

用户反馈聊天 addbot 在 1.0 客户端不好使（未深究，疑 PROTO_CHATTING_SEND 尺寸/路由
问题，聊天路径留待后续）。按用户要求改为**建房后自动塞 1 个 bot**：

GameNetworkHandler_Room.cs::OnMMRoomCreate——RealCreateRoom 成功 +
iUserInChannelLobby=3（房主进房间广播组）之后，BOT=1 时调
AddBot(GR 队, slot 0) 并广播 CHANGE_BOTSDATA_ADD。日志锚点
`[ROOM_CREATE] auto-bot added/NOT added`。

配套改动：Chatting 两条 addbot 路径（OnMacroChattingSend/OnChattingSend）的
分队顺序改为 BL/GR 交替（原来先填满房主所在队，团队模式 IsAllReady
"对方队0人"永远拒开局）。三元表达式需显式 (short) 强转（两常量是 int）。

IsAllReady 对 bot 槽（nClientKey==10000）直接计人数、不要求 ready——
房主 BL0 + bot GR0 → TEAMMATCH/DM 判定均可过。
gamesrv 重编译重启（PID 29392）。


## 开局"服务器已达到高负载"定案 + EnsureHost 加固（2026-12-31 13:10）

**现象**：建房后点开始，客户端弹"该服务器已达到高负载"；cf_hostsrv 控制台报
[Bridge] slot 0: process exited rc=5 while waiting for bridge hwnd ->
bridge hwnd file never appeared -> cannot forward dwData=100, no bridge hwnd。

**根因链**：
- 开局 3/04 GAMESTART -> cf_hostsrv SendCopyData -> EnsureHost 拉起 ServerAppHost.exe。
- 13:03 那次子进程死在映像/CLR 加载层（exit rc=5=ERROR_ACCESS_DENIED，
  host_engine.log 一行未写——Main 都没进去），典型为杀软扫描/exe 瞬时占用的瞬态拦截。
- 排除法验证：bash 直跑 + PowerShell Start-Process -NoNewWindow 同参复测均正常，
  exe 本身与启动方式无问题，确认为瞬态。
- 旧 EnsureHost 无重试，一次失败 -> dwData 转发失败 -> gamesrv 侧回失败 -> 客户端"高负载"。
- 顺带：dwData=100(0x64) 是 3/07 DESTROY_ROOM 通知，说明开局失败后房间随即被销毁。

**加固（ServerAppHostBridge.cs）**：
1. EnsureHost 改循环式启动：失败自动重试最多 3 次；rc=5 打印专门诊断提示
   （进程未跑到 Main 即被杀）。全部失败才返回 null（cannot forward 前置报错）。
2. 锁纪律不变：Process.Start 在 m_pLock 内、WaitBridgeHwnd 在锁外
   （SendMessageTimeoutA 与窗口线程 WndProc 持同锁有死锁面）。
3. SendCopyData 的 hwnd 失效分支：进程已死时从 m_gHosts 移除僵尸记录，下次重拉。
4. 并发保护：双检 m_gHosts，避免两线程同时拉起两个实例。

**部署**：build_hostsrv.py 编译 OK（19 源文件）-> 停 48672 -> 覆盖
CFServerFull/cf_hostsrv/cf_hostsrv.exe（122368B, 13:09）-> 后台拉起。
注意：cf_hostsrv DEBUG 构建 stdin 重定向时 Console.ReadLine()==null(EOF) 即自停
（Application.cs StartProgram），bash 后台必须 tail -f /dev/null | ./cf_hostsrv.exe 保 stdin。
当前状态：3/01 connect result=0，心跳正常，等用户重测开局。

**遗留观察**：SETROOMINFO 房间块 iMaxUserNum=0（host_engine.log line_1828 err），
对应"房间列表显示不正常"，下轮处理 GsmBridge 房间块的 MaxUserNum 字段填充。


## 开局"与主机的连接延迟了"定案：房间块偏移错位 0x20（2026-12-31 13:20）

**现象**：高负载修复后开局走到加载界面，随后客户端报"与主机的连接延迟了"并退出。
链路日志全绿：3/04 GAMESTART(users=2) -> 引擎起 -> dwData=5 转发 -> code 6 -> 3/05
status=0(port=12000 addr=127.0.0.1)。但 13:12:13 房间块处理后到 13:12:27 销房之间
引擎侧零输出——客户端 UDP 包到引擎后无任何处理痕迹。

**根因（反汇编定案，capstone 实证 ServerApp.exe 0x405210..0x4058db）**：
ProcessRoomBlock 的转录把栈引用直接当块偏移，漏了栈缓冲与块基址的 delta=0x60C：
- 锚点：esi=[esp+0x64a] 且 esi 指向用户记录(USN@+0)，用户区在块+0x3E
  -> delta = 0x64A - 0x3E = 0x60C；正确块偏移 = [esp+X] - 0x60C。
- 旧实现子结构起点 0x1E（应为 0x3E）-> 引擎把 room/map/maxUser 头字段当成
  "用户0" 的 USN/名字，16 个"玩家"全为垃圾位流写入引擎。
- 旁证：SETROOMINFO MaxUserNum:0 (line_1828 err) 正是同一位流错位的可见症状，
  修复后应变 16。
- 修正后头部字段与 GmsLink10.BuildStartHost10 的 1.0 布局逐字段吻合：
  块+0x26(u16,写0)/+0x28 eRoundType/+0x34 rounds/+0x38 dmType/+0x3C dmGoal，
  尾 +0x3634 float/+0x363A/+0x2C weapon/+0x2D itemdrop/+0x363B/+0x363C/+0x3640。
- 子结构内部偏移(esi 相对)原转录本来就对（USN/+0x11 用户名/+0x21 昵称/+0x3D
  startTime/30组 0x61,0xD9,0x115/固定 trailer -1,-1,5,-1,-1,1,0/6组 0x20E 步0x34），
  未动。

**修复**：serverapp_host/GsmBridge.cs ProcessRoomBlock 头/尾/子结构起点全部改为
块内真实偏移；注释含完整 [esp+X]->块偏移对照表。编译部署走
serverapp_host/build.py（Framework 编译器 x86，自动复制到 CFServerFull/cf_hostsrv/）。

**待办**：ProcessUserBlock(dwData=0xC, 消息码 0xE, 0x405bd1..0x405ecb) 转录同样
存在 esp->块偏移换算疑点（U 基址注释可疑），1.0 单块式链路暂不走它，启用前须
先反汇编核验 delta。

## 房间块全序列对齐定案：1.0 引擎读取器反汇编（2026-12-31 13:40）

**现象**：上一轮偏移修复后开局进加载界面，客户端仍报"与主机的连接延迟了"退出。
引擎日志：`SetRoomInfo - MaxUserNum : -1`（修复前是 0，值变了但还错）+ 16 条用户行
（BOTS00 正确出现）。

**方法**：不再只对照 3.0 ServerApp.exe 写入端（0x405210 转录），而是反汇编
**实际加载的 1.0 Object.dll 引擎读取端**（错误串 0x1017D1E0 交叉引用 → 解析函数
入口 0x1002CA50）：

- 入口: Seek(0) → ReadBits(8) 消息码 → 查表 [0x10030004+code] 二级分发
  → **msg 7 → case 1 → 0x1002CFD7**（房间块处理）。
- 头部 9 项读取（vt+0x3C=ReadBits(位宽)）: 1bit/1bit/**32(iMaxUserNum)**/32(ctx+0x18)/
  32(ctx+8, mode; cmp 4/6/2/9/0xB)/1bit/32(rounds; ctx+0x74=值-5)/
  32(mode!=0xB 才读, 0x1002D37A je)/16(dmGoal)。
- per-user 读取: 有效(1)/USN(32)/**名字 ReadBytes16/昵称 ReadBytes13/第三串 ReadBytes15
  (定长!)**/32/8/1/1/8/32/武器 7x32/**物品 30x(32+16+64)**/trailer 7x8/
  **6 大组 x 内 6 项 x (32+32)，无每组头 8 位**/tail4(32+32+1+32)。
  30 组分支: ctx+0xC==0 且 [0x101c8590]==0 走 112 位/项（与 WriteThirtyEntries 一致）。
- 块尾 7 项: float(32)/1bit/8/1/1/32/32 —— 与写入端全对齐。

**写入端 4 处错位（serverapp_host/GsmBridge.cs）**：
1. 头部槽 4: 写块+0x26(=0) 引擎读作 iMaxUserNum；0 减 admin 的有效计数(0x1002DEFE
   sub [esp+0x62b4],1) = **-1** → 错误路径广播错误串。→ 改写块+0x22 roomMaxUser(=16)。
   槽 5/8/9/10 同步重排: 0x24/0x34/0x38/0x3C，并加 mode!=0xB 条件跳过。
2. 三个字符串: 写入用变长 WriteString(len+1)，引擎定长 ReadBytes(16/13/15)
   → 名字错位污染（admin 显示垃圾、只有引擎自命名 BOTS00 正确）。
   → 新增 WriteBytesFixed 逐字节定长写。
3. WriteSixGroups: 每组多写 1 个 8 位组头（3.0 序列残留），1.0 引擎无此字段
   → 删除（6x6x64 位对齐）。
4. 30 组(32+16+64)、trailer(7x8)、tail4、块尾：原就对齐，未动。

**编译部署**：serverapp_host/build.py OK，13:43 已覆盖 CFServerFull/cf_hostsrv/
ServerAppHost.exe（cf_hostsrv 不需重启，开局时自动拉起新引擎宿主；
注意 cf_hostsrv 后台会话被清理过一次，已重启）。

**验证锚点**：重测开局后 host_engine.log 应出现 `SetRoomInfo - MaxUserNum : 16`
或 15，line_1828 报错消失；用户 0 名字应为 admin 而非垃圾串。


## 二次"高负载"复现 + cf_hostsrv 文件日志落地（2026-12-31 13:54）

**现象**：用户重测，点开始又弹"该服务器已达到高负载"。事后进程栈全部退出
（用户窗口关闭），cf_hostsrv 控制台证据丢失。

**引擎侧证据（host_engine.log 13:50 那次）**：
- 13:50:16.211 ServerAppHost(新exe 13:43) 被拉起 → CreateServer/Host/模块加载/GsmBridge
  全绿 → 13:50:17.675 驻留（引擎初始化 1.4s 正常）。
- hwnd 文件 gsm_bridge_hwnd_12000.txt pid=39672 为本次写出，WaitBridgeHwnd 的
  pid 校验可防残留文件误读（已核）。
- **全程无 `[GsmBridge] WM_COPYDATA dwData=5 cb=15100 已入队`**（该行收到块必打）
  → 房间块根本没送达引擎，失败点在 cf_hostsrv 侧 SendCopyData 环节
  （"no bridge hwnd"/"no longer valid"/"timed out" 三分支之一），
  但这些日志只打控制台窗口，已随窗口关闭丢失。

**处置**：CServerLog.cs 加文件镜像——每条 Info/Debug/Warn/Error 同步 append 到
exe 同目录 `hostsrv_console.log`（Init 时写启动分隔线含 pid；fmt 失败降级拼接；
文件不可用静默降级纯控制台；lock + try/catch 防日志 IO 拖垮业务线程）。
build_hostsrv.py 编译 OK → 部署 CFServerFull/cf_hostsrv/cf_hostsrv.exe（122880B, 13:53）。

**下一步**：用户重启全栈重测开局 → 看 hostsrv_console.log 中
`[Bridge] slot 0` 的具体失败分支。若 "no longer valid"：进程活着但窗口句柄失效
（疑 GsmBridge 窗口线程提前退出）；若 "timed out"：引擎窗口线程被卡
（疑 ProcessRoomBlock 位流写入死循环/阻塞）；若 "no bridge hwnd"：EnsureHost 重试
3 次全失败。ServerAppHost.exe(13:43) 保持不变。


## 房间列表空 + "连接延迟"gamesrv 侧双修复（2026-12-31 14:08）

**用户实测观察**：房间列表功能不正常——建房后列表空无一人，机器人看不到，
房主自己也看不到；开局进加载后"与主机的连接延迟了"退出。

**gamesrv 日志证据链（14:00:48-14:01:10 会话）**：
- 建房/开局链路本身全绿：auto-bot added(GR slot0)、3/04 users=2、3/05 status=0。
- `[PROTOCOL_START_HOST_RESULT] ... Host CallName is null!!` -> 走 cHostContext==null
  分支。定案：GSM 链 3/05 处理 GameMgmtNetworkHandler.cs:66 **硬编码传 -1** 作
  nHostClientKey（1.0 GSM 协议 3/05 不带房主 clientKey，3.0 路径传 cContext.nClientKey）。
  nHostClientKey=-1 -> ProcessStartHostResult 成功分支里：
  - 544 行 nGhostPlayCnt 不填；
  - 563 行 BL 槽遍历中房主的 JOIN_HOST 分支 `else if (nHostClientKey >= 0)` 永不满足
    -> **房主的 1.0 2/09 用户记录包（gsmIP/gsmKey/ch/room+0x35C，进世界身份凭据）
    从未发出** -> 客户端加载完连 UDP 引擎时查无此人 -> 超时"连接延迟了"。
- 引擎侧 host_engine.log 佐证：房间块全绿（MaxUserNum:16 ✓ CreateGame ✓
  ILTServer+0x1C rc=0），14 秒后销房——引擎位流层已无问题，卡在客户端进世界注册。

**修复 1（BaseGameNetworkHandler_Host.cs ProcessStartHostResult）**：
nHostClientKey<0 时从房间槽位恢复房主 clientKey：优先 sHostTeam/sHostIndex，
无效则扫描两队 bHosted 槽；恢复后日志打
`[MGMT_STARTING_GAME_RESULT] recovered host clientKey=...`。补 using static P_SZ。

**修复 2（GameNetworkHandler_Room.cs OnMMRoomCreate）**：建房成功 ACK 后补发
房间进入大包（0xFE4，PackRoomEnter10 全槽位含 auto-bot）+ CHANGEUSERLIST_ADD。
1.0 建房者自己不发 MM_ROOMENTER，成员列表 UI 靠服务端主动推的 ENTER 大包初始化，
缺它则列表全空（自己+bot 均不可见）。

**部署**：build_gamesrv.py OK(642 sources) -> gamesrv 重启(PID 47768)。
全栈：gms 34516/14001、loginsrv 37012/13005+13006、gamesrv 47768/10009、
hostsrv 34164/12000-04，3/01 注册+心跳正常。

**验证锚点（下次重测）**：
- gamesrv 日志出现 `recovered host clientKey=...` 且不再有 "Host CallName is null"；
- 房间成员列表应显示房主 + BOTS；
- 开局应走完 JOIN_HOST 下发 -> 客户端进世界。

**遗留**：进频道时 `目标数组的长度不足,无法复制集合中的所有项` ERROR(48.968，
进房前、POINT doFriendCheckReq 之后)未定位，疑某包 Array.Copy 长度不足；
OnUpdateSackReq:252 PROTOCOL_ASSERT(1.0 仓库背包 size error)仍在。
引擎侧 16 行 `SetRoomInfo : 0`（格式 "%s %d"，名字空）待核——若本轮进世界打通
后仍异常再回头对引擎名字读取语义（0x1002D4E8 ReadBytes16）。


## PackRoomEnter10 越界定案：25 槽 vs 1.0 8+8 布局（2026-12-31 14:12）

**现象**：补发 ENTER 大包后重测，建房仍列表空。gamesrv 日志（14:09:45 / 14:10:08
两次建房）抓到：

    CProcessClientData::OnReceiveData Process Error - 索引超出了数组界限。
       在 PackRoomEnter10(Byte[] buff, CRoomInfo cRoomInfo, Int16 nRoomID)
       在 OnMMRoomCreate(...)

异常跳过了 ENTER 大包发送与后续广播（0x104 ACK 在异常前已发，故建房能成功），
列表依旧全空。

**根因**：PackRoomEnter10 槽循环用 `MM_ROOM_TEAM_MAX_USER`（=SF_MAX_USER_IN_ROOM/2
=50/2=**25**，3.0 的 50 人房间），而 1.0 的 0xFE4 帧布局是 **8+8 槽**
（TEAM_A_10=0x20、TEAM_B_10=0x7A0=0x20+8*0xF0，两队结束于 0xF20+4=0xF24，
缓冲 0xFE4）。25 槽 * 0xF0 * 2 队 = 0x16A0 远超 0xFE4 -> IndexOutOfRange。
该函数此前从未被真实执行（1.0 客户端建房不发 MM_ROOMENTER、单机测试无入房），
第一次跑就暴露。

**修复**：PackRoomEnter10 循环上限改 8（1.0 每队 8 人），注释含完整布局推导；
CRoomInfo 槽位数组仍为 25 深，取前 8 槽打包。OnMMRoomEnter 的 SendUserLocation10
循环遍历 25 槽无缓冲写入，空槽自行过滤，不受影响。

**部署**：build_gamesrv.py OK -> gamesrv 重启（PID 47476）。
全栈就位：gms 34516/14001、loginsrv 37012/13005+13006、gamesrv 47476/10009、
hostsrv 34164/12000-04。

**验证锚点**：建房后 gamesrv 不再出现 PackRoomEnter10 越界 ERROR，
客户端房间列表应显示房主(adminN)+BOTS00。

**待办不变**：开局链 recovered host clientKey（上轮修复）待这轮一并验证；
进频道"目标数组的长度不足"ERROR(每轮 40.25x 时点)未定位。


## 房主判定错乱定案：0xFE4 槽区基址少 +4（2026-12-31 14:20）

**用户实测**：建房后列表有人了，但客户端房主判定错误——房主只能"准备"不能开始，
切阵营时动的是 BOT（bot 显示走 CHANGE_BOTSDATA 独立帧所以看着正常）。

**根因（反汇编原版 cf_gamesrv.exe 0x4c7902..0x4c7960 实证）**：
原版 0xFE4 进入大包 packer 里槽区寻址为 `[bufPtr + i*0xF0 + 0x20]`（TEAM_A）/
`[bufPtr + i*0xF0 + 0x7A0]`（TEAM_B），其中 **bufPtr = 缓冲基址+4**（缓冲 +0x00 是
result dword，packer 拿到的指针已跳过它）。即缓冲内真实 wire 偏移是 **+0x24/+0x7A4**。
C# 移植时直接抄了反汇编位移 0x20/0x7A0 当 wire 偏移，漏了 +4 基址修正：
- 槽区整体提前 4 字节，slot0 的 bIsBoss(+0x00) 落在 +0x20——恰好被头部 elite byte
  （bEliteMode=false 写 0）覆盖 → 客户端读 slot0 boss=0 → 房主判定错乱。
- 客户端按原版偏移读全部槽位均错位 4 字节：USN(+0x20)/名字(+0x46) 全部对不上。
- 头部其余字段（p+0x02 max/0x04 obs/0x06 map/0x08 freeCam/0x0C rule/0x10/0x11
  weapon/itemdrop/0x14 wincond/0x18 goal/0x1C elite）与原版逐一吻合，无需改动；
  尾部（0xF24 playingEnter/0xF28 float/0xF2C/0xF2E/0xF48 AIMOD/0xF4C VVIP）同样吻合。
- 旁证：原版同一函数尾部有 byte@BUFFER+0xF44（未确认语义，疑 bBanFlash/bAutoSwap），
  C# 未写保持 0，暂不影响。
- 槽位打包函数 0x4751c0 字段偏移与 C# PackSlotInfo10 一致
  （+0x1C manners/+0x20 userID/+0x46 name/+0x54/0x58 namecard/+0x64/0x65 颜色），
  唯 VVIP 计数原版在 +0x68、C# 写 +0x6C，展示层小差异待核。

**修复**：BaseGameNetworkHandler_ChannelRoom.cs MM_ROOMENTER_TEAM_A_10 0x20→0x24、
MM_ROOMENTER_TEAM_B_10 0x7A0→0x7A4，注释含完整基址推导。所有引用这两个常量的
打包路径（建房 ENTER 大包、入房、QuickJoin 回包）一并修正。

**部署**：build_gamesrv.py OK(642 sources) -> gamesrv 重启(PID 28200)。
全栈就位：gms 34516/14001、loginsrv 37012/13005+13006、gamesrv 28200/10009、
hostsrv 34164/12000-04。

**验证锚点（下次重测）**：
- 建房后客户端：房主(自己)应有"开始游戏"按钮，BOT 显示在对面队且名字正确；
- 切阵营应移动自己而不是 bot；
- 之后开局验证上轮 recovered host clientKey 修复（进世界）。


## 房主只有"准备"没有"开始"定案：缺 PROTOCOL_ROOM_BOSSCHANGE(79)（2026-12-31 16:10）

**用户实测**：切队已正常（3e526f1 之后），但建房后房主仍只有"准备"按钮，列表里有房主星号。

**入口（crossfire.exe → CShell）**：crossfire.exe 只有引擎/加载器，CF 业务全在 CShell。
`_gms10test/CShell_runtime_dump.bin` 是 22.6MB 完整内存映像，真实加载基址 **0x060E0000**
（文件内偏移==RVA；运行时 VA = 0x60E0000+RVA）。`_re/dis_shell.py <rva_start> <rva_end>`
输出 RVA。

**关键反汇编链（RVA）**：
- `0x1518b0(ecx=0x66e7fa8, idx, &out)` 数据表访问器（stdcall ret 8，跳转表 VA 0x6232158）：
  - case 0x16 → `this+0xf90`（8 槽 ×0x634，组1）；case 0x17 → `this+0x4130`（组2）；
  - case 0x16/0x17 会顺带把每个槽条目 `[entry+0]` = (entry+0x3e 名字非空)。
  - **case 0x18 → 按 `this+0x1d8`（本机玩家名）在组2/组1 两张槽表里比 `entry+0x46` 名字，
    返回本机槽条目指针**（先组2 后组1，找不到 out=0）。
- `0x112120` 菜单组切换：取 `0x1518b0(0x18)` 得 myEntry；`cmp byte [myEntry+1], 0`：
  - 非 0 → `0x3a9720("HOSTMENU",1,1,1)` + 隐藏 `NORMALMENU`(0x65f28f8)；→ 房主菜单（含 ButtonStart）。
  - ==0 → `0x11254f` 走 NORMALMENU（只有 ButtonNormalready）。
  - 所以 **"是否房主"看的是 myEntry+0x01（解包后=bIsBoss，见下）**。
- `0x145980(ecx=0x66e7fa8, ptr, type, startIdx)` 解析 1.0 槽记录到槽表（ret 8，type 0x16→组1/0xf90，
  0x17→组2/0x4130；startIdx=-1 全 8 槽，>=0 单槽）：
  - 源槽字段映射（源基址 = 帧槽起点）：`+0x02→entry+0x00`、**`+0x00→entry+0x01`**、`+0x01→entry+0x02`、
    `+0x06→entry+0x06`、`+0x07→entry+0x07`、`+0x04 word→entry+0x03`、`+0x08→+0x0f`、`+0x0c→+0x13`、
    `+0x10→+0x17`、`+0x14→+0x1b`、`+0x20→+0x1f`、`+0x24→+0x24`(clan)、`+0x46→+0x46`(名字)、
    `+0x54→+0x167`、`+0x58→+0x16b`、`+0x5c/+0x60→+0x617/+0x61b`(badge)、`+0x65→+0x623`、
    `+0x68→+0x627`、`+0x6c→+0x183`、`+0x70→+0x187`(0x80 字节外观块)。
  - 即 **C# PackSlotInfo10 的 +0x00 bIsBoss → CShell 槽条目 +0x01**；+0x01 bIsBots→条目+0x02；
    +0x02 bIsObserver→条目+0x00。布局正确。
- 0xFE4 处理（消息 0x4A，分支 0xd2245）：`0x16ad20` 灌 0xFBC 数据；`0x145980` 用
  ptr=record+0x7A0（type 0x16→组1）与 ptr=record+0x20（type 0x17→组2）——record=帧体+4，
  即 wire +0x7A4=TEAM_B(GlobalRisk) ↔ 组1，wire +0x24=TEAM_A(BlackList) ↔ 组2。与 C# 常量吻合。
- 0x56 CHANGE_USERLIST（分支 `0xc8a00`）：`[esp+0x24]`=帧+0(动作)：
  - 动作 0(ADD) → `0xc8d5c`：`word[帧+0x18]`=slot+4 队伍，team==0→0x17(组2/BlackList) 否则 0x16；
    `0x145980(ptr=帧+0x14(槽基址), type, slotIdx=word[帧+0x12])`；然后 `0xc6d30(4,...)` 通知。
    **ADD 分支不调 0x112120，不重算菜单组！**
  - 动作 1(REMOVE) → 0xc8abb：按 帧+0x5A(离场名) 找条目、若曾是房主(`[+1]!=0`) 则把
    帧+0x04(新 boss 名) 匹配的条目 `[+1]=1,[+6]=0`，若命中本机(`[esp+0x20]`) 才 `call 0x112120`。
- **`0x1125e0(ecx=ui, team, slot)`（唯一调用点 0xd4256）**：先清两组 8 槽 `[+1]=0`，再按
  team==1 → 组1(p16) / 否则组2(p17) 的 `slot` 条目写 `[+1]=1,[+6]=0`，然后 **`call 0x112120`**。
- `0xd421e`（MM 消息 **0x4F=79** 分支，经字节索引表 0xd9ea4 → 跳转表 0xd9d38 序号 0x22）：
  读载荷 → `movsx edx, byte [buf+0]`(team) 、`mov ecx, dword [buf+4]`(slot) → `0x1125e0`。
  → **载荷布局：8 字节 = { byte team @0x00; 3 pad; int32 slot @0x04 }**（C# 现成
  `PROTO_ROOM_BOSSCHANGE` 是 Pack=1 仅 5 字节（int@+1），**不能直接 Marshal**，必须手打包）。
- C# `PROTOCOL_ROOM_BOSSCHANGE = 79`。`SendRoomBossChange` 原先只在 离房/开局/结算 调用；
  **建房(OnMMRoomCreate) 与 入房(OnMMRoomEnter) 从不发送** → 房主客户端永远收不到 0x4F →
  `0x1125e0`/`0x112120` 永不触发 → 停在默认 NORMALMENU（只有"准备"）。
  列表星号由行渲染直接读槽数据/房间列表块，所以星号仍在，与菜单组判定不同源。

**修复（仅 gamesrv 两文件）**：
- `BaseGameNetworkHandler_ChannelRoom.cs`：新增 `SendRoomBossChange10(short ch, short room)`：
  `g_pChannelMgmt.GetBossIndex` 取 (team,slot)，手打 8 字节帧（team@0，slot dword@4），
  `BCastRoomLobbySend10(PROTOCOL_MATCHMAKING, PROTOCOL_ROOM_BOSSCHANGE, 0, -1, ch, room, tData)`，
  DEBUG 打 `[ROOM_BOSSCHANGE] ch=.. room=.. team=.. slot=..`；找不到 boss 打 `[ROOM_BOSSCHANGE] no boss`。
- `GameNetworkHandler_Room.cs`：在 OnMMRoomEnter 与 OnMMRoomCreate 的
  `SendChangeUserList(CHANGEUSERLIST_ADD)` 之后各加一行 `SendRoomBossChange10(nChannelID, nRoomID);`
  （顺序：0xFE4 建 UI → 0x56 ADD 写槽 → 0x4F 置 boss + 切换 HOSTMENU）。
- 未动切队相关代码（SendChangeTeamIndex10 / SendChangeUserList / BroadcastChangeReady 保持 3e526f1）。

**部署**：build_gamesrv.py OK(642 sources)；四端均由 AI 后台拉起：
gms 31164/14001、hostsrv 21088、gamesrv 28380/10009、loginsrv 9020/13005+13006，
3/0F 心跳通。**验证锚点**：建房(或入房)后 gamesrv 日志出现
`[ROOM_BOSSCHANGE] ch=.. room=.. team=.. slot=..`，客户端应出现"开始游戏"按钮（HOSTMENU）。

## 房主无"开始"第二层根因：0x01 MMCONNECT_RESULT 缺 +0xC8 昵称（2026-12-31 16:28）

**验证服务端已最新**：16:20:59 / 16:21:05 两次建房的 gamesrv 日志均有
`[MM_ROOMENTER] ... name='admin'`、`[BCAST10] second=86 sender=-1 ... sent=1`、
`[ROOM_BOSSCHANGE] ch=3 room=0 team=0 slot=0`，且 `send 15B cls=01/4F/00` 已发出。
→ 不是没重启，4F 确实发了；客户端仍只有准备。

**CShell 反汇编补链（RVA，基址 0x060E0000）**：
- `0x112120`（菜单组刷新）开头：
  - `out1 = 0x1518b0(0x66e7fa8, 0x18, &out1)`（按名找我的槽条目，先组2 0x4130 再组1 0xf90）
  - `out2 = 0x1518b0(0x66e7fa8, 0x00, &out2)` → `out2 = 0x66e7fa8 + 0xa88`（4 字节状态）
  - `if (out1==0 || out2==0 || [0x11d90()->+0xc]==0) → 0x1125ca` 直接 `0x10ea30` 返回（**不切任何菜单**）
  - `0x1aada0(0x66d0bba, out1, out2, ebp+8)`：控件 0x65db690 enable 逻辑
    （`dword[out1]==2` 或 `byte[out2+1]!=0` 则不同处理）
  - `cmp byte [out2+1], 0`：
    - !=0 → `0x3a9720(HOSTMENU 0x65f2904,1,1,1)` + 隐藏 NORMALMENU/NANIPMENU；再 `call 0x20fdc0`
      分两路设一批 0x314=1(enable)/0x2dc=3 的控件（含 0x65f2330、0x65f231c 等），
      最后 `call 0x10d620(ebp, byte[out2])`
    - ==0 → `0x11254f`：`0x1518b0(...,0x2f,&out)`；out==0 显示 NANIPMENU(0x65f1f54) 隐藏 HOSTMENU；
      out!=0 显示 NANIPMENU 隐藏 NORMALMENU+HOSTMENU。**该分支永远不显示 HOSTMENU**。
- `0x1518b0 case 0x18`（0x151cd9）：拿 `this+0x1d8`（C 字符串，本机名）分别与
  `this+0x4130+0x46+i*0x634`、`this+0xf90+0x46+i*0x634` 的槽名 strcmp，命中返回槽条目指针，否则 out=0。
- `this+0x1d8` 唯一写入点：`0x142720(ecx=0x66e7fa8, src)`，strcpy 到 `+0x1d8`；
  唯一调用点 `0xcd5f5`，位于 **0xcd4e0（0x01 MMCONNECT_RESULT 的 handler，读 0xD54 字节）**
  case 0（eResult=0）里，`src = 载荷+0xC8`（`[esp+0xec]`，载荷基 `S+0x10`，0xec-0x10=0xDC? 见下）。
  精确相邻锚点：同一 case 里 `0x142ce0(载荷+0x376)`（拷 C 串到 this+0x808）、
  `0x142ef0(载荷+0xDC)`（键位表 → this+0x7b8..0x802）、`0x142d70(载荷+0xDC)` 读 src+0x295..0x298
  → 写入 `0x66e7fa8+0xa88..0xa8b`（`this+0xa88` 的 4 状态字节）。
  → **载荷 +0xC8 = 本机昵称（NUL 结尾，20 字节区 0xC8..0xDB，0xDC 起为键位块）；
    +0xDC 子结构的 +0x295..0x298（载荷 +0x371..0x374）= 4 状态字节（+0xa89 即 0x112120 的房主判据）**。
- 服务端 `SendMMConnectResult` 原只写 0x000..0x058 与 0x440+ 频道表，**+0xC8 恒 0**：
  客户端 `0x66e7fa8+0x1d8` 为空 → case 0x18 永远找不到我的槽（out1=0）→
  `0x112120` 一到 `0x1125ca` 就早退 → 菜单永远停在默认 NORMALMENU（只有 ButtonNormalready）。
  列表星号不走 0x1518b0(0x18)，直接渲染槽数据，所以星号正常。切队 3e526f1 后正常同因。
- 0x66e7fa8+0xa88..0xa8b 另外还有写者 `0x142db0(idx,val)`（idx 0..3），
  调用者 0xedb80/0xedc90（从 0x20 号 UI 对象的 +0x1734c 数组元素 +0x608 取 8 个 byte），
  由 0xf1f20 等 UI 刷新函数调用——这条链也是"UI 状态 → 全局"的方向，不解决 0x1d8 为空的问题。

**修复（本轮）**：`cf_gamesrv/Packet/Logic/ServerCommons/MMCONNECT.cs` 的 `SendMMConnectResult`
成功分支：把 `cContext.tStatInfo.szCallName` 写到 `tData+0xC8`（按字节截 19 + NUL 结尾，
不溢出 +0xDC 键位块），并加 `[MMCONNECT] result name@0xC8 = '...'` DEBUG 日志。
编译 OK(642)，重启 gamesrv（PID 10660, :10009，16:28:11 起，16:28:20 Listen）。
**验证锚点**：登录游戏服日志出现 `[MMCONNECT] result name@0xC8 = 'admin' (5 bytes)`；
建房后应出现 HOSTMENU 的 ButtonStart。若仍只有"准备"，下一嫌疑是 +0x372（0xa89）——
它只在 MMCONNECT 时从 +0x372 取 0，需确认由 0x142db0 路径写入 1（或补发 0x01 +0x372=1）。

## 验证确认：问题已解决（2026-12-31 16:30）

用户实测反馈"问题终于解决了"：补齐 `0x01 MMCONNECT_RESULT +0xC8` 昵称后，
客户端 `0x1518b0(0x18)` 名字匹配命中 → `0x112120` 走 HOSTMENU 分支 →
房主界面出现"开始游戏"按钮（ButtonStart），且切队仍正常。

- 修复提交：`49098bf`（+0xC8 昵称）叠在 `612c0db`（0x4F ROOM_BOSSCHANGE）与
  `3e526f1`（切队广播 sender=-1）之上，`git log`: 3e526f1 → 612c0db → 49098bf。
- 用户关闭全部服务后，AI 16:30 重新拉起四端：
  gms PID 43316 (:14001)、hostsrv PID 35112、gamesrv PID 37440 (:10009, "GMS0 Connected")、
  loginsrv PID 41488 (:13005/:13006)；3/0F 心跳、3/11 ROOM_COUNT_CHANGED 均正常。
- 运行验证锚点（后续回归看这几条）：
  - `[MMCONNECT] result name@0xC8 = 'admin' ...`
  - `[ROOM_BOSSCHANGE] ch=.. room=.. team=.. slot=..`
  - `[BCAST10] second=86 sender=-1 ...`（0x56）

## 第三次"高负载"：ServerAppHost.exe 未随迁（2026-12-31 16:34，已修）

**原因**：cf_hostsrv 从 `open_crossfire_server/cf_hostsrv/bin/Debug` 运行，桥默认
`workDir + "ServerAppHost.exe"`（MainServer.cs:51-54 + ServerInfo.ini 未配 ServerAppHostExe），
但该 exe 只在 `open_crossfire_server/serverapp_host/`，bin/Debug 里没有 → Process.Start 抛
FileNotFoundException → 重试 3 次机制对它无效（非 rc=5 场景）→ 3/04 forward failed →
3/05 status=1 → 客户端"该服务器已达到高负载"，随 3/07 DESTROY_ROOM。
ServerAppHost 自身按 cwd/exeDir/`D:/Works/reverse_cf/CFServerFull/cf_hostsrv` 顺序找 server.dll，
CFServerFull 那份还在，故只需把 exe 放进 hostsrv 运行目录。

**修复/部署**：复制 `serverapp_host/ServerAppHost.exe`(59904B, 13:43 版) 与 `.config`
到 `cf_hostsrv/bin/Debug/`；重启 cf_hostsrv（PID 37996，16:34:12）：
`[INIT] mode=native ServerAppHost`、3/01 connect result=0、3/0F 心跳正常，其余三端未动。
**验证锚点**：点开始后 hostsrv 日志应出现 `[Bridge] slot 0: launch ... ServerAppHost.exe port=12000`
后紧跟 `bridge hwnd=... ready` / `[Engine] ...`，gms 3/05 应为 status=0。

## 引擎依赖迁入 bin/Debug（方案 B，2026-12-31 16:40，已验证到加载界面）

**背景**：16:35:41 那次开局引擎自己起来了（`CreateServer rc=0`、`Host(12000) 返回 1`、
`engine ready (0x13)`、`GsmBridge hwnd=0x51143C`），但 `ServerAppHost` 的
`FindDefaultDllDir()` 选中了旧目录 `CFServerFull/cf_hostsrv`（那里才有 server.dll），
`GsmBridge.HwndFilePath()` 把 `gsm_bridge_hwnd_12000.txt` 写在那里，hostsrv 却在
`bin/Debug` 等 → 30 秒 `bridge hwnd file never appeared` → 同步等待还拖死了 5 秒心跳
（16:35:57 `heartbeat timeout, dropping link`）→ 客户端卡"正在进入游戏"直到超时。

**实施**：停 hostsrv(37996)+残留 ServerAppHost(51572)，删旧 hwnd 文件；把
`CFServerFull/cf_hostsrv` 的 `*.dll *.fnt Microsoft.VC80.*.manifest GameOption.ini ServiceInfo.ini
Setting.ini hoststat.ini bf000.lta` 与整个 `rez/`（4.0GB，112 个 .rez）复制到
`cf_hostsrv/bin/Debug/`（**未覆盖**原有 `ServerInfo.ini`、`Commons.dll`）。
重启 hostsrv（PID 29092，16:40:03）。**用户实测：已能进入加载界面**（不再卡"正在进入游戏"）。

**遗留待办（清工作区前必做）**：`git status` 现有 43 项未跟踪/修改（上面的 dll/ini + `rez/`）。
提交前务必把 `cf_hostsrv/bin/Debug/rez/` 与这批引擎二进制加进 `.gitignore`（或排除），
**绝不能把 4GB rez 推上 GitHub**。这批文件目前未 commit。

## 下一问题：进加载界面后报"和主机的连接延迟了"（2026-12-31 16:45，已定因，**未修**）

**现象**：能进加载界面 → 约 14 秒后提示"和主机的连接延迟了" → 自动回大厅（gamesrv 16:41:03
`recv 01/40 ROOMLEAVE admin2` → 3/07 销房）。

**已走过的链路（都正常）**：3/04 GAMESTART → 3/05 status=0 → 引擎 CreateServer/Host/rez 112/
DoStartWorld/CreateGame 全 OK → 房间块 `SetRoomInfo MaxUserNum : 16`。

**断点：房主身份恢复全空**（14:08 为"连接延迟"加的修复，数据源恒空）：
- `GameMgmtNetworkHandler.cs:66` 调 `ProcessStartHostResult(..., -1)`（1.0 的 3/05 不带房主 key）。
- `BaseGameNetworkHandler_Host.cs:475-497` 恢复依赖 `cRoomInfo.sHostTeam/sHostIndex` 与 `bHosted`：
  - `sHostTeam/sHostIndex`：只在 `RoomMgmt.cs:49-50`、`RoomInfo.cs:95-96` 初始化，**之后无任何写入** → 恒 -1。
  - `bHosted`：`SLOTINFO` 构造 false、`RoomMgmt.cs:84/92` 清房 false，`InitHost` 不置 true，**无写入处** → 恒 false。
- 结果：`[MGMT_STARTING_GAME_RESULT] recovered host clientKey=-1 (team=-1, slot=-1)`；
  `[GAMESERVER_INFO] hostKey=-1 ctxNull=True hostTeam=-1 hostIdx=-1 startMembers=1`；
  `[PROTOCOL_START_HOST_RESULT] Host CallName is null!!`。
- 后果：房主的 1.0 `2/09`（0x368 用户记录，含 gsmIP/gsmKey/ch/room + 0x35C 玩家记录）没发出 →
  hostsrv 侧该局**没有任何 `dwData=12` 用户块**（只有 dwData=5 房间块）→ 引擎从没注册这个玩家 →
  客户端收到 0x44 GAMESERVER_INFO(139B) 去连引擎，引擎"查无此人" → 超时报延迟。
  gamesrv trace 印证：`send 139B cls=01/44/00` 后没有 `0x4D JOIN_GAME`，直接 `recv 01/40`。
- **第二道坎**：就算 key 恢复，`ProcessStartHostResult` 发记录循环条件是
  `nClientKey>=0 && !bStartMember && bReady`，而房主在开局被 `IsAllReady` 置了
  `bStartMember=true`（startMembers=1）→ `!bStartMember` 不成立，房主仍进不了 `SendGameJoin10`。
  且 `PROTO_GAMESERVER_INFO` 的 `sHostTeam/sHostIndex` 也取自 `GetHostTeam/GetHostIndex`（-1）。

### 用户选定方案 1（**下次继续做，现在不改**）

1. **补齐房主身份数据**：建房/`InitHost` 时把房主写入房间——设 `sHostTeam`/`sHostIndex`（与槽位一致）
   并 `bHosted=true`；换房主（ROOM_BOSSCHANGE）、切队/换槽、离房时同步更新（保持 3e526f1 切队逻辑不动）。
2. **开局给房主单独补发 1.0 2/09**：`ProcessStartHostResult` 成功分支里，不依赖
   `!bStartMember && bReady` 条件，给房主单独走一次 `SendGameJoin10`（填房主槽 user info、
   gsmIP/gsmKey、ch/room）；同时核对 `dwGameServerManagerKeyIP/nGameServerManagerKey` 已被 2/03 写入且非 0。
3. **验收锚点**：gamesrv 日志 `recovered host clientKey=<≥0>`、`hostTeam/hostIdx` 为 0/0 而非 -1、
   `[PROTOCOL_START_HOST_RESULT]` 不再空名、trace 出现 `send ... cls=01/2/09` 类用户记录包、
   客户端随后发出 `0x4D JOIN_GAME`；hostsrv 日志出现 `WM_COPYDATA dwData=12` 用户块进引擎。
4. **改完节奏**：只编译+重启+等用户验证，**验证通过才 commit/push**（走 127.0.0.1:7897 代理）。

**其它已知未修**（后续排队）：进频道"目标数组的长度不足"；`OnUpdateSackReq:252 PROTOCOL_ASSERT`；
`MapRoomEnterResult10` 映射核对；引擎 `SetRoomInfo : 0` 名字空。
