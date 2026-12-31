using System;
using cf_gms.Log;
using cf_gms.Manager;
using cf_gms.Packet;
using cf_gms.Socket;
using Commons.Native;
using Network.Server;

using static cf_gms.Packet.CGmsProtocol;

namespace cf_gms.NetworkHandler
{
    /// <summary>
    ///     Protocol dispatcher and all business handlers of GameMgmtServer.exe.
    ///     Replaces CGameNetworkHandler::OnNetworkMsg (0x4174C0), OnAccept (0x403700) and the
    ///     disconnect handler OnDisconnect (0x417600). Every handler mirrors the original x86
    ///     field offsets / log strings documented in GameMgmtServer_网络协议组件_深度逆向.md.
    /// </summary>
    public class CGameNetworkHandler : CBaseNetworkHandler
    {
        #region Helpers

        private static CGmsUserContext GetContext(int pktKey)
        {
            var mgr = CMainServer.GetNetworkManager();
            return mgr == null ? null : mgr.GetSocketContext(pktKey);
        }

        private static CGameMgr GetMgr()
        {
            return CMainServer.GetGameMgr();
        }

        private static long NowSeconds()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        private static bool SendToContext(CGmsUserContext ctx, byte first, byte second, byte third, byte[] body)
        {
            return CGmsPacketCodec.Send(ctx, first, second, third, body);
        }

        private static bool SendToKey(int connKey, byte first, byte second, byte third, byte[] body)
        {
            var ctx = GetContext(connKey);
            if (ctx == null) return false;
            return CGmsPacketCodec.Send(ctx, first, second, third, body);
        }

        private static void SafeCopy(byte[] src, int srcOffset, byte[] dst, int dstOffset, int count)
        {
            if (count <= 0) return;
            if (src == null) return;
            if (srcOffset < 0 || srcOffset >= src.Length) return;
            var nCopy = Math.Min(count, src.Length - srcOffset);
            Buffer.BlockCopy(src, srcOffset, dst, dstOffset, nCopy);
        }

        #endregion

        #region Accept / disconnect

        /// <summary>Accept path: allocate a client key, record remote IP (0x885C / 0x8891) and count the link.</summary>
        public void OnAccept(IUserTokenBase tokenBase)
        {
            var ctx = (CGmsUserContext) tokenBase;
            var networkMgr = CMainServer.GetNetworkManager();
            if (networkMgr == null) return;

            var nKey = networkMgr.GetNextClientKey();
            if (nKey < 0)
            {
                var socket = networkMgr.GetSocket();
                if (socket != null) socket.CloseClient(ctx);
                return;
            }

            ctx.IpString = ctx.IPAddress != null ? ctx.IPAddress.ToString() : "0.0.0.0";
            // 0x403961..0x403982: [ctx+0x885C] = peer IPv4 (in_addr, network byte order);
            // [ctx+0x8891] = dotted string. 0x418680 later reports this dword as the GSM record key.
            ctx.ClientAddr = unchecked((uint) NativeUtil.inet_addr(ctx.IpString));

            networkMgr.SetSocketContext(nKey, ctx);
            GetMgr().OnAcceptConnection();

            CServerLog.Debug("Accepted from ({0}, {1}) key={2}", ctx.IpString, ctx.RemotePort, nKey);
        }

        /// <summary>
        ///     0x417600 OnDisconnect: release the GSM slot (type 2) or match-making slot (type 1),
        ///     update the connection counters and log the GSM disconnect line.
        /// </summary>
        public void ProcessFinishedClient(CGmsUserContext ctx)
        {
            if (ctx == null) return;
            var mgr = GetMgr();
            if (mgr == null) return;

            var nKey = ctx.ClientKey;

            if (ctx.ServerType == SERVER_TYPE_MM)
            {
                mgr.OnMMDisconnected();
                mgr.FreeMatchSlot(nKey);
            }
            else if (ctx.ServerType == SERVER_TYPE_GSM)
            {
                var nIndex = mgr.FreeGsmSlot(nKey);
                mgr.OnGSMDisconnected();

                CServerLog.Info("KEY : {0},{1},{2} index:{3} - GSM disconnected!!!",
                    nKey, ctx.IpString, (int) ctx.ServerID, nIndex);
                CServerLog.Debug("KEY : {0},{1},{2} index:{3} - GSM disconnected!!!",
                    nKey, ctx.IpString, (int) ctx.ServerID, nIndex);
            }
        }

        #endregion

        #region Dispatch (0x4174C0 OnNetworkMsg)

        public int OnNetworkMsg(int pktKey, CGmsPacket pkt)
        {
            switch (pkt.First)
            {
                case FIRST_MATCHMAKING:
                    return OnMMMsg(pktKey, pkt);
                case FIRST_GAMESERVER:
                    return OnGSMMsg(pktKey, pkt);
                case FIRST_AAS:
                    return OnAASMsg(pktKey, pkt);
                case FIRST_ECHO:
                    return OnEchoMsg(pktKey, pkt);
                default:
                    return -1;
            }
        }

        private int OnMMMsg(int pktKey, CGmsPacket pkt)
        {
            switch (pkt.Second)
            {
                case MM_GAMESTART:
                    OnGameStart(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case MM_DESTROY_ROOM:
                    OnDestroyRoom(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case MM_GAMEJOIN:
                    OnGameJoin(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case MM_USERDEAD:
                    OnUserDead(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case MM_IAMMMSERVER:
                    OnIAmMMServer(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case MM_HEARTBEAT:
                    SendToKey(pktKey, FIRST_MATCHMAKING, MM_HEARTBEAT, 0, null);
                    return pkt.BodyLength + 7;
                case MM_AIGACHA_RESULT:
                    OnAiGachaResult(pktKey, pkt);
                    return pkt.BodyLength + 7;
                default:
                    return -1;
            }
        }

        private int OnGSMMsg(int pktKey, CGmsPacket pkt)
        {
            switch (pkt.Second)
            {
                case GSM_CONNECT:
                    OnGsmConnect(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_STARTING_GAME_RESULT:
                    OnStartingGameResult(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_FINISHED_GAME:
                    OnFinishedGame(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_UPDATE_CHARACTER_STAT:
                    OnUpdateCharacterStat(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_ABNORMALLY_TERMINATED:
                    OnServerAbnormallyTerminated(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_NEWLY_CREATED:
                    OnServerNewlyCreated(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_INSERT_CHARACTER_RESULT:
                    OnInsertCharacterResult(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_HEARTBEAT:
                    OnGsmHeartbeat(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_BAN_USER:
                    OnBanUser(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_ROOM_COUNT_CHANGED:
                    OnRoomCountChanged(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_ROUND_CHANGE_NTY:
                    OnRoundChangeNty(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_MAPLOADING_COMPLETE_NTY:
                    OnMapLoadingCompleteNty(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_INGAME_AIGACHA_ITEM_INSERT:
                    OnInGameAiGachaItemInsert(pktKey, pkt);
                    return pkt.BodyLength + 7;
                case GSM_KICK_USER:
                    OnKickUser(pktKey, pkt);
                    return pkt.BodyLength + 7;
                default:
                    return -1;
            }
        }

        /// <summary>First=4 (0x419450): Second==0 marks the link as AAS; no response, returns -1.</summary>
        private int OnAASMsg(int pktKey, CGmsPacket pkt)
        {
            var ctx = GetContext(pktKey);
            if (ctx == null) return -1;
            if (pkt.Second == 0) ctx.ServerType = SERVER_TYPE_AAS;
            return -1;
        }

        /// <summary>First=5 (0x419510): echo the packet back while the link is still unregistered.</summary>
        private int OnEchoMsg(int pktKey, CGmsPacket pkt)
        {
            var ctx = GetContext(pktKey);
            if (ctx == null) return -1;
            if (ctx.ServerType == SERVER_TYPE_NONE && pkt.Second == 0)
                SendToContext(ctx, pkt.First, pkt.Second, pkt.Third, pkt.Body);
            return -1;
        }

        #endregion

        #region First = 3 (GSM) handlers

        /// <summary>3/00 CONNECT (0x41799D): GSM registration.</summary>
        private void OnGsmConnect(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            // body layout: u16 dummy | u16 serverID | u32 roomCount | u32 settingRoomCount |
            //              u32 normalPlay | u32 aiPlay | u32 wavePlay
            ctx.ServerType = SERVER_TYPE_GSM;
            ctx.ServerID = pkt.ReadInt16(2);
            ctx.RoomCount = pkt.ReadInt32(4);
            ctx.SettingRoomCount = pkt.ReadInt32(8);
            ctx.NormalPlayCount = pkt.ReadInt32(0xC);
            ctx.AIPlayCount = pkt.ReadInt32(0x10);
            ctx.WavePlayCount = pkt.ReadInt32(0x14);
            ctx.Reserved7C = 0;

            SendToKey(pktKey, FIRST_GAMESERVER, 0x01, 0, new byte[4]);
            mgr.OnGSMConnected();
            var nSlot = mgr.AllocGsmSlot(pktKey);

            CServerLog.Info(
                "KEY : {0},{1},{2} index:{3} - GSM connected and room count {4}, setting room count {5}, play room count ({6}, {7}, {8}) reporting!!!",
                pktKey, ctx.IpString, (int) ctx.ServerID, nSlot, ctx.RoomCount, ctx.SettingRoomCount,
                ctx.NormalPlayCount, ctx.AIPlayCount, ctx.WavePlayCount);
            CServerLog.Debug(
                "KEY : {0},{1},{2} index:{3} - GSM connected and room count {4}, setting room count {5}, play room count ({6}, {7}, {8}) reporting!!!",
                pktKey, ctx.IpString, (int) ctx.ServerID, nSlot, ctx.RoomCount, ctx.SettingRoomCount,
                ctx.NormalPlayCount, ctx.AIPlayCount, ctx.WavePlayCount);
        }

        /// <summary>3/05 STARTING_GAME_RESULT (0x417D06): forward the result back to the match-making server.</summary>
        private void OnStartingGameResult(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var a = pkt.ReadInt16(4);
            var b = pkt.ReadInt16(6);
            var c = pkt.ReadUInt32(8);
            var d = pkt.ReadUInt32(0xC);
            var status = pkt.ReadUInt32(0x10);

            if (status != 0)
            {
                if (status == 2)
                {
                    status = 1; // normalised in place; does not mark the GSM as waiting
                }
                else
                {
                    ctx.WaitStartingFlag = 1;
                    ctx.WaitStartingTick = NowSeconds();
                }
            }

            CServerLog.Debug(
                "[ip:{0},{1}]PROTOCOL_STARTING_GAME_RESULT,eResult:{2},MAXROOM:{3},AI:{4},NORMAL:{5},WAVE:{6}",
                ctx.IpString, (int) ctx.ServerID, status, ctx.SettingRoomCount, ctx.AIPlayCount,
                ctx.NormalPlayCount, ctx.WavePlayCount);

            if (status == 0)
            {
                var mmCtx = GetContext((int) matchKey);
                var szIp = mmCtx != null ? mmCtx.IpString : "UnKnown";
                CServerLog.Debug("[STARTING_GAME_RESULT][{0}{1}{2}{3}]#[{4}]",
                    matchKey, pktKey, (int) a, (int) b, szIp);
            }

            ctx.ReleaseFlag = 0;

            var resp = new byte[0x18];
            // 0x418680(ctx, resp): { client IP, server id }
            CGmsPacketCodec.WriteUInt32(resp, 0, ctx.ClientAddr);
            CGmsPacketCodec.WriteInt16(resp, 4, ctx.ServerID);
            CGmsPacketCodec.WriteInt16(resp, 8, a);
            CGmsPacketCodec.WriteInt16(resp, 0xA, b);
            CGmsPacketCodec.WriteUInt32(resp, 0xC, c);
            CGmsPacketCodec.WriteUInt32(resp, 0x10, d);
            CGmsPacketCodec.WriteUInt32(resp, 0x14, status);

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_STARTING_GAME_RESULT, 0, resp);
            else
                CServerLog.Info("[PROTOCOL_STARTING_GAME_RESULT]GetMatchMakingKey failed : {0}, {1},{2}",
                    (int) matchKey, ctx.IpString, (int) ctx.ServerID);
        }

        /// <summary>3/06 FINISHED_GAME (0x417B86): forward the 0x36B0 game result block to the MM server.</summary>
        private void OnFinishedGame(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var a = pkt.ReadInt16(4);
            var b = pkt.ReadInt16(6);

            var resp = new byte[0x36B0];
            CGmsPacketCodec.WriteInt16(resp, 0, a);
            CGmsPacketCodec.WriteInt16(resp, 2, b);
            SafeCopy(pkt.Body, 8, resp, 8, 0x36A8);

            var mmCtx = GetContext((int) matchKey);
            var szIp = mmCtx != null ? mmCtx.IpString : "UnKnown";
            CServerLog.Info("[FINISHED_GAME][{0}{1}{2}{3}]#[{4}]",
                (int) matchKey, pktKey, (int) a, (int) b, szIp);

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_FINISHED_GAME, 0, resp);
            else
                CServerLog.Info("[PROTOCOL_FINISHED_GAME]GetMatchMakingKey failed : {0}", (int) matchKey);
        }

        /// <summary>3/08 UPDATE_CHARACTER_STAT (0x417F48): forward 0x370 byte stat block to the MM server.</summary>
        private void OnUpdateCharacterStat(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            if (GetContext(pktKey) == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var a = pkt.ReadInt16(4);
            var b = pkt.ReadInt16(6);

            var resp = new byte[0x370];
            CGmsPacketCodec.WriteInt16(resp, 0, a);
            CGmsPacketCodec.WriteInt16(resp, 2, b);
            SafeCopy(pkt.Body, 8, resp, 8, 0x368);

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_UPDATE_CHARACTER_STAT_RESULT, 0, resp);
            else
                CServerLog.Info("[PROTOCOL_UPDATE_CHARACTER_STAT]GetMatchMakingKey failed : {0}", (int) matchKey);
        }

        /// <summary>3/09 SERVER_ABNORMALLY_TERMINATED (0x41804A).</summary>
        private void OnServerAbnormallyTerminated(int pktKey, CGmsPacket pkt)
        {
            var ctx = GetContext(pktKey);
            if (ctx == null) return;
            CServerLog.Info(
                "[PROTOCOL_SERVER_ABNORMALLY_TERMINATED] KEY : {0},{1},{2} - Current Room Count : {3}",
                pktKey, ctx.IpString, (int) ctx.ServerID, ctx.RoomCount);
        }

        /// <summary>3/0A SERVER_NEWLY_CREATED (0x418086): u32 addCount in body.</summary>
        private void OnServerNewlyCreated(int pktKey, CGmsPacket pkt)
        {
            var ctx = GetContext(pktKey);
            if (ctx == null) return;
            var addCount = pkt.ReadUInt32(0);
            CServerLog.Info(
                "[PROTOCOL_SERVER_NEWLY_CREATED] KEY : {0},{1},{2} - Current Room Count : {3}, add count : {4}",
                pktKey, ctx.IpString, (int) ctx.ServerID, ctx.RoomCount, addCount);
        }

        /// <summary>3/0C INSERT_CHARACTER_RESULT (0x4180E0): forward 2/0A to the MM server.</summary>
        private void OnInsertCharacterResult(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            if (GetContext(pktKey) == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var resp = new byte[0x14];
            CGmsPacketCodec.WriteInt16(resp, 0, pkt.ReadInt16(4));
            CGmsPacketCodec.WriteInt16(resp, 2, pkt.ReadInt16(6));
            CGmsPacketCodec.WriteUInt32(resp, 4, pkt.ReadUInt32(8));
            CGmsPacketCodec.WriteUInt32(resp, 8, pkt.ReadUInt32(0xC));
            CGmsPacketCodec.WriteUInt32(resp, 0xC, pkt.ReadUInt32(0x10));
            CGmsPacketCodec.WriteUInt32(resp, 0x10, pkt.ReadUInt32(0x14));

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_INSERT_CHARACTER_RESULT, 0, resp);
            else
                CServerLog.Info("[PROTOCOL_INSERT_CHARACTER_RESULT]GetMatchMakingKey failed : {0}",
                    (int) matchKey);
        }

        /// <summary>3/0F HEARTBEAT (0x4181CD): clear the heartbeat counter and echo 3/0F back.</summary>
        private void OnGsmHeartbeat(int pktKey, CGmsPacket pkt)
        {
            var ctx = GetContext(pktKey);
            if (ctx == null) return;
            ctx.HeartbeatCount = 0;
            SendToKey(pktKey, FIRST_GAMESERVER, GSM_HEARTBEAT, 0, null);
        }

        /// <summary>3/10 BAN_USER (0x418222): forward 2/10 to the MM server.</summary>
        private void OnBanUser(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            if (GetContext(pktKey) == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var resp = new byte[8];
            CGmsPacketCodec.WriteInt16(resp, 0, pkt.ReadInt16(4));
            CGmsPacketCodec.WriteInt16(resp, 2, pkt.ReadInt16(6));
            CGmsPacketCodec.WriteUInt32(resp, 4, pkt.ReadUInt32(8));

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_BAN_USER_RESULT, 0, resp);
            else
                CServerLog.Info("[PROTOCOL_GAMEMGT_BAN_USER]GetMatchMakingKey failed : {0}", (int) matchKey);
        }

        /// <summary>3/11 ROOM_COUNT_CHANGED (0x4182EB): update the four GSM room counters, no response.</summary>
        private void OnRoomCountChanged(int pktKey, CGmsPacket pkt)
        {
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            ctx.RoomCount = pkt.ReadInt32(0);
            ctx.NormalPlayCount = pkt.ReadInt32(4);
            ctx.AIPlayCount = pkt.ReadInt32(8);
            ctx.WavePlayCount = pkt.ReadInt32(0xC);
        }

        /// <summary>3/12 ROUND_CHANGE_NTY (0x418363): forward 2/11 to the MM server.</summary>
        private void OnRoundChangeNty(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            if (GetContext(pktKey) == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var resp = new byte[6];
            CGmsPacketCodec.WriteInt16(resp, 0, pkt.ReadInt16(4));
            CGmsPacketCodec.WriteInt16(resp, 2, pkt.ReadInt16(6));
            resp[4] = pkt.ReadByte(8);

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_ROUND_COUNT_CHANGED_NTY, 0, resp);
            else
                CServerLog.Info("[PROTO_GAMEGT_ROUND_CHANGE_NTY] GetMatchMakingKey failed : {0}",
                    (int) matchKey);
        }

        /// <summary>3/13 MAPLOADING_COMPLETE_NTY (0x41843F): forward 2/12 to the MM server.</summary>
        private void OnMapLoadingCompleteNty(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            if (GetContext(pktKey) == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var resp = new byte[0xC];
            CGmsPacketCodec.WriteInt16(resp, 0, pkt.ReadInt16(4));
            CGmsPacketCodec.WriteInt16(resp, 2, pkt.ReadInt16(6));
            CGmsPacketCodec.WriteUInt32(resp, 4, pkt.ReadUInt32(8));
            resp[8] = pkt.ReadByte(0xC);

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_MAPLOADING_COMPLETE_NTY, 0, resp);
            else
                CServerLog.Info("[PROTOCOL_GMGMT_MAPLOADING_COMPLETE_NTY] GetMatchMakingKey failed : {0}",
                    (int) matchKey);
        }

        /// <summary>3/16 INGAME_AIGACHA_ITEM_INSERT (0x419570): forward body[4..0x88) as 2/13 to the MM server.</summary>
        private void OnInGameAiGachaItemInsert(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null || ctx.ServerType == SERVER_TYPE_NONE)
            {
                CServerLog.Info(
                    "[PROTOCOL_GAMEGT_INGAME_AIGACHA_ITEM_INSERT] pSockContext is NULL or NO_SERVER");
                return;
            }

            if (!pkt.HasBytes(0, 0x88))
            {
                CServerLog.Info(
                    "[PROTOCOL_GAMEGT_INGAME_AIGACHA_ITEM_INSERT] CopyFromUserDataArea failed");
                return;
            }

            var matchKey = pkt.ReadUInt32(0);
            var body = new byte[0x84];
            Buffer.BlockCopy(pkt.Body, 4, body, 0, 0x84);

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_AIGACHA_ITEM_INSERT, 0, body);
            else
                CServerLog.Info(
                    "[PROTOCOL_GAMEGT_INGAME_AIGACHA_ITEM_INSERT] GetMatchMakingKey failed : {0}",
                    (int) matchKey);
        }

        /// <summary>3/18 KICK_USER (0x419AD0): forward 2/15 to the MM server.</summary>
        private void OnKickUser(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            if (GetContext(pktKey) == null) return;

            var matchKey = pkt.ReadUInt32(0);
            var nUsn = pkt.ReadUInt32(8);
            var nByte10 = pkt.ReadByte(0x10);
            var nByte11 = pkt.ReadByte(0x11);

            var resp = new byte[0x14];
            CGmsPacketCodec.WriteInt16(resp, 0, pkt.ReadInt16(4));
            CGmsPacketCodec.WriteInt16(resp, 2, pkt.ReadInt16(6));
            CGmsPacketCodec.WriteUInt32(resp, 4, pkt.ReadUInt32(8));
            CGmsPacketCodec.WriteUInt32(resp, 8, pkt.ReadUInt32(0xC));
            resp[0xC] = nByte10;
            resp[0xD] = nByte11;
            CGmsPacketCodec.WriteUInt32(resp, 0x10, pkt.ReadUInt32(0x14));

            var mmKey = mgr.GetMatchMakingKey((int) matchKey);
            if (mmKey >= 0)
            {
                CServerLog.Info(
                    "[PROTOCOL_GAMEMGT_KICK_USER]GetMatchMakingKey success : {0}, usn={1} [{2}_{3}]",
                    mmKey, nUsn, nByte10, nByte11);
                SendToKey(mmKey, FIRST_MATCHMAKING, MM_KICK_USER_RESULT, 0, resp);
            }
            else
            {
                CServerLog.Info("[PROTOCOL_GAMEMGT_KICK_USER]GetMatchMakingKey failed : {0}",
                    (int) matchKey);
            }
        }

        #endregion

        #region First = 2 (MM) handlers

        /// <summary>2/02 GAMESTART (0x418A18): select a GSM and forward the 0x3AFC request as 3/04, or reply 2/03 on failure.</summary>
        private void OnGameStart(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            var buf = new byte[0x3AFC];
            SafeCopy(pkt.Body, 0, buf, 0, 0x3AFC);

            var mode = BitConverter.ToInt32(buf, 0x28);
            var gsmKey = mgr.SelectGameServer(mode);

            var nChannel = (short) BitConverter.ToUInt16(buf, 0x1C);
            var nRoom = (short) BitConverter.ToUInt16(buf, 0x1E);

            if (gsmKey < 0)
            {
                // 0x419270: { key = 0, serverID = 0xFFFF }; channel/room copied from buf[0x1C]/[0x1E];
                // dword[0x14] = 1 marks the failure result.
                var resp = new byte[0x18];
                CGmsPacketCodec.WriteUInt32(resp, 0, 0);
                CGmsPacketCodec.WriteInt16(resp, 4, -1);
                CGmsPacketCodec.WriteUInt16(resp, 8, BitConverter.ToUInt16(buf, 0x1C));
                CGmsPacketCodec.WriteUInt16(resp, 0xA, BitConverter.ToUInt16(buf, 0x1E));
                CGmsPacketCodec.WriteUInt32(resp, 0x14, 1);

                SendToKey(pktKey, FIRST_MATCHMAKING, MM_STARTING_GAME_RESULT, 0, resp);
                CServerLog.Info(
                    "[GMGMT_GAMESTART][GetGameServerMgmtKey Failed] GAMESERVER_MGMT_KEY<0 Channel:{0}, Room:{1}",
                    nChannel, nRoom);
                return;
            }

            // 0x419240: dword[0] = requestor MM server id, followed by the raw 0x3AFC request block.
            var fwd = new byte[0x3B00];
            CGmsPacketCodec.WriteInt32(fwd, 0, (int) ctx.ServerID);
            SafeCopy(buf, 0, fwd, 4, 0x3AFC);
            SendToKey(gsmKey, FIRST_GAMESERVER, GSM_GAMESTART, 0, fwd);

            var gsmCtx = GetContext(gsmKey);
            if (gsmCtx != null)
            {
                gsmCtx.ReleaseFlag = 1;
                gsmCtx.ReleaseTick = NowSeconds();
            }
        }

        /// <summary>2/05 DESTROY_ROOM (0x4188FC): forward 3/07 to the GSM identified by body[0..6).</summary>
        private void OnDestroyRoom(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            CServerLog.Info("[GMGMT_DESTROOM]");

            var resp = new byte[8];
            CGmsPacketCodec.WriteInt32(resp, 0, (int) ctx.ServerID);
            CGmsPacketCodec.WriteUInt16(resp, 4, pkt.ReadUInt16(0));
            CGmsPacketCodec.WriteUInt16(resp, 6, pkt.ReadUInt16(2));

            // 0x41892e copies 0x0C bytes to the body buffer at [ebp-0x4440]; 0x41899f then
            // passes buf+4 ([ebp-0x443c]) to GetGameServerMgmtKey, i.e. rec = { u32 at body+4,
            // i16 at body+8 }. body+0/+2 are channel/room and are echoed to the GSM in 3/07.
            var rec = new TServerRecord {Key = pkt.ReadUInt32(4), ServerID = pkt.ReadInt16(8)};
            var gsmKey = mgr.GetGameServerMgmtKey(rec);
            if (gsmKey >= 0)
                SendToKey(gsmKey, FIRST_GAMESERVER, GSM_DESTROY_ROOM, 0, resp);
            else
                CServerLog.Info("[GMGMT_DESTROOM] GetGameServerMgmtKey failed : {0}, {1}, {2},{3}",
                    rec.Key, (int) rec.ServerID, ctx.IpString, (int) ctx.ServerID);
        }

        /// <summary>2/09 GAMEJOIN (0x418CE6): forward 3/0B (0x364 bytes) to the GSM identified by body[0..6).</summary>
        private void OnGameJoin(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            var resp = new byte[0x364];
            CGmsPacketCodec.WriteInt32(resp, 0, (int) ctx.ServerID);
            CGmsPacketCodec.WriteUInt16(resp, 4, pkt.ReadUInt16(8));
            CGmsPacketCodec.WriteUInt16(resp, 6, pkt.ReadUInt16(0xA));
            SafeCopy(pkt.Body, 0xC, resp, 8, 0x35C);

            var rec = new TServerRecord {Key = pkt.ReadUInt32(0), ServerID = pkt.ReadInt16(4)};
            var gsmKey = mgr.GetGameServerMgmtKey(rec);
            if (gsmKey >= 0)
                SendToKey(gsmKey, FIRST_GAMESERVER, GSM_GAMEJOIN, 0, resp);
            else
                CServerLog.Info("[GMGMT_GAMEJOIN]GetGameServerMgmtKey failed : {0}, {1}, {2}",
                    rec.Key, (int) rec.ServerID, ctx.IpString);
        }

        /// <summary>2/0C USERDEAD (0x418BD2): forward 3/0E to the GSM identified by body[0..6).</summary>
        private void OnUserDead(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            var resp = new byte[0xC];
            CGmsPacketCodec.WriteInt32(resp, 0, (int) ctx.ServerID);
            CGmsPacketCodec.WriteUInt16(resp, 4, pkt.ReadUInt16(8));
            CGmsPacketCodec.WriteUInt16(resp, 6, pkt.ReadUInt16(0xA));
            CGmsPacketCodec.WriteUInt32(resp, 8, pkt.ReadUInt32(0xC));

            var rec = new TServerRecord {Key = pkt.ReadUInt32(0), ServerID = pkt.ReadInt16(4)};
            var gsmKey = mgr.GetGameServerMgmtKey(rec);
            if (gsmKey >= 0)
                SendToKey(gsmKey, FIRST_GAMESERVER, GSM_USERDEAD, 0, resp);
            else
                CServerLog.Info("[GMGMT_USERDEAD]GetGameServerMgmtKey failed : {0}, {1}, {2},{3}",
                    rec.Key, (int) rec.ServerID, ctx.IpString, (int) ctx.ServerID);
        }

        /// <summary>2/0D IAMMMSERVER (0x418DF3): register the link as a match-making server.</summary>
        private void OnIAmMMServer(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null) return;

            // 0x407E70(pkt, &id, 2) must have succeeded; the original returns without action otherwise.
            if (!pkt.HasBytes(0, 2)) return;

            var id = (int) pkt.ReadInt16(0);
            if (id < 0 || id >= CGameMgr.MAX_MATCH_SLOT)
            {
                CServerLog.Info("[GMGMT_NOTIFY_IAMMMSERVER]Server number is wrong : {0}, {1}, {2}",
                    pktKey, ctx.IpString, id);
                mgr.DisconnectContext(ctx);
                return;
            }

            ctx.ServerID = (short) id;

            var nSlot = mgr.SetMatchMakingKey(id, pktKey, 0, 0);
            if (nSlot == -1)
            {
                CServerLog.Info("[GMGMT_NOTIFY_IAMMMSERVER]SetMatchMakingKey() failed : {0}, {1}, {2}",
                    pktKey, ctx.IpString, id);
                mgr.DisconnectContext(ctx);
                return;
            }

            ctx.ServerType = SERVER_TYPE_MM;
            mgr.OnMMConnected();

            CServerLog.Info("KEY : {0},{1},{2} - MM connected!!!", pktKey, ctx.IpString, id);
            CServerLog.Debug("KEY : {0},{1},{2} - MM connected!!!", pktKey, ctx.IpString, id);
        }

        /// <summary>2/14 AIGACHA_RESULT (0x419810): forward body[8..] as 3/17 to the GSM identified by body[0..6).</summary>
        private void OnAiGachaResult(int pktKey, CGmsPacket pkt)
        {
            var mgr = GetMgr();
            var ctx = GetContext(pktKey);
            if (ctx == null || ctx.ServerType == SERVER_TYPE_NONE)
            {
                CServerLog.Info(
                    "[PROTOCOL_GAMEGT_INGAME_AIGACHA_ITEM_INSERT_RESULT] pSockContext is NULL or NO_SERVER");
                return;
            }

            if (!pkt.HasBytes(0, 0xB8))
            {
                CServerLog.Info(
                    "[PROTOCOL_GAMEGT_INGAME_AIGACHA_ITEM_INSERT_RESULT] CopyFromUserDataArea failed");
                return;
            }

            var a = new byte[0xB8];
            Buffer.BlockCopy(pkt.Body, 0, a, 0, 0xB8);

            var rec = new TServerRecord {Key = BitConverter.ToUInt32(a, 0), ServerID = BitConverter.ToInt16(a, 4)};
            var gsmKey = mgr.GetGameServerMgmtKey(rec);

            var resp = new byte[0xB4];
            CGmsPacketCodec.WriteInt32(resp, 0, (int) ctx.ServerID);
            CGmsPacketCodec.WriteUInt16(resp, 4, BitConverter.ToUInt16(a, 8));
            CGmsPacketCodec.WriteUInt16(resp, 6, BitConverter.ToUInt16(a, 0xA));
            CGmsPacketCodec.WriteUInt32(resp, 8, BitConverter.ToUInt32(a, 0xC));
            CGmsPacketCodec.WriteUInt32(resp, 0xC, BitConverter.ToUInt32(a, 0x10));
            SafeCopy(a, 0x14, resp, 0x10, 0x78);
            CGmsPacketCodec.WriteUInt32(resp, 0x88, BitConverter.ToUInt32(a, 0x8C));
            SafeCopy(a, 0x90, resp, 0x8C, 0x28);

            if (gsmKey >= 0)
                SendToKey(gsmKey, FIRST_GAMESERVER, GSM_AIGACHA_RESULT, 0, resp);
            else
                CServerLog.Info("[PROTO_GMGMT_ITEM_BUY_RESULT] m_nGSMKey failed. GSMKey : {0}", gsmKey);
        }

        #endregion
    }
}
