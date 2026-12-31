# ObjectDLL 扩展方法论

> 状态：**调研完成，暂缓实施**（2026-12-31）
> 前置依赖：全链路实测（创建房间→进入游戏）打通后启动
> 适用版本：菲律宾版 2013-07-03 官方构建（crossfire.exe / Object.dll / MiniObject.dll / CShell.dll 同批编译）

---

## 0. 一句话结论

LithTech 引擎的游戏逻辑层**本身就是 DLL 插件式架构**（`ObjectDLLSetup` 单导出 + C++ 虚表接口），但**没有**"旁边挂一个 DLL 就能当插件"的运行时加载机制。扩展路径有且只有两条：**顶名替换** 或 **进程内 Inline Hook**。本团队选定的实施形态是后者，且由 SAH（ServerAppHost）自己加载 hook 模块——无跨进程注入。

---

## 1. 引擎架构事实（已静态验证）

### 1.1 游戏 DLL 加载器（客户端 crossfire.exe，VA 0x631C40）

```asm
LoadGameDLLEx(file, flag, ...):
    hModule = LoadLibrary(file)                    ; DLL 名由调用方传参
    pSetup  = GetProcAddress(hModule, "ObjectDLLSetup")   ; 唯一查找的导出
    if (!pSetup) { FreeLibrary; return 1 }         ; 错误码 LT_INVALIDOBJECTDLL (0x36)
    ret = pSetup(&ILTServer_container, [0x6E6E78]) ; 引擎把 ILTServer 注入游戏 DLL
```

### 1.2 双实现切换（调用方 VA 0x5FB0A0）

```asm
if (flag != 0)  → 加载 "miniobject.dll"   ; 字面量 @0x694F90（官方精简第二实现）
else            → 加载 "object.dll"       ; 字面量 @0x694FA0（完整实现）
```

**官方自己换游戏 DLL 的方式就是顶名替换**——这证明接口边界稳定，但也证明引擎不扫描、不枚举、不加载文件名之外的任何游戏 DLL。

### 1.3 接口约定

- Object.dll 导出表仅 3 个函数：`ObjectDLLSetup` / `SetMasterDatabase` / `IsDebugMode`
- 引擎宿主持有 `ILTServer`（引擎服务接口），游戏 DLL 实现 `IServerShell`
- exe 内嵌字符串 `ILTServer.Default` / `IServerShell.Default`（LithTech 标准三层）
- 分工：**Object.dll = 引擎对象/实体/模式逻辑**；CShell.dll = 客户端 UI Shell；server.dll = 服务端 ServerShell

### 1.4 权威判定端

模式胜负、伤害结算的权威端在**服务端 object.dll**。客户端 Object.dll 只做表现层。改玩法必改服务端，客户端可后置。

---

## 2. 模式系统结构（客户端 Object.dll 已定位，ImageBase 0x10000000）

模式系统是 **"GP bute 属性名驱动 + CRoundEndEvent 事件子类"** 架构，不是大 switch。

### 2.1 模式族谱（GPInfo* 注册名全景）

| 注册名 | 模式 | 备注 |
|---|---|---|
| GPInfoTeamDeathMatch | 团队竞技（TDM，重生制） | |
| GPInfoTeamMatch | 回合制团队战 | |
| GPInfoDeathMatch | 个人竞技 | |
| GPInfoGhostMatch | 幽灵模式 | |
| GPInfoNanoMatch | 生化狂潮（感染 PVE） | |
| GPInfoNano3Match / GPInfoNano4Match | 生化狂潮 3 / 4 | cvar `USE_NANO3_MODE` / `USE_NANO4_MODE` |
| GPInfoAIMatch | AI 人机（PVE 波次 + Boss 挑战回合） | cvar `USE_AI_MODE` |

"挑战模式"在该构建中**不是独立注册模式**，是 AI 模式框架下由 `CRoundEndEventBoss` 驱动的 Boss 玩法。

### 2.2 CRoundEndEvent 事件类族

```
IRoundEndEvent (接口, BCD @0x101A1270)
 ├─ CRoundEndEventC4               (爆破)
 ├─ CRoundEndEventDeathMatch       (个人)
 ├─ CRoundEndEventTeamDeathMatch   (TDM)   TD @0x101C49F4, BCD @0x101A1460/0x101A1484
 ├─ CRoundEndEventHidden           (幽灵)
 ├─ CRoundEndEventBoss             (AI 模式 Boss 回合)
 ├─ RoundEndEventAI                (AI 模式普通波次回合，无 C 前缀=后批次代码)
 ├─ RoundEndEventEscape            (突围模式，同上)
 ├─ CRoundEndEventTutorial / TrainingWeapon
```

### 2.3 关键地址速查（客户端 Object.dll）

| 内容 | VA |
|---|---|
| GP bute 参数装载函数（逐模式 push "GPInfo*" → 属性查找 → 灌入全局结构） | 0x10040240 起 |
| GPInfoTeamDeathMatch 灌入分支 | 0x100402C0（字符串 @0x10187408） |
| 全局 GP 配置结构 | 0x101CBE98 |
| bute 属性按名查找（strcmp 遍历树） | 0x10142B10 / 0x10142F40 |
| `RandomRespawnTeamDeathMatch` 属性读取 | 引用 @0x10045BE2（串 @0x10187B8C），上下文为 0x818 字节/对象的重生管理器对象池 |
| 战绩构建（GPInfoTeamDeathMatch + 2ndPlace 等名次字段） | 0x100409E4 |
| 经验结算（EPInfoTeamDeathMatch） | 0x3CA62 |

**服务端 object.dll 同名锚点（`GPInfo*` / `RandomRespawn*` / RTTI 类名 / `GAMEPROTO_CS_*`）可用完全相同的手法定位，地址另测，标注为 `0x<ADDR>`。**

---

## 3. 案例目标：挑战模式（AI 模式）启用友伤

需求：AI/PVE 模式下玩家可以打死玩家（默认无友伤）。

判定权链路：

```
客户端发 GAMEPROTO_CS_DAMAGE / GAMEPROTO_CS_DAMAGE_CALCULATION_RESULT
→ 服务端验证 → 服务端伤害计算（此处有同队判定分支，友伤被掐死于此）
→ 广播结果 → 客户端表现
```

AI 模式下全部真人玩家同阵营，"凶手"即服务端伤害链中的同队判定分支。

---

## 4. 方案 A：Inline Hook（已选定核心方案）

### 阶段 1：服务端 object.dll 建立锚点（纯静态）

三类锚点，复用客户端定位手法：

| 锚点 | 目标 |
|---|---|
| 协议字符串 | `GAMEPROTO_CS_DAMAGE*` handler 注册表 |
| bute 属性名 | `FriendlyFire` / `FF` / `TeamKill` / `Friendly`——**优先确认友伤是否本来就是 GP 参数**（爆破模式原生支持友伤开关，参数链大概率存在） |
| RTTI 类名 | `CDamage*` / `CWeaponDamage*` 类族、AI 模式规则类成员函数 |

若阶段 1 找到 FriendlyFire 型 bute 属性，全程简化为 3A。

### 阶段 2：定位友方判定分支

三种可能形态：

```
形态 a: 读 GP 配置字段 → cmp [bute+off], 0 / je skip（参数控制）
形态 b: 纯硬编码同队比较 → cmp teamA, teamB / je 忽略伤害
形态 c: AI 模式专属路径——玩家打 NPC 与玩家打玩家共用伤害函数，
        以"目标是否真人 / team-id 语义"分层区分
```

铁律：**patch 绝不碰"玩家打 NPC"主干**（挑战模式的命根子），只动同队真人互伤分支。定位时用伤害来源（NPC/玩家）区分点做分界标记。

### 阶段 3：改法三选一

| 编号 | 方法 | 适用 | 风险 |
|---|---|---|---|
| 3A | 改 GP bute（.ltc 配置值）或 hook GP 加载器灌入点强制写 1 | 形态 a | 零字节 patch，最低 |
| 3B | hook 同队比较函数（`IsFriendly` 类）：目标为 NPC 走原逻辑，目标为真人恒返回非友方 | 形态 b | 低，AI 主干零触碰 |
| 3C | 伤害归属计算后、ApplyDamage 前插 minihook：`if (victim 是真人 && AI 模式) 走完整伤害路径` | 形态 c | 中，需完整理解伤害链分层 |

patch 点表格式：`0x<ADDR> | ORIG | PATCH | EFFECT`（地址实测后填）。

### 阶段 4：连带系统核对清单

1. **击杀归属**：`TeamKill` 分类是否会触发惩罚/踢人逻辑
2. **积分污染**：确认玩家击杀不进 `KillNpc` 计分通道、不破坏结算
3. **复活链**：AI 模式死亡可能走"等下一波"而非计分重生，确认真人互杀后不卡死
4. **客户端表现**：客户端预测层对友方目标可能默认命中无效化；实测有问题再用同款锚点做对称 patch（后置）
5. **反作弊面**：~~FWatcher 校验~~ ——**已排雷（见 §6），全绿**
6. 补充：`LPAnti-cheating.dll`（私服启动器组件，含 `ReadProcessMemory`/`Module32*` 扫描）只跑在 CF_Launcher 客户端启动链，不在 SAH 服务端链路；若实测时用该启动器连服，hook DLL 会出现在其模块枚举中，届时确认其比对逻辑（大概率仅黑名单匹配）再决定是否伪装模块名

### 阶段 5：验证顺序

1. 无头验证：用 cf_gms→cf_hostsrv 链路伪造 `GAMEPROTO_CS_DAMAGE` 包，log 侧确认伤害路径放行
2. 双开实测：两账号同挑战房，A 打 B，验证掉血/死亡/复活/结算四步
3. 回归：A 打 NPC 伤害与改前一致（主干无回归）

---

## 5. 方案 B：SAH 加载器（已确定的实施形态）

### 5.1 核心事实

SAH（ServerAppHost，C# 重写版）替代原版 ServerApp.exe，**object.dll 就加载在 SAH 自己进程内**：

```
原版链路：ServerApp.exe 进程 = 引擎核心 + server.dll + object.dll
我们链路：ServerAppHost.exe 进程 = 引擎核心 + server.dll + object.dll（P/Invoke 加载同一批 DLL）
```

**不存在跨进程注入**。hook 模块加载 = SAH 启动序列里一句 `LoadLibrary`。

### 5.2 SAH 侧改动（预计 < 20 行）

启动序列插入时机：

```
SAH 启动：
  LoadLibrary(引擎 DLLs...)              ← 现有代码
  LoadLibrary("cf_ff_hook.dll")           ← 新增（配置项控制开关 + 路径）
  [hook.dll DllMain：定位 object.dll 模块基址 → 特征码/导出定位 → 装 inline hook]
  引擎初始化 / 房间创建                    ← hook 已就位
```

### 5.3 生命周期

- 一房一进程模型天然闭环：slot 空回收进程（`Process.Kill()`）→ 下个房间重拉 SAH → DllMain 重跑 → hook 重装
- hook 崩溃只死本房进程，与现有 `[VEH]` 崩溃日志通道复用
- hook 本体建议 **native C/C++ DLL**（trampoline/指令长度修正工具链最稳），SAH 只负责 LoadLibrary + 版本握手

### 5.4 与方案 A 的关系

方案 B 是方案 A 的**宿主形态**（hook 代码的装载方式），3A/3B/3C 是 hook 内容。两者组合使用；SAH 加载器同时兼容未来其它 hook 模块（不止友伤）。

---

## 6. 反作弊排雷结论（已完成）

| 组件 | 结论 | 证据 |
|---|---|---|
| FWatcher.dll | **零威胁** | ① 导入表无任何进程内存原语（无 ReadProcessMemory/OpenProcess/VirtualProtect/Toolhelp32），只有 `ReadDirectoryChangesW`+IOCP 文件监视 + `CreateFileA/ReadFile` 算文件 checksum + `URLDownloadToFileA` 自动重下；② crossfire.exe/CShell.dll/Object.dll 对其**零引用**（死文件）；③ 服务端目录不存在该文件 |
| LPAnti-cheating.dll | 不在服务端链路 | PDB `CF_Launcher`，跑在客户端启动器链；含 `OpenProcess/ReadProcessMemory/Module32*/TerminateProcess` 扫描套件，仅实测用 CF_Launcher 连服时需关注 |
| Themida 壳 | 仅客户端 EXE 引导 | 服务端 object.dll / server.dll 明文 |

**运行时 hook 不改任何文件，FWatcher 式文件校验天然免疫；其内存校验路径经查不存在。**

---

## 7. 备选路径备忘（未选定）

| 路径 | 说明 | 未选原因 |
|---|---|---|
| 顶名替换 Proxy DLL | 自写 DLL 改名 object.dll，导出 `ObjectDLLSetup` 转发真实现，选择性覆盖 IServerShell 虚表 | 需先摸清数百个虚函数的 vtable 布局，前置工程大；且触发 FWatcher 式文件变更类风险面（虽然 FWatcher 已排雷，形态上仍需换文件名+转发链） |
| bute/参数层改动 | 只改 rez 里 .ltc 配置 | 覆盖不了行为级改动（友伤若是硬编码则无效），作为 3A 子选项保留 |
| ClientFx.fxd 插件系统 | LithTech FX 特效插件（.fxd 本体是改扩展名的 PE DLL） | 只管视觉特效，与模式逻辑无关，排除 |

---

## 8. 开工检查单（解除暂缓时逐项过）

- [ ] 全链路实测通过（前置依赖）
- [ ] 服务端 object.dll 定位脚本就绪（复用客户端锚点法）
- [ ] 阶段 1 完成：确认友伤是 bute 参数还是硬编码
- [ ] SAH 启动序列加 hook 加载点 + 配置开关
- [ ] hook DLL 骨架（DllMain + 目标模块基址解析 + 日志通道）
- [ ] 阶段 4 清单逐项验证
- [ ] 文档同步更新实测地址

---

## 9. 附录：Object.dll 删减/半成品机制考古（2026-12-31 调研）

对客户端 Object.dll 做死代码扫描（cvar 开关空洞 / RTTI 差集 / 协议族孤儿 / rez 包比对），发现以下被删减或未上线的机制。**Tango 系统是"新增模式"路线的最大金矿。**

### 9.1 Tango 占领/破坏系统（最重磅半成品，内部代号"Tango"）

引擎对象层**完整实现**，模式封装层**被砍**：

- 完整协议族：`GAMEPROTO_SC_CREATE_TANGO` / `DOMINATED_TANGO` / `START_TANGO_DOMINATION` / `PAUSE_TANGO_DOMINATION` / `MSG_SC_TANGO_HP_RESET` / `TANGO_JOIN_INFO` / `TANGO_PAUSE_DESTORY` / `TANGO_CANCE_DESTORY` / `TANGO_DOMINATION_DESTROYED` / `TANGO_DOMINATION_DESTORY` / `TANGO_DOMINATED` / `TANGO_CANCEL_DOMINATION`
- 实体与 AI：`CTangoVolume`（场景目标物体积实体）+ 守卫 NPC 状态机 `DominationCreepState` / `DestoryCreepState` / `IdleCreepState` / `ScoreCreepState`
- cvar 开关：`USE_DOMINATION` / `USE_TANGO_DOMINATION` / `USE_DESTORY`
- 调试日志串：`DominationTime = %f AddTime = %f MemberCount = %d BonusRatio = %f`
- 缺失面：无 GPInfo/EPInfo 注册、无 `CRoundEndEventTango`、无模式号——**没有模式层封装**
- 语义：场景内放置可占领（Domination）或可摧毁（Destory）的目标物，NPC 带守卫状态机——即后来"占领/阵地模式"的前身

**价值：做"新增模式"时，Tango 是现成的机制骨架——hook 模式注册点把它包装成新模式，比从零实现省一个数量级。**

### 9.2 Wave AI 战斗框架（在用，且存在脚本层）

- 类族：`Wave_State` / `WaveController` / `WaveFormationState` / `WaveCoverAttack` / `WaveCoverMove` / `WaveLastStandAttack` / `WaveAIPath` / `WaveAIStun` / `WaveMoveState` / `WaveGameInfo` / `AIServerObject_Wave` / `WaveVolume` / `CCReepVolume`
- 协议：`GAMEPROTO_SC_WAVE_AI_ADD/DIE/FIRE/POSVEL`、`MSG_SC_WAVE_RESPAWN`
- **内嵌 Squirrel 3.0.2 stable VM + Sqrat 绑定库**（`Sqrat::TableBase/RootTable/Object/Exception`），Wave AI 行为类即 Sqrat 绑定对象
- rez 包内无 .nut 脚本文件 → 脚本经 `sq_compilebuffer` 内存编译（`unnamedbuffer` 编译名 @引用 0x15C886，编译包装函数 0x1015C810 孪生对）
- **扩展金矿（第二扩展面）：hook compilebuffer 入口可注入自定义 Squirrel 脚本改 AI 行为，无需碰 native 伤害链**

### 9.3 Hidden 隐身模式（孤儿模式，状态待验证）

- 有模式层类：`CRoundEndEventHidden`（RoundEndEvent 子类齐全）
- 独立协议：`GAMEPROTO_SC_HIDDENTEAMINDEX`（独立队伍索引）
- 专属外挂检测：`CHiddenHackOption` / `HiddenHackInfo_t`（**为该模式专门写的透视检测**）
- 缺：无 GPInfo 注册。与在用的幽灵模式（`GPInfoGhostMatch`）是两套独立体系

### 9.4 Nano2 整代缺失

- `GPInfoNanoMatch / Nano3Match / Nano4Match` 齐（Nano4 缺 EPInfo 结算段）
- `USE_NANO3_MODE / USE_NANO4_MODE` 存在，**无 NANO2**——生化狂潮 2 整代被跳过

### 9.5 其它机制残骸

| 机制 | 证据 |
|---|---|
| 直升机载具 | `CargoHelicopter` / `GAMEPROTO_SC_NJ_CARGO_HELICOPTER` |
| 可破坏场景目标 | `AIDropBoxDestroyZone` / `GAMEPROTO_SC_DROPBOX_DESTROYZONE` / `DESTROY_DISTRIBUTIONBOX` |
| Boss 弱点部位破坏 | `GAMEPROTO_SC_PASSIVEWEAKNESS_DESTORY_REQ` + `AIZumatopBossBreakableIndex`（Boss 内部代号 Zuma） |
| PVE 任务系统 | `GAMEPROTO_SC_MISSIONSTATE` |
| 架设机枪 | cvar `USE_MOUNTED_WEAPON_REQ/ACK` + `GAMEPROTO_CS_MOUNTED_WEAPON_*` 协议族 |
| 教学/训练武器模式 | `CRoundEndEventTutorial` / `CRoundEndEventTrainingWeapon`（rez 根有 tutorial.ini，完整） |

### 9.6 对扩展路线的影响

1. "新增模式"优先评估 **Tango 包装路线**：机制层现成，只需模式注册层 hook（GP 加载器 + 模式号分配 + RoundEndEvent 事件类）
2. AI 行为改动评估 **Squirrel 注入路线**（§9.2），与 native inline hook（§4/§5）并列为第三扩展面
3. 友伤方案（§4）不受影响，独立推进

---

## 11. 附录：生化母体选取机制考古（2026-12-31 静态深挖）

### 11.1 已定案的事实

| 项 | 结论 | 证据地址（服务端 Object.dll, ImageBase 0x10000000） |
|---|---|---|
| 种子来源 | 全部 11 处 srand = `time(NULL)`（_time32/_time64），无花活 | srand IAT 0x1017C29C 调用点全量反汇编 |
| 随机源 | CRT rand (MSVC LCG)，33 个调用点，无 `rand()%玩家数` 直接形态 | IAT 0x1017C190 |
| 母体配比 | `玩家数 / 3`（0x2AAAAAAB 魔数除法），无资格判定 | 0x1009D0EB / 0x1009D60C |
| 生化主控类 | vtable 0x1018B92C，构造 0x1009AEC0（唯一）、析构 0x1009B280、回合数据重建 0x1009B990 | 全库引用扫描 |
| 主控对象字段 | 玩家列表 vector@0xE14(字段@0xE18)，配比源数组 vector@0xDD0(字段@0xDD4)/@0xDFC(字段@0xE00) | 构造/析构/配比三方交叉 |
| NANOGHOST 消息 | `MSG_SC_NANOGHOST_INDEX` 名表三份平行（0x101B7CBC/0x101BA7FC/0x101BBA7C），推算枚举 ID≈111，无编译期常量引用 | 消息名表全 dump |
| 判定权 | 100% 服务端（全 SC 方向消息），客户端无选取代码 | 协议族分析 |

### 11.2 语义陷阱记录（后来者避坑）

1. **0x100CE8B0 统计函数不是选母体**：形态是"遍历玩家→按 0x1005A470 返回的类目计数→从非零类目随机抽"，被 0x100CFD07 调用，属独立子系统。
2. **+0xDD4 偏移双类冲突**：生化主控类里是 vector 字段（@0xDD0 头），0x100A1DD0 所在类里是 float 坐标（fld/fucompp）——同名偏移分属不同对象，禁止跨类混用证据。
3. **0x10002090/0x10099D70 是 vector 拷贝**（memcpy IAT 0x1017C26C），不是洗牌。
4. 0x1009204D（%10001）/0x100944B2（奇偶）是概率判定，与选人无关。

### 11.3 未破：选取赋值最后一跳

配比循环从 vector@0xDD4/@0xE00 按序取元素，但这两个 vector 的**运行时填充代码未定位**（构造置零/析构释放/配比读取之外全库无写入引用）。可能路径：容器封装层间接写（insert/assign this 由寄存器计算）、或枚举值运行时派发。静态成本收益比已倒挂，转实测。

### 11.4 实测定案清单（hook 10 分钟结案）

```
断点1：0x1009D123（配比循环读取 &A[edi] 处）
       → 吐出 [esi+0xDD4]/[esi+0xE00] 数组内容 + edi 递增序列
断点2：0x1009B990（回合数据重建函数入口）
       → 观察玩家列表 vector@0xE18 快照与三路拷贝目标
回溯项：两断点的调用栈回溯至填充函数（首次命中时数组必为空→填充发生在其后一次进入前）
顺带项：srand 实际种子值（验证 time(NULL) 推演）、rand 消耗次数
```

结论预填：无任何资格排除证据；全员等概率 + 人数/3 配比 + 均匀随机抽取。
