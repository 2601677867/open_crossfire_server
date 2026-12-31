<a id="readme-top"></a>

<br />
<div align="center">
  <a href="https://github.com/2601677867/open_crossfire_server">
    <img src="img/title.png" alt="Logo" width="456" height="300">
  </a>

<h3 align="center">Open Crossfire Server</h3>

  <p align="center">
    A re-implementation of the CrossFire 1.0 server stack in C#, built on top of the IPGra 3.0 server
    framework, aiming for maximum compatibility with the 1.0 client and for bringing the original
    engine's game-host process back to life.
  </p>
</div>

[![Stargazers][stars-shield]][stars-url] [![Issues][issues-shield]][issues-url] [![project_license][license-shield]][license-url]

## 中文简介

本项目是基于 IPGra 服务器源码改造的 **CrossFire 1.0 服务端**：用 C# 重写了 1.0 客户端的登录、选服、
大厅/房间、对局管理协议，并通过自研的 `ServerAppHost` 主机进程重新加载原版 `server.dll` 引擎来跑实际对局。
目前**不再需要 SQL Server**（`MockDatabase=YES`，无数据库即可跑通登录/建房/开局），四端（gms / hostsrv /
gamesrv / loginsrv）+ ServerAppHost 均可在 Windows 上调试运行。仓库**不包含**任何游戏客户端、原版引擎
二进制或游戏资源，请自行按合法途径准备（见下方 Prerequisites 与 Legal Notice）。

当前进度与下一步见 [Status & Roadmap](#status--roadmap) 及开发日志 `ServerAppHost_进度暂存.md`。

## About This Project

The leaked CrossFire 1.0 server files are binaries plus a database: they are hard to extend, are tied
to Windows Server + SQL Server, and contain hard-coded limits. The IPGra team re-implemented the 3.0
protocol in C# and provided a clean framework; this project builds on that framework to re-implement
the **1.0** protocol and to restore the original engine's game-host path:

- four managed services (`cf_gms`, `cf_hostsrv`, `cf_gamesrv`, `cf_loginsrv`) — `.NET Framework 4.7.2`;
- a small launcher (`ServerAppHost`, `.NET Framework 4.0`, x86) that loads the native Windows engine
  (`server.dll` / `Object.dll`, LithTech-based) in-process and bridges it to `cf_hostsrv` over
  Win32 window messages (`HWND` + `WM_COPYDATA`);
- **no SQL Server required** in Debug: `cf_gamesrv` answers data queries from `MockData/*.csv`
  (`MockDatabase=YES`).

### What's in the box

| Path | Role | Default port(s) |
|---|---|---|
| `cf_gms/` | game management service: server registry, room-count broadcast, match/host orchestration (`3/xx` mgmt protocol) | TCP `14001` |
| `cf_hostsrv/` | game-host manager: launches `ServerAppHost.exe` per game slot (`12000..12004`), relays `3/04 GAMESTART` / `3/05` results | `12000..12004` (slots) |
| `cf_gamesrv/` | game/lobby service that the client talks to: login-to-game handshake (`0x01 MMCONNECT_RESULT`), rooms, slots, ready/team, game info | TCP `10009` |
| `cf_loginsrv/` | account/login and server list (client logs in here) | MGMT `13005`, LOGIN `13006` |
| `serverapp_host/` | `ServerAppHost.exe` (x86): loads `server.dll`, starts the world, talks to `cf_hostsrv` via HWND bridge | engine slot port |
| `Libs/` | shared libraries (`Commons`, `Network`, `Security`, `DBGWMGR`, …) | — |
| `build_*.py`, `serverapp_host/build.py` | Roslyn/Framework `csc` build scripts | — |
| `ServerAppHost_进度暂存.md` | running engineering notes / reverse-engineering findings (Chinese) | — |
| `ObjectDLL扩展方法论.md` | notes on extending the Object DLL layer (Chinese) | — |

```
                 CF 1.0 client
                   │         │
      login/list   │         │  lobby / rooms
                   ▼         ▼
        ┌────────────────┐  ┌────────────────┐
        │  cf_loginsrv   │  │  cf_gamesrv    │
        │ LOGIN  :13006  │  │       :10009   │
        │ MGMT   :13005  │  └───────┬────────┘
        └────────────────┘          │ 3/xx mgmt
                                    ▼
                             ┌─────────────┐
                             │   cf_gms    │  :14001
                             └──────┬──────┘
                                    │ 3/04 GAMESTART (dwData=5/12)
                             ┌──────▼─────────┐   HWND / WM_COPYDATA   ┌──────────────────┐
                             │   cf_hostsrv   │◀──────────────────────▶│  ServerAppHost   │
                             │  :12000..12004 │                        │  (x86, in-proc)  │
                             └────────────────┘                        │   server.dll     │
                                                                       └──────────────────┘
```

<!-- GETTING STARTED -->
## Getting Started

Everything here targets a **private, isolated lab network**. This repository ships **no game assets,
no client and no engine binaries** — you must supply your own legally obtained copies.

### Prerequisites

- **Windows 10/11 x64** — all services are Windows-only today (Win32 P/Invoke, HWND message bridge,
  `LoadLibraryA` of the engine). See [Linux / Wine](#linux--wine-portability-evaluation) for an
  unverified feasibility assessment.
- **.NET Framework 4.7.2** runtime (services) and **.NET Framework 4.0** runtime (x86, for
  `ServerAppHost`), plus their targeting packs / compilers.
- **.NET SDK** (the build scripts invoke Roslyn `csc` at the path hard-coded at the top of each
  `build_*.py`; adjust `ROSLYN_CSC` / `DOTNET` if your SDK version differs) and **Python 3**.
- **A legally obtained CrossFire 1.0 client** to test with.
- **Native game-host runtime** (not in repo; `.gitignore`d): `server.dll`, `Object.dll`,
  `MSVCP80.dll` / `MSVCR80.dll` and the rest of the engine DLL set, `*.fnt`, `Microsoft.VC80.*.manifest`,
  `bf000.lta`, engine ini files and the `rez/` archive tree (~4 GB, 112 `.rez`). Copy them into
  `cf_hostsrv/bin/Debug/` (see *Stage the game host*).
- **No database needed** for Debug: `cf_gamesrv/bin/Debug/ServerInfo.ini` sets `MockDatabase=YES`
  and reads `MockData/*.csv`.

### Build

```sh
# from the repository root
python build_hostsrv.py        # cf_hostsrv   -> cf_hostsrv/bin/Debug/cf_hostsrv.exe
python build_gamesrv.py        # cf_gamesrv   -> cf_gamesrv/bin/Debug/cf_gamesrv.exe
python build_loginsrv.py       # cf_loginsrv  -> cf_loginsrv/bin/Debug/cf_loginsrv.exe
python serverapp_host/build.py # ServerAppHost (x86) -> serverapp_host/ServerAppHost.exe

# cf_gms is a legacy csproj: build with Visual Studio / MSBuild
#   msbuild cf_gms/cf_gms.csproj /p:Configuration=Debug
# (a prebuilt cf_gms/bin/Debug/cf_gms.exe is tracked in the repo)
```

The build scripts produce **Debug** builds. That matters for `cf_gamesrv`: `Application.cs` marks
`StartProgram` `[Conditional("DEBUG")]` (console mode, with an `r` / `q` console loop) and
`StartService` `[Conditional("RELEASE")]` (Windows service). Run the Debug output from a console.

### Stage the game host (`cf_hostsrv/bin/Debug`)

`cf_hostsrv` launches `ServerAppHost.exe` from its own working directory
(`cf_hostsrv/bin/Debug/ServerAppHost.exe`), and `ServerAppHost` writes its bridge handshake file
(`gsm_bridge_hwnd_<port>.txt`) into the same directory it loads `server.dll` from. Therefore put
**everything in one directory**:

1. Copy `serverapp_host/ServerAppHost.exe` and `ServerAppHost.exe.config` to `cf_hostsrv/bin/Debug/`.
2. Copy your native runtime (`server.dll`, `Object.dll`, the VC80 runtimes, fonts, `.lta`, engine ini
   files and `rez/`) into `cf_hostsrv/bin/Debug/` as well, next to `ServerInfo.ini` from the repo.
   These files are excluded by `.gitignore` — never commit them.

### Configuration

Each service reads the `ServerInfo.ini` next to its own exe (`cf_hostsrv` also uses `Setting.ini`).
The important cross-service keys:

| Service | Key | Value (default lab) |
|---|---|---|
| `cf_gms` | `ServerInfo / ServerServiceForcePort` | `14001` (gamesrv + hostsrv connect here) |
| `cf_hostsrv` | `GameMgmt / GameServerPortBase`, `GameServerNum` | `12000`, `5` |
| `cf_hostsrv` | `GameMgmt / MatchMakingServerAddr:Port` | `127.0.0.1:14001` |
| `cf_gamesrv` | `ServerInfo / ServerServiceForcePort` | `10009` (client connects here) |
| `cf_gamesrv` | `ServerInfo / LoginMgmtIP:Port` | `127.0.0.1:13005` (must match loginsrv MGMT) |
| `cf_gamesrv` | `ServerInfo / MockDatabase` | `YES` (no SQL Server) |
| `cf_loginsrv` | `ServerInfo / ServerServiceForcePort` | `13005` → MGMT `13005`, LOGIN `13006` |
| `cf_loginsrv` | `ServerInfo / DebugGameServerIP:Port` | `127.0.0.1:10009` (must match gamesrv) |

`127.0.0.1` entries assume the client runs on the same machine; use the LAN address otherwise.

### Run

Run each service from its own `bin/Debug` directory (the exe resolves configs relative to itself).
A convenient background pattern that keeps stdin open and tees a log:

```sh
cd cf_gms/bin/Debug      && tail -f /dev/null | ./cf_gms.exe      | tee /tmp/gms_run.log &
cd cf_hostsrv/bin/Debug  && tail -f /dev/null | ./cf_hostsrv.exe  | tee /tmp/hostsrv_run.log &
cd cf_gamesrv/bin/Debug  && tail -f /dev/null | ./cf_gamesrv.exe  | tee /tmp/gamesrv_run.log &
cd cf_loginsrv/bin/Debug && tail -f /dev/null | ./cf_loginsrv.exe | tee /tmp/loginsrv_run.log &
```

Order: bring up `cf_gms` first, then the other three (they reconnect until their peers are up).
`cf_gamesrv`'s Debug console accepts `r` (dump room info) and `q` (quit); an EOF on stdin shuts it
down too. Point the 1.0 client at the login service `127.0.0.1:13006`.

### Verify (log anchors)

- `cf_gms`: `3/0F` heartbeat echo, `3/11 ROOM_COUNT_CHANGED`.
- `cf_loginsrv`: `3/01 connect result: 0`.
- `cf_gamesrv`: `GMS0 Connected`; on login `[MMCONNECT] result name@0xC8 = '<nick>'`; on room create
  `[BCAST10] second=86 sender=-1 ...` and `[ROOM_BOSSCHANGE] ch=.. room=.. team=.. slot=..`.
- `cf_hostsrv`: `[Bridge] slot 0: launching ...\ServerAppHost.exe port=12000` followed by
  `bridge hwnd=... ready`; in `cf_hostsrv/bin/Debug/host_engine.log`:
  `CreateServer rc=0`, `engine ready (0x13)`, `rez 包数量 = 112`, `DoStartWorld`.

<!-- ROADMAP -->
## Status & Roadmap

Working today (Debug build, 1.0 client):

- [x] Login, server list, lobby, room create/join/leave, ready, team switching (`3e526f1`).
- [x] Host UI switches from the ready-only `NORMALMENU` to `HOSTMENU` with **Start Game**:
      server sends `0x4F ROOM_BOSSCHANGE` after room create/enter (`612c0db`) and the client
      nickname in `0x01 MMCONNECT_RESULT +0xC8` (`49098bf`).
- [x] Start Game → `cf_gms 3/04 GAMESTART` → `cf_hostsrv` launches `ServerAppHost` →
      native engine boots (`3/05 status=0`, `engine ready`), client reaches the loading screen.
- [ ] **In-game entry** (current blocker): the room-host identity recovery in
      `ProcessStartHostResult` has no data (`sHostTeam/sHostIndex` stay `-1`, `bHosted` stays
      `false`), so the host's 1.0 `2/09` player record is never sent, the engine never registers
      the player and the client reports *"connection to the host is delayed"*. Root cause and the
      chosen fix (plan 1) are written up in `ServerAppHost_进度暂存.md`; **not implemented yet**.
- [ ] Follow-ups: channel-enter "目标数组的长度不足" (array length), `OnUpdateSackReq:252`
      `PROTOCOL_ASSERT`, `MapRoomEnterResult10` field mapping, engine `SetRoomInfo` empty name.
- [ ] Linux / Wine portability (evaluation only — no port exists).

See [open issues](https://github.com/2601677867/open_crossfire_server/issues) for the full list.

### Linux / Wine portability (evaluation)

Difficulty: **medium-high (3.5 / 5)**. The four C# services are pure managed code and could be
moved to .NET 8 (≈53 P/Invoke sites total, mostly replaceable; `cf_hostsrv`'s HWND/`WM_COPYDATA`
bridge would have to become a socket bridge if it leaves Windows). The hard blocker is the native
`server.dll` engine (x86, imports only `WINMM/KERNEL32/USER32/ole32/MSVCP80/MSVCR80/WS2_32`, no
Direct3D): it cannot run natively on Linux and needs 32-bit Wine or a Windows sidecar. Most
practical route: `cf_gms`/`cf_gamesrv`/`cf_loginsrv` on .NET 8 Linux, and
`cf_hostsrv + ServerAppHost + server.dll` kept together under Wine/Windows. No Linux support is
implemented in this repository.

<!-- CONTRIBUTING -->
## Contributing

Contributions are welcome. Fork the project, create a feature branch, commit your changes and open
a pull request (or open an issue tagged `enhancement`).

1. Fork the Project
2. Create your Feature Branch (`git checkout -b feature/AmazingFeature`)
3. Commit your Changes (`git commit -m 'Add some AmazingFeature'`)
4. Push to the Branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

### Top contributors

<a href="https://github.com/2601677867/open_crossfire_server/graphs/contributors">
  <img src="https://contrib.rocks/image?repo=2601677867/open_crossfire_server" alt="contrib.rocks image" />
</a>

<!-- LICENSE -->
## Legal Notice

This repository is an **independent, educational re-implementation of a game-server wire protocol,
created for interoperability research and study only**. It is **not** affiliated with, authorized,
sponsored, or endorsed by the developer of CrossFire or by any publisher/operator in any region.

This project **does not contain, link to, or distribute** any third-party copyrighted material —
including the game client, executables or DLLs, art/audio assets (`.rez`, `.ltc`, `.msz`), server
binaries, database scripts, configuration files, or any leaked/non-public source code. Users must
obtain those materials through their own lawful means. All trademarks and product names belong to
their respective owners and are referenced here only to identify the research target.

**No commercial use.** Do not operate, host, monetize, bundle, or resell this software. Do not use it
to circumvent anti-cheat mechanisms or to interfere with any live/production service. Offline,
self-hosted, isolated lab environments only. The software is provided **AS IS**, without warranty of
any kind; all risk lies with the user, and the authors accept no liability for any damages or legal
consequences. Reverse-engineering legality varies by jurisdiction — verify your local laws first.
Rights holders may contact the repository owner and the material in question will be removed promptly.

## License & Acknowledgments

This open-source project is licensed under the GNU GPLv3. Thanks to the talented people at the IPGra
team (especially RedK): without the 3.0 framework built on IPGra's reverse-engineering work, this
1.0 re-implementation would never have been possible. Kudos to you all.

## Contact

Open an issue at [github.com/2601677867/open_crossfire_server/issues](https://github.com/2601677867/open_crossfire_server/issues).

<!-- MARKDOWN LINKS & IMAGES -->
[stars-shield]: https://img.shields.io/github/stars/2601677867/open_crossfire_server.svg?style=for-the-badge
[stars-url]: https://github.com/2601677867/open_crossfire_server/stargazers
[issues-shield]: https://img.shields.io/github/issues/2601677867/open_crossfire_server.svg?style=for-the-badge
[issues-url]: https://github.com/2601677867/open_crossfire_server/issues
[license-shield]: https://img.shields.io/github/license/2601677867/open_crossfire_server.svg?style=for-the-badge
[license-url]: https://github.com/2601677867/open_crossfire_server#license--acknowledgments
