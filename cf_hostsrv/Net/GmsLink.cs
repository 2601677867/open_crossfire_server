using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using cf_hostsrv.Config;
using cf_hostsrv.Log;
using cf_hostsrv.Manager;

namespace cf_hostsrv.Net
{
    /// <summary>
    ///     Control-plane link from the 1.0 GameServerManager (GSM role) to the GameMgmtServer
    ///     (cf_gms, First = 3 frames).
    ///     Outgoing: 3/00 CONNECT (0x18), 3/05 STARTING_GAME_RESULT (0x18), 3/0F HEARTBEAT (0),
    ///               3/11 ROOM_COUNT_CHANGED (0x10).
    ///     Incoming: 3/01 connect result (4), 3/04 GAMESTART (0x3B00), 3/07 DESTROY_ROOM (8),
    ///               3/0B GAMEJOIN (0x364), 3/0E USERDEAD (0xC), 3/0F heartbeat echo,
    ///               3/17 AIGACHA_RESULT (0xB4), 3/18 KICK_USER (0x18).
    ///     Frame: 0xF1 | u16 len | 03 | second | 00 | body[len] | 0xF2.
    /// </summary>
    internal sealed class CGmsLink
    {
        private const byte FIRST_GAMESERVER = 0x03;

        private const byte GSM_CONNECT = 0x00;
        private const byte GSM_CONNECT_RESULT = 0x01;
        private const byte GSM_GAMESTART = 0x04;
        private const byte GSM_STARTING_GAME_RESULT = 0x05;
        private const byte GSM_DESTROY_ROOM = 0x07;
        private const byte GSM_GAMEJOIN = 0x0B;
        private const byte GSM_USERDEAD = 0x0E;
        private const byte GSM_HEARTBEAT = 0x0F;
        private const byte GSM_ROOM_COUNT_CHANGED = 0x11;
        private const byte GSM_AIGACHA_RESULT = 0x17;
        private const byte GSM_KICK_USER = 0x18;

        private readonly CRoomTable m_pRoomTable;
        private readonly CServerAppHostBridge m_pHostBridge;   // null = pure-C# UDP mode (plan B / e2e)
        private readonly string m_szHost;
        private readonly int m_nPort;
        private readonly object m_pSendLock = new object();
        private readonly List<byte> m_pRecvBuf = new List<byte>();
        private readonly Dictionary<int, CRoomEntry> m_pPendingRooms = new Dictionary<int, CRoomEntry>(); // slot → last 3/04 entry
        private readonly object m_pPendingLock = new object();

        private TcpClient m_pClient;
        private NetworkStream m_pStream;
        private Thread m_pConnectThread;
        private Thread m_pHeartbeatThread;
        private volatile bool m_bRunning;
        private volatile bool m_bConnected;
        private volatile bool m_bRegistered;
        private long m_nLastRecvTick;

        public CGmsLink(CRoomTable pRoomTable, CServerAppHostBridge pHostBridge)
        {
            m_pRoomTable = pRoomTable;
            m_pHostBridge = pHostBridge;
            m_szHost = CServerConfig.GetMatchMakingServerAddr();
            m_nPort = CServerConfig.GetMatchMakingServerPort();
            if (pHostBridge != null)
            {
                pHostBridge.OnRoomBlockDone += OnRoomBlockDone;
                pHostBridge.OnUserBlockDone += OnUserBlockDone;
                pHostBridge.OnHostFailed += OnHostFailed;
            }
        }

        public bool IsConnected => m_bConnected;
        public bool IsRegistered => m_bRegistered;

        public void Start()
        {
            if (m_bRunning) return;
            m_bRunning = true;

            m_pConnectThread = new Thread(ConnectLoop)
            {
                IsBackground = true,
                Name = "GmsLinkConnect"
            };
            m_pConnectThread.Start();

            m_pHeartbeatThread = new Thread(HeartbeatLoop)
            {
                IsBackground = true,
                Name = "GmsLinkHeartbeat"
            };
            m_pHeartbeatThread.Start();
        }

        public void Stop()
        {
            m_bRunning = false;
            CloseSocket();
        }

        #region Socket lifecycle

        private void ConnectLoop()
        {
            var nReconnect = CServerConfig.GetReconnectIntervalMs();
            while (m_bRunning)
            {
                if (!TryConnect())
                {
                    SleepInterruptible(nReconnect);
                    continue;
                }

                try
                {
                    SendConnect();
                    RecvLoop();
                }
                catch (Exception e)
                {
                    if (m_bRunning) CServerLog.Error("[GMS] link error: {0}", e.Message);
                }
                finally
                {
                    CloseSocket();
                    m_bRegistered = false;
                }

                if (m_bRunning) SleepInterruptible(nReconnect);
            }
        }

        private bool TryConnect()
        {
            try
            {
                var pClient = new TcpClient();
                pClient.NoDelay = true;
                var pResult = pClient.BeginConnect(m_szHost, m_nPort, null, null);
                if (!pResult.AsyncWaitHandle.WaitOne(3000))
                {
                    try { pClient.Close(); } catch { }
                    CServerLog.Warn("[GMS] connect {0}:{1} timed out, retry in {2}ms", m_szHost, m_nPort,
                        CServerConfig.GetReconnectIntervalMs());
                    return false;
                }

                pClient.EndConnect(pResult);

                lock (m_pSendLock)
                {
                    m_pClient = pClient;
                    m_pStream = pClient.GetStream();
                    m_pStream.ReadTimeout = 1000;
                    m_bConnected = true;
                    m_pRecvBuf.Clear();
                    m_nLastRecvTick = Environment.TickCount;
                }

                CServerLog.Info("[GMS] connected to {0}:{1}", m_szHost, m_nPort);
                return true;
            }
            catch (Exception e)
            {
                CServerLog.Warn("[GMS] connect {0}:{1} failed: {2} (retry in {3}ms)", m_szHost, m_nPort, e.Message,
                    CServerConfig.GetReconnectIntervalMs());
                return false;
            }
        }

        private void CloseSocket()
        {
            lock (m_pSendLock)
            {
                m_bConnected = false;
                try { m_pStream?.Close(); } catch { }
                try { m_pClient?.Close(); } catch { }
                m_pStream = null;
                m_pClient = null;
            }
        }

        private void SleepInterruptible(int nMs)
        {
            var nEnd = Environment.TickCount + nMs;
            while (m_bRunning)
            {
                var nLeft = nEnd - Environment.TickCount;
                if (nLeft <= 0) break;
                Thread.Sleep(Math.Min(nLeft, 100));
            }
        }

        private void RecvLoop()
        {
            var buf = new byte[65536];
            while (m_bRunning)
            {
                int nRead;
                try
                {
                    nRead = m_pStream.Read(buf, 0, buf.Length);
                }
                catch (IOException)
                {
                    // ReadTimeout tick: fall through and check liveness / keep looping.
                    if (!IsLinkAlive()) break;
                    continue;
                }

                if (nRead <= 0) break;
                m_nLastRecvTick = Environment.TickCount;

                for (var i = 0; i < nRead; i++) m_pRecvBuf.Add(buf[i]);
                var frames = CPacketCodec.Extract(m_pRecvBuf);
                foreach (var frame in frames)
                {
                    try
                    {
                        OnFrame(frame);
                    }
                    catch (Exception e)
                    {
                        CServerLog.Error("[GMS] handle {0}/{1:X2} failed: {2}", frame.First, frame.Second, e.Message);
                    }
                }
            }

            CServerLog.Warn("[GMS] link to {0}:{1} closed", m_szHost, m_nPort);
        }

        private bool IsLinkAlive()
        {
            var nInterval = CServerConfig.GetHeartbeatIntervalMs();
            // GMS echoes 3/0F; three missed intervals means the link is dead.
            return unchecked(Environment.TickCount - (int) m_nLastRecvTick) < nInterval * 3;
        }

        private void HeartbeatLoop()
        {
            var nInterval = CServerConfig.GetHeartbeatIntervalMs();
            while (m_bRunning)
            {
                SleepInterruptible(nInterval);
                if (!m_bRunning) break;
                if (!m_bConnected) continue;
                if (!IsLinkAlive())
                {
                    CServerLog.Warn("[GMS] heartbeat timeout, dropping link");
                    CloseSocket();
                    continue;
                }

                SendFrame(GSM_HEARTBEAT, new byte[0]);
            }
        }

        #endregion

        #region Send

        private bool SendFrame(byte second, byte[] body)
        {
            var frame = CPacketCodec.Build(FIRST_GAMESERVER, second, 0, body ?? new byte[0]);
            lock (m_pSendLock)
            {
                if (!m_bConnected || m_pStream == null) return false;
                try
                {
                    m_pStream.Write(frame, 0, frame.Length);
                    return true;
                }
                catch (Exception e)
                {
                    CServerLog.Warn("[GMS] send 3/{0:X2} failed: {1}", second, e.Message);
                    return false;
                }
            }
        }

        private void SendConnect()
        {
            var body = new byte[0x18];
            var nFree = 0;
            int nNormal, nAi, nWave;
            m_pRoomTable.GetCounts(out nFree, out nNormal, out nAi, out nWave);
            var nSetting = CServerConfig.GetSettingRoomCount();

            CByteOrder.WriteU16(body, 0x00, 0);                            // dummy
            CByteOrder.WriteU16(body, 0x02, CServerConfig.GetGsmServerNumber());
            CByteOrder.WriteU32(body, 0x04, (uint) nFree);                 // remaining free rooms
            CByteOrder.WriteU32(body, 0x08, (uint) nSetting);              // setting room count
            CByteOrder.WriteU32(body, 0x0C, (uint) nNormal);               // normal play count
            CByteOrder.WriteU32(body, 0x10, (uint) nAi);                   // ai play count
            CByteOrder.WriteU32(body, 0x14, (uint) nWave);                 // wave play count

            SendFrame(GSM_CONNECT, body);
            CServerLog.Info("[GMS] 3/00 CONNECT sent: serverNumber={0} freeRooms={1} setting={2} play(normal={3}, ai={4}, wave={5})",
                CServerConfig.GetGsmServerNumber(), nFree, nSetting, nNormal, nAi, nWave);
        }

        private void SendStartingGameResult(uint nMatchKey, short nChannel, short nRoom, uint nGamePort,
            uint nGameAddr, uint nStatus)
        {
            var body = new byte[0x18];
            CByteOrder.WriteU32(body, 0x00, nMatchKey);
            CByteOrder.WriteU16(body, 0x04, (ushort) nChannel);
            CByteOrder.WriteU16(body, 0x06, (ushort) nRoom);
            CByteOrder.WriteU32(body, 0x08, nGamePort);
            CByteOrder.WriteU32(body, 0x0C, nGameAddr);
            CByteOrder.WriteU32(body, 0x10, nStatus);
            SendFrame(GSM_STARTING_GAME_RESULT, body);
            CServerLog.Info("[GMS] 3/05 STARTING_GAME_RESULT sent: matchKey={0} ch={1} room={2} port={3} addr=0x{4:X8} status={5}",
                nMatchKey, nChannel, nRoom, nGamePort, nGameAddr, nStatus);
        }

        public void SendRoomCounts()
        {
            if (!m_bConnected) return;
            var nFree = 0;
            int nNormal, nAi, nWave;
            m_pRoomTable.GetCounts(out nFree, out nNormal, out nAi, out nWave);

            var body = new byte[0x10];
            CByteOrder.WriteU32(body, 0x00, (uint) nFree);
            CByteOrder.WriteU32(body, 0x04, (uint) nNormal);
            CByteOrder.WriteU32(body, 0x08, (uint) nAi);
            CByteOrder.WriteU32(body, 0x0C, (uint) nWave);
            SendFrame(GSM_ROOM_COUNT_CHANGED, body);
            CServerLog.Debug("[GMS] 3/11 ROOM_COUNT_CHANGED sent: free={0} normal={1} ai={2} wave={3}",
                nFree, nNormal, nAi, nWave);
        }

        /// <summary>IPv4 in network byte order as the 1.0 GMS expects (inet_addr: 127.0.0.1 -> 0x0100007F).</summary>
        public static uint ToNetworkOrderIpv4(string szAddr)
        {
            IPAddress pAddr;
            if (!IPAddress.TryParse(szAddr, out pAddr)) return 0;
            var bytes = pAddr.GetAddressBytes();
            if (bytes.Length != 4) return 0;
            return (uint) (bytes[0] | (bytes[1] << 8) | (bytes[2] << 16) | (bytes[3] << 24));
        }

        #endregion

        #region Receive

        private void OnFrame(CFrame frame)
        {
            if (frame.First != FIRST_GAMESERVER)
            {
                CServerLog.Warn("[GMS] unexpected first class {0} (3/{1:X2}, len={2}) dropped", frame.First,
                    frame.Second, frame.Body.Length);
                return;
            }

            var body = frame.Body ?? new byte[0];
            switch (frame.Second)
            {
                case GSM_CONNECT_RESULT:
                    OnConnectResult(body);
                    break;
                case GSM_GAMESTART:
                    OnGameStart(body);
                    break;
                case GSM_DESTROY_ROOM:
                    OnDestroyRoom(body);
                    break;
                case GSM_GAMEJOIN:
                    OnGameJoin(body);
                    break;
                case GSM_USERDEAD:
                    OnUserDead(body);
                    break;
                case GSM_HEARTBEAT:
                    CServerLog.Debug("[GMS] 3/0F heartbeat echo (len={0})", body.Length);
                    break;
                case GSM_AIGACHA_RESULT:
                    if (m_pHostBridge != null && body.Length >= 0x10)
                    {
                        // Plan A: forward the 0xB4 AIGACHA payload (dwData=0x21). Routing slot is
                        // unknown for this frame; hand it to the first ready slot (original GSM
                        // broadcast behavior is not yet identified).
                        var gSlots = m_pHostBridge.ReadySlots();
                        if (gSlots.Count > 0)
                        {
                            var pData = new byte[Math.Min(body.Length, 0xB4)];
                            Buffer.BlockCopy(body, 0, pData, 0, pData.Length);
                            if (m_pHostBridge.ForwardAigacha(gSlots[0], pData))
                                CServerLog.Info("[GMS] 3/17 AIGACHA_RESULT forwarded to slot {0} cb={1}",
                                    gSlots[0], pData.Length);
                            else
                                CServerLog.Warn("[GMS] 3/17 forward to slot {0} failed", gSlots[0]);
                        }
                        else
                        {
                            CServerLog.Warn("[GMS] 3/17 AIGACHA_RESULT len={0} but no ready slot, dropped",
                                body.Length);
                        }
                    }
                    else
                    {
                        CServerLog.Info("[GMS] 3/17 AIGACHA_RESULT len={0} (no in-game session, dropped)",
                            body.Length);
                    }
                    break;
                case GSM_KICK_USER:
                    OnKickUser(body);
                    break;
                default:
                    CServerLog.Warn("[GMS] unhandled 3/{0:X2} len={1} dropped", frame.Second, body.Length);
                    break;
            }
        }

        private void OnConnectResult(byte[] body)
        {
            m_bRegistered = true;
            CServerLog.Info("[GMS] 3/01 connect result: {0}", body.Length >= 4 ? CByteOrder.ReadU32(body, 0).ToString() : "(short body)");
            SendRoomCounts();
        }

        private void OnGameStart(byte[] body)
        {
            // 3/04 body: i32 matchKey (MM server id) | 0x3AFC block.
            if (body.Length < 4 + CRoomEntry.START_BLOCK10_SIZE)
            {
                CServerLog.Error("[GMS] 3/04 GAMESTART too short: len={0}, expected {1}", body.Length,
                    4 + CRoomEntry.START_BLOCK10_SIZE);
                return;
            }

            var nMatchKey = CByteOrder.ReadU32(body, 0);
            var block = new byte[CRoomEntry.START_BLOCK10_SIZE];
            Buffer.BlockCopy(body, 4, block, 0, block.Length);

            var nChannel = CByteOrder.ReadU16(block, CRoomEntry.OFF_CHANNEL);
            var nRoom = CByteOrder.ReadU16(block, CRoomEntry.OFF_ROOM);
            var nMode = CByteOrder.ReadU32(block, CRoomEntry.OFF_MODE);
            CServerLog.Info("[GMS] 3/04 GAMESTART: matchKey={0} ch={1} room={2} map={3} mode=0x{4:X} maxUser={5} observerMax={6}",
                nMatchKey, nChannel, nRoom, CByteOrder.ReadU16(block, CRoomEntry.OFF_MAP), nMode,
                CByteOrder.ReadU16(block, CRoomEntry.OFF_ROOM_MAX_USER),
                CByteOrder.ReadU16(block, CRoomEntry.OFF_OBSERVER_MAX));

            var nNumSlots = CServerConfig.GetGameServerNum();
            var nSlot = m_pRoomTable.ChooseHostSlot(nNumSlots);
            var nPort = (uint) (CServerConfig.GetGameServerPortBase() + nSlot);
            var nAddr = ToNetworkOrderIpv4(CServerConfig.GetGameServerAddr());

            var entry = CRoomEntry.Parse(nMatchKey, block, nSlot, (int) nPort, nAddr);
            if (entry == null)
            {
                CServerLog.Error("[GMS] 3/04 GAMESTART parse failed, replying status=1");
                SendStartingGameResult(nMatchKey, (short) nChannel, (short) nRoom, 0, 0, 1);
                return;
            }

            CRoomEntry old;
            m_pRoomTable.TryAdd(entry, out old);
            if (old != null)
                CServerLog.Warn("[GMS] room ch={0} room={1} replaced (previous host slot {2}, {3} users)",
                    nChannel, nRoom, old.HostSlot, old.Users.Count);

            CServerLog.Info("[GMS] room created: {0}", entry.Describe());
            foreach (var u in entry.Users)
                CServerLog.Info("[GMS]   user usn={0} id={1} name={2} team={3} slot={4} observer={5} bot={6}",
                    u.Usn, u.UserId, u.CharName, u.Team, u.Slot, u.Observer, u.Bot);

            if (m_pHostBridge != null)
            {
                // Plan A: forward the 0x3AFC block via WM_COPYDATA (dwData=5) to the slot's
                // ServerAppHost. 3/05 STARTING_GAME_RESULT is deferred until the bridge reports
                // code=6 (original ServerApp 0x4059d9 room-done).
                lock (m_pPendingLock)
                {
                    m_pPendingRooms[nSlot] = entry;
                }
                if (!m_pHostBridge.ForwardRoomBlock(nSlot, block))
                {
                    CServerLog.Error("[GMS] 3/04 forward to slot {0} failed, replying status=1", nSlot);
                    SendStartingGameResult(nMatchKey, (short) nChannel, (short) nRoom, 0, 0, 1);
                }
            }
            else
            {
                // Pure-C# UDP clone mode: nothing else to hand over, reply immediately.
                SendStartingGameResult(nMatchKey, (short) nChannel, (short) nRoom, nPort, nAddr, 0);
            }
            SendRoomCounts();
        }

        /// <summary>Bridge callback (code=6): the engine accepted the room block — send 3/05.</summary>
        private void OnRoomBlockDone(int nSlot)
        {
            CRoomEntry entry;
            lock (m_pPendingLock)
            {
                if (!m_pPendingRooms.TryGetValue(nSlot, out entry)) return;
                m_pPendingRooms.Remove(nSlot);
            }
            SendStartingGameResult(entry.MatchKey, (short) entry.Channel, (short) entry.Room,
                (uint) entry.GamePort, entry.GameAddr, 0);
        }

        /// <summary>Bridge callback (code=0xD): the engine processed a user join block.</summary>
        private void OnUserBlockDone(int nSlot, uint nFirstDword)
        {
            // Original GSM logs the completion; no 3-frame reply is required for 3/0B.
        }

        /// <summary>Bridge callback (code=0x16): engine failure on a slot.</summary>
        private void OnHostFailed(int nSlot)
        {
            CRoomEntry entry;
            lock (m_pPendingLock)
            {
                if (!m_pPendingRooms.TryGetValue(nSlot, out entry)) return;
                m_pPendingRooms.Remove(nSlot);
            }
            CServerLog.Warn("[GMS] slot {0} engine failed; replying status=1 for ch={1} room={2}",
                nSlot, entry.Channel, entry.Room);
            SendStartingGameResult(entry.MatchKey, (short) entry.Channel, (short) entry.Room, 0, 0, 1);
        }

        private void OnDestroyRoom(byte[] body)
        {
            // 3/07 body: i32 mmServerId | u16 ch | u16 room.
            if (body.Length < 8)
            {
                CServerLog.Warn("[GMS] 3/07 DESTROY_ROOM short body len={0}", body.Length);
                return;
            }

            var nChannel = CByteOrder.ReadU16(body, 4);
            var nRoom = CByteOrder.ReadU16(body, 6);
            CRoomEntry removed;
            if (m_pRoomTable.Remove(nChannel, nRoom, out removed))
            {
                CServerLog.Info("[GMS] 3/07 DESTROY_ROOM ch={0} room={1} removed (was port {2}, {3} users)",
                    nChannel, nRoom, removed.GamePort, removed.Users.Count);

                // 方案 A：slot 上剩余房间为 0 时通知宿主回收进程（原版 1.0 一房一进程语义）；
                // 还有房间时仅软销毁（宿主 engine 保持运行，后续 3/04 复用同一实例）。
                var nSlot = removed.HostSlot;
                if (m_pHostBridge != null && nSlot >= 0)
                {
                    var nRemaining = 0;
                    foreach (var e in m_pRoomTable.Snapshot())
                        if (e.HostSlot == nSlot) nRemaining++;

                    if (nRemaining == 0)
                    {
                        CServerLog.Info(
                            "[GMS] slot {0} now idle (matchKey={1}), notifying host for reclaim", nSlot, removed.MatchKey);
                        if (!m_pHostBridge.ForwardDestroyRoom(nSlot, nChannel, nRoom, removed.MatchKey))
                            CServerLog.Warn("[GMS] slot {0} destroy notification failed (bridge unavailable)", nSlot);
                    }
                    else
                    {
                        CServerLog.Info(
                            "[GMS] slot {0} still hosts {1} room(s), soft destroy only (engine kept running)",
                            nSlot, nRemaining);
                    }
                }
            }
            else
                CServerLog.Warn("[GMS] 3/07 DESTROY_ROOM ch={0} room={1} not found", nChannel, nRoom);
            SendRoomCounts();
        }

        private void OnGameJoin(byte[] body)
        {
            // 3/0B body: i32 mmServerId | u16 ch | u16 room | user record (0x35C).
            if (body.Length < 8 + CRoomUser.USER_RECORD_SIZE)
            {
                CServerLog.Warn("[GMS] 3/0B GAMEJOIN short body len={0}", body.Length);
                return;
            }

            var nChannel = CByteOrder.ReadU16(body, 4);
            var nRoom = CByteOrder.ReadU16(body, 6);
            var user = CRoomUser.Parse(body, 8);
            if (user == null)
            {
                CServerLog.Warn("[GMS] 3/0B GAMEJOIN user record parse failed");
                return;
            }

            if (m_pRoomTable.AddOrUpdateUser(nChannel, nRoom, user))
                CServerLog.Info("[GMS] 3/0B GAMEJOIN ch={0} room={1} user usn={2} id={3} name={4} team={5} slot={6} clientKey={7}",
                    nChannel, nRoom, user.Usn, user.UserId, user.CharName, user.Team, user.Slot, user.ClientKey);
            else
                CServerLog.Warn("[GMS] 3/0B GAMEJOIN ch={0} room={1} usn={2} for unknown room (logged only)",
                    nChannel, nRoom, user.Usn);

            if (m_pHostBridge != null)
            {
                // Plan A: forward the 0x35C user record via WM_COPYDATA (dwData=0xC) to the room's
                // host slot. Completion is reported by the engine through code=0xD.
                CRoomEntry entry;
                if (m_pRoomTable.TryGet(nChannel, nRoom, out entry))
                {
                    var pUser = new byte[CRoomUser.USER_RECORD_SIZE];
                    Buffer.BlockCopy(body, 8, pUser, 0, pUser.Length);
                    if (!m_pHostBridge.ForwardUserBlock(entry.HostSlot, pUser))
                        CServerLog.Warn("[GMS] 3/0B forward to slot {0} failed", entry.HostSlot);
                }
                else
                {
                    CServerLog.Warn("[GMS] 3/0B no host slot for ch={0} room={1}, dropped", nChannel, nRoom);
                }
            }
        }

        private void OnUserDead(byte[] body)
        {
            // 3/0E body: i32 mmServerId | u16 ch | u16 room | u32 usn.
            if (body.Length < 0xC)
            {
                CServerLog.Warn("[GMS] 3/0E USERDEAD short body len={0}", body.Length);
                return;
            }

            CServerLog.Info("[GMS] 3/0E USERDEAD ch={0} room={1} usn={2}", CByteOrder.ReadU16(body, 4),
                CByteOrder.ReadU16(body, 6), CByteOrder.ReadU32(body, 8));
        }

        private void OnKickUser(byte[] body)
        {
            // 3/18 body: u32 matchKey | i16 ch | i16 room | u32 usn | u32 d | u8 team | u8 slot | u32 g.
            if (body.Length < 0x18)
            {
                CServerLog.Warn("[GMS] 3/18 KICK_USER short body len={0}", body.Length);
                return;
            }

            var nChannel = CByteOrder.ReadU16(body, 4);
            var nRoom = CByteOrder.ReadU16(body, 6);
            var nUsn = CByteOrder.ReadU32(body, 8);
            var bRemoved = m_pRoomTable.RemoveUser(nChannel, nRoom, nUsn);
            CServerLog.Info("[GMS] 3/18 KICK_USER ch={0} room={1} usn={2} team={3} slot={4} removed={5}",
                nChannel, nRoom, nUsn, body[0x10], body[0x11], bRemoved);
        }

        #endregion
    }
}
