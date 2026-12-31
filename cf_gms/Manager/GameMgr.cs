using System;
using System.IO;
using System.Threading;
using cf_gms.Config;
using cf_gms.Log;
using cf_gms.Packet;
using cf_gms.Socket;

namespace cf_gms.Manager
{
    /// <summary>6-byte GSM identity used by 0x418680 / 0x41F460 / 0x41F3A0: { client IP(u32), server id(u16) }.</summary>
    public struct TServerRecord
    {
        public uint Key;
        public short ServerID;

        public static TServerRecord Empty
        {
            get { return new TServerRecord {Key = 0, ServerID = -1}; } // 0x4187A0: { 0, 0xFFFF }
        }
    }

    /// <summary>
    ///     CGameMgr of GameMgmtServer.exe (base 0x454124): GSM slot table (300), match-making table (100),
    ///     server selection (0x41E8D0), connection counters (+0x24/+0x28/+0x2C), heartbeat sweep,
    ///     periodic room-ratio reports and selection statistics.
    /// </summary>
    public sealed class CGameMgr
    {
        public const int MAX_GSM_SLOT = CGmsProtocol.MAX_GSM_COUNT; // 300
        public const int MAX_MATCH_SLOT = CGmsProtocol.MAX_MM_COUNT; // 100

        private struct TMatchSlot
        {
            public int ConnKey;
            public int Tag1;
            public int Tag2;
        }

        private struct TRatioState
        {
            public int SettingCount;
            public int AIRatio;
            public int AIPlayCount;
            public int WaveRatio;
            public int WavePlayCount;
            public int NormalRatio;
            public int NormalPlayCount;
        }

        private readonly object m_pLock = new object();

        // mgr+0x3A0: 300 x u32, value = GSM connection key, -1 = empty
        private readonly int[] m_aGsmSlots = new int[MAX_GSM_SLOT];

        // mgr+0x850: 100 x { connKey, tag1, tag2 }, connKey = -1 = empty
        private readonly TMatchSlot[] m_aMatchSlots = new TMatchSlot[MAX_MATCH_SLOT];

        // mgr+0x24 / +0x28 / +0x2C: unregistered connections / MM / GSM
        private int m_nIdleConnCount;
        private int m_nMMCount;
        private int m_nGSMCount;

        // 0x45413C..0x454150 selection statistics, 0x448B84 total selection count
        private int m_nAISelectSuccess;
        private int m_nWaveSelectSuccess;
        private int m_nNormalSelectSuccess;
        private int m_nAISelectFail;
        private int m_nWaveSelectFail;
        private int m_nNormalSelectFail;
        private int m_nTotalSelectCount;

        public CGameMgr()
        {
            for (var i = 0; i < MAX_GSM_SLOT; i++) m_aGsmSlots[i] = -1;
            for (var i = 0; i < MAX_MATCH_SLOT; i++)
            {
                m_aMatchSlots[i].ConnKey = -1;
                m_aMatchSlots[i].Tag1 = -1;
                m_aMatchSlots[i].Tag2 = -1;
            }
        }

        private static long NowSeconds()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        private static CGmsUserContext FindContext(int connKey)
        {
            var mgr = CMainServer.GetNetworkManager();
            return mgr == null ? null : mgr.GetSocketContext(connKey);
        }

        #region Connection counters (0x41E310 / 0x41E360 / 0x41E3B0 / 0x41E400)

        // The original also calls 0x41DD90(mgr+8, 1, +0x24, +0x28, +0x2C) after each change to report
        // the three counters to an external manager; this rewrite keeps the counters only.

        public void OnAcceptConnection()
        {
            Interlocked.Increment(ref m_nIdleConnCount);
        }

        public void OnGSMConnected()
        {
            Interlocked.Decrement(ref m_nIdleConnCount);
            Interlocked.Increment(ref m_nGSMCount);
        }

        public void OnGSMDisconnected()
        {
            Interlocked.Increment(ref m_nIdleConnCount);
            Interlocked.Decrement(ref m_nGSMCount);
        }

        public void OnMMConnected()
        {
            Interlocked.Decrement(ref m_nIdleConnCount);
            Interlocked.Increment(ref m_nMMCount);
        }

        public void OnMMDisconnected()
        {
            Interlocked.Increment(ref m_nIdleConnCount);
            Interlocked.Decrement(ref m_nMMCount);
        }

        #endregion

        #region Slot tables

        /// <summary>0x4186D0: allocate a free GSM slot, store connKey and return the index (or -1 if full).</summary>
        public int AllocGsmSlot(int connKey)
        {
            lock (m_pLock)
            {
                for (var i = 0; i < MAX_GSM_SLOT; i++)
                {
                    if (m_aGsmSlots[i] != -1) continue;
                    m_aGsmSlots[i] = connKey;
                    return i;
                }
            }

            CServerLog.Error("[SetGameServerMgmtKey] Error, Exceed GSM connection Pool(Max:{0})!", MAX_GSM_SLOT);
            return -1;
        }

        /// <summary>0x417780: clear the GSM slot holding connKey and return its index (or -1).</summary>
        public int FreeGsmSlot(int connKey)
        {
            var nFound = -1;
            lock (m_pLock)
            {
                for (var i = 0; i < MAX_GSM_SLOT; i++)
                {
                    if (m_aGsmSlots[i] != connKey) continue;
                    m_aGsmSlots[i] = -1;
                    nFound = i;
                    break;
                }
            }

            return nFound;
        }

        /// <summary>0x417800: clear every match-making slot holding connKey (all three dwords set to -1).</summary>
        public void FreeMatchSlot(int connKey)
        {
            lock (m_pLock)
            {
                for (var i = 0; i < MAX_MATCH_SLOT; i++)
                {
                    if (m_aMatchSlots[i].ConnKey != connKey) continue;
                    m_aMatchSlots[i].ConnKey = -1;
                    m_aMatchSlots[i].Tag1 = -1;
                    m_aMatchSlots[i].Tag2 = -1;
                }
            }
        }

        /// <summary>
        ///     0x418680: fill the GSM record { remote IP, server id } when the context is a registered GSM.
        ///     Returns true when written; the caller's record keeps its previous value otherwise.
        /// </summary>
        public static bool TryGetGsmRecord(CGmsUserContext ctx, ref TServerRecord rec)
        {
            if (ctx == null || ctx.ServerType != CGmsProtocol.SERVER_TYPE_GSM) return false;
            rec.Key = ctx.ClientAddr;
            rec.ServerID = ctx.ServerID;
            return true;
        }

        /// <summary>0x41F460: compare the two GS identity fields.</summary>
        public static bool IsSameServerRecord(TServerRecord a, TServerRecord b)
        {
            return a.Key == b.Key && a.ServerID == b.ServerID;
        }

        /// <summary>
        ///     0x41F3A0: find the GSM slot whose { client IP, server id } equals rec and return its connKey.
        /// </summary>
        public int GetGameServerMgmtKey(TServerRecord rec)
        {
            lock (m_pLock)
            {
                for (var i = 0; i < MAX_GSM_SLOT; i++)
                {
                    var connKey = m_aGsmSlots[i];
                    if (connKey == -1) continue;

                    var ctx = FindContext(connKey);
                    if (ctx == null) continue;

                    // 0x4187A0 initialises the scratch record to { 0, 0xFFFF } on every iteration.
                    var tmp = TServerRecord.Empty;
                    TryGetGsmRecord(ctx, ref tmp);
                    if (IsSameServerRecord(rec, tmp)) return connKey;
                }
            }

            return -1;
        }

        /// <summary>
        ///     0x419010 (SetMatchMakingKey): register a match-making server in slot id, or with id &lt; 0 find
        ///     the existing slot with matching tags. Disconnects whatever context previously owned the slot.
        ///     Returns the slot index (0..99) or -1.
        /// </summary>
        public int SetMatchMakingKey(int id, int connKey, int tag1, int tag2)
        {
            var nSelected = -1;
            var nFirstEmpty = -1;

            if (id >= MAX_MATCH_SLOT) return -1;

            var ctx = FindContext(connKey);
            if (ctx == null) return -1;

            lock (m_pLock)
            {
                if (id >= 0)
                {
                    if (m_aMatchSlots[id].ConnKey != -1 && m_aMatchSlots[id].ConnKey != connKey)
                    {
                        nSelected = id;
                        var oldCtx = FindContext(m_aMatchSlots[id].ConnKey);
                        DisconnectContext(oldCtx);
                    }
                }
                else
                {
                    for (var i = 0; i < MAX_MATCH_SLOT; i++)
                    {
                        if (nFirstEmpty == -1)
                        {
                            if (m_aMatchSlots[i].ConnKey == -1)
                            {
                                nFirstEmpty = i;
                                continue;
                            }
                        }

                        if (m_aMatchSlots[i].ConnKey == -1) continue;
                        if (m_aMatchSlots[i].Tag1 != tag1 || m_aMatchSlots[i].Tag2 != tag2) continue;

                        nSelected = i;
                        var oldCtx = FindContext(m_aMatchSlots[i].ConnKey);
                        DisconnectContext(oldCtx);
                        break;
                    }
                }

                if (nSelected == -1 && id >= 0 && m_aMatchSlots[id].ConnKey == -1)
                    nSelected = id;
                if (nSelected == -1)
                    nSelected = nFirstEmpty;

                if (nSelected != -1)
                {
                    m_aMatchSlots[nSelected].ConnKey = connKey;
                    m_aMatchSlots[nSelected].Tag1 = tag1;
                    m_aMatchSlots[nSelected].Tag2 = tag2;
                }
            }

            return nSelected;
        }

        /// <summary>
        ///     0x41F290: resolve a match-making server number (0..99) to the connection key stored in the
        ///     match table. Checks slot[id] first, then linear-scans all 100 slots for a context whose
        ///     registered server id equals id.
        /// </summary>
        public int GetMatchMakingKey(int id)
        {
            if (id < 0 || id >= MAX_MATCH_SLOT) return -1;

            lock (m_pLock)
            {
                var connKey = m_aMatchSlots[id].ConnKey;
                if (connKey >= 0)
                {
                    var ctx = FindContext(connKey);
                    if (ctx == null)
                    {
                        m_aMatchSlots[id].ConnKey = -1;
                        connKey = -1;
                    }
                    else if (ctx.ServerID == id)
                    {
                        return connKey;
                    }
                    else
                    {
                        connKey = -1;
                    }
                }

                if (connKey < 0)
                {
                    for (var i = 0; i < MAX_MATCH_SLOT; i++)
                    {
                        var candidate = m_aMatchSlots[i].ConnKey;
                        if (candidate < 0) continue;
                        var ctx = FindContext(candidate);
                        if (ctx == null) continue;
                        if (ctx.ServerID != id) continue;
                        return candidate;
                    }
                }
            }

            return -1;
        }

        #endregion

        #region Disconnect helper (0x403E10)

        public void DisconnectContext(CGmsUserContext ctx)
        {
            if (ctx == null) return;
            var networkMgr = CMainServer.GetNetworkManager();
            var socket = networkMgr == null ? null : networkMgr.GetSocket();
            if (socket == null || ctx.Socket == null) return;

            try
            {
                socket.CloseClient(ctx);
            }
            catch (Exception e)
            {
                CServerLog.Error("[CGameMgr::DisconnectContext] CloseClient failed - {0}", e.Message);
            }
        }

        public static bool IsConnected(CGmsUserContext ctx)
        {
            return ctx != null && ctx.Socket != null && ctx.Socket.Connected;
        }

        #endregion

        #region Room-ratio rules (0x41F0B0 / 0x41F110 / 0x41F190 / 0x41F210 / 0x41F250)

        private static TRatioState MakeRatioState(CGmsUserContext ctx)
        {
            // 0x41F0B0(st, setting, AIRatio, aiPlay, WaveRatio, wavePlay, NormalRatio, normalPlay)
            return new TRatioState
            {
                SettingCount = ctx.SettingRoomCount,
                AIRatio = CServerConfig.GetAIRatio(),
                AIPlayCount = ctx.AIPlayCount,
                WaveRatio = CServerConfig.GetWaveRatio(),
                WavePlayCount = ctx.WavePlayCount,
                NormalRatio = CServerConfig.GetNormalRatio(),
                NormalPlayCount = ctx.NormalPlayCount
            };
        }

        /// <summary>0x41F210 + 0x41F250: round_half_up((int)(setting * ratio) / 100.0).</summary>
        private static int GetRatioLimit(TRatioState st, int ratio)
        {
            var nProduct = st.SettingCount * ratio;
            var dValue = nProduct / 100.0;
            var dFloor = Math.Floor(dValue);
            if (dValue - dFloor >= 0.5) dFloor += 1.0;
            return (int) dFloor;
        }

        /// <summary>0x41F190: true when count &lt; limit(setting, ratio) and setting has unsold slots left.</summary>
        private static bool HasRoomCapacity(TRatioState st, int count, int ratio)
        {
            if (count >= GetRatioLimit(st, ratio)) return false;
            // 0x41F1D0: setting - aiPlay - wavePlay - normalPlay > 0
            return st.SettingCount - st.AIPlayCount - st.WavePlayCount - st.NormalPlayCount > 0;
        }

        /// <summary>0x41F110: mode-specific ratio check (mode 0x0B = AI, 0x0F = Wave when configured).</summary>
        private static bool IsMatchRoomRatio(TRatioState st, int mode)
        {
            if (mode == CGmsProtocol.ROUND_TYPE_AI)
                return HasRoomCapacity(st, st.AIPlayCount, st.AIRatio);

            if (mode == CGmsProtocol.ROUND_TYPE_WAVE && st.WaveRatio > -1)
                return HasRoomCapacity(st, st.WavePlayCount, st.WaveRatio);

            return HasRoomCapacity(st, st.NormalPlayCount, st.NormalRatio);
        }

        #endregion

        #region Server selection (0x41E8D0)

        /// <summary>
        ///     0x41E8D0: choose a GSM for a GAMESTART request of the given round type. Returns the
        ///     connection key of the selected GSM or -1. Two passes: the first honours the
        ///     10 s / 60 s release checks; the second retries GSMs that were skipped as pending.
        /// </summary>
        public int SelectGameServer(int mode)
        {
            var nRet = -1;
            var nBestRoomCount = 0;
            var bFirstTry = true;
            var now = NowSeconds();
            var bAIHostSeparate = CServerConfig.GetAIHostSeparateFlag();

            lock (m_pLock)
            {
                for (var i = 0; i < MAX_GSM_SLOT; i++)
                {
                    var connKey = m_aGsmSlots[i];
                    if (connKey == -1) continue;

                    var ctx = FindContext(connKey);
                    if (ctx == null) continue;

                    if (ctx.WaitStartingFlag != 0)
                    {
                        if (now - ctx.WaitStartingTick > 10)
                        {
                            ctx.WaitStartingFlag = 0;
                            CServerLog.Debug(
                                "[IP:{0},{1}] GSM don't send game starting result until 10 seconds passed.fail",
                                ctx.IpString, (int) ctx.ServerID);
                        }
                        else
                        {
                            continue;
                        }
                    }

                    bFirstTry = false;

                    if (ctx.ReleaseFlag != 0)
                    {
                        if (now - ctx.ReleaseTick > 0x3C)
                        {
                            ctx.ReleaseFlag = 0;
                            CServerLog.Debug("[IP:{0},{1}] GSM_RELEASE_RESPONSE_CHECK",
                                ctx.IpString, (int) ctx.ServerID);
                        }
                        else
                        {
                            continue;
                        }
                    }

                    if (ctx.RoomCount <= 0)
                    {
                        CServerLog.Debug("[IP:{0},{1}] GSM_DONT_HAVE_ROOM_COUNT,nMaxRoomCount:{2}",
                            ctx.IpString, (int) ctx.ServerID, ctx.RoomCount);
                        continue;
                    }

                    if (bAIHostSeparate)
                    {
                        var bAllowed = CServerConfig.IsAIModeAllowedIp(ctx.IpString);
                        var bAIMode = mode == CGmsProtocol.ROUND_TYPE_AI;
                        if (bAIMode != bAllowed)
                        {
                            CServerLog.Debug(
                                "[IP:{0},{1}] GSM_IS_NOT_MATCH_THIS_MODE,eRoundType:{2},IsAIModeAllowedIp:{3}",
                                ctx.IpString, (int) ctx.ServerID, mode, bAllowed ? 1 : 0);
                            continue;
                        }
                    }

                    var st = MakeRatioState(ctx);
                    if (!IsMatchRoomRatio(st, mode))
                    {
                        CServerLog.Debug(
                            "[IP:{0},{1}] GMS_IS_NOT_MATCH_ROOM_RATIO,nMaxSettingRoomCount:{2},RoomRatio({3}:{4}:{5}),AIGamePlayRoomCount:{6},WavePlayRoomCount:{7},NormalPlayRoomCount:{8},eRoundType:{9}",
                            ctx.IpString, (int) ctx.ServerID, ctx.SettingRoomCount,
                            st.AIRatio, st.WaveRatio, st.NormalRatio,
                            ctx.AIPlayCount, ctx.WavePlayCount, ctx.NormalPlayCount, mode);
                        continue;
                    }

                    if (nRet == -1)
                    {
                        nRet = connKey;
                        nBestRoomCount = ctx.RoomCount;
                    }
                    else if (ctx.RoomCount > nBestRoomCount)
                    {
                        nRet = connKey;
                        nBestRoomCount = ctx.RoomCount;
                    }
                }

                // Second pass: retry the pending GSMs when the first pass produced no candidate.
                if (nRet == -1)
                {
                    for (var i = 0; i < MAX_GSM_SLOT; i++)
                    {
                        var connKey = m_aGsmSlots[i];
                        if (connKey == -1) continue;

                        var ctx = FindContext(connKey);
                        if (ctx == null) continue;

                        if (ctx.WaitStartingFlag != 0) continue;

                        if (bFirstTry)
                        {
                            CServerLog.Debug("[[ERROR]]ALL_GSM_RELEASE_FAILURE_CHECK");
                            ctx.WaitStartingFlag = 0;
                        }

                        if (ctx.RoomCount <= 0)
                        {
                            CServerLog.Debug("[IP:{0},{1}] GSM_DONT_HAVE_ROOM_COUNT,nMaxRoomCount:{2}",
                                ctx.IpString, (int) ctx.ServerID, ctx.RoomCount);
                            continue;
                        }

                        if (bAIHostSeparate)
                        {
                            var bAllowed = CServerConfig.IsAIModeAllowedIp(ctx.IpString);
                            var bAIMode = mode == CGmsProtocol.ROUND_TYPE_AI;
                            if (bAIMode != bAllowed)
                            {
                                CServerLog.Debug(
                                    "[IP:{0},{1}] GSM_IS_NOT_MATCH_THIS_MODE,eRoundType:{2},IsAIModeAllowedIp:{3}",
                                    ctx.IpString, (int) ctx.ServerID, mode, bAllowed ? 1 : 0);
                                continue;
                            }
                        }

                        var st = MakeRatioState(ctx);
                        if (!IsMatchRoomRatio(st, mode))
                        {
                            CServerLog.Debug(
                                "[IP:{0},{1}] GMS_IS_NOT_MATCH_ROOM_RATIO,nMaxSettingRoomCount:{2},RoomRatio({3}:{4}:{5}),AIGamePlayRoomCount:{6},WavePlayRoomCount:{7},NormalPlayRoomCount:{8},eRoundType:{9}",
                                ctx.IpString, (int) ctx.ServerID, ctx.SettingRoomCount,
                                st.AIRatio, st.WaveRatio, st.NormalRatio,
                                ctx.AIPlayCount, ctx.WavePlayCount, ctx.NormalPlayCount, mode);
                            continue;
                        }

                        if (nRet == -1)
                        {
                            nRet = connKey;
                            nBestRoomCount = ctx.RoomCount;
                        }
                        else if (ctx.RoomCount > nBestRoomCount)
                        {
                            nRet = connKey;
                            nBestRoomCount = ctx.RoomCount;
                        }
                    }
                }

                if (nRet != -1)
                {
                    var ctx = FindContext(nRet);
                    if (ctx != null) ctx.WaitStartingFlag = 0;
                }
            }

            if (nRet != -1)
            {
                if (mode == CGmsProtocol.ROUND_TYPE_AI) m_nAISelectSuccess++;
                else if (mode == CGmsProtocol.ROUND_TYPE_WAVE) m_nWaveSelectSuccess++;
                else m_nNormalSelectSuccess++;
            }
            else
            {
                if (mode == CGmsProtocol.ROUND_TYPE_AI) m_nAISelectFail++;
                else if (mode == CGmsProtocol.ROUND_TYPE_WAVE) m_nWaveSelectFail++;
                else m_nNormalSelectFail++;
            }

            if (m_nTotalSelectCount % 500 == 0)
            {
                var nSuccessSum = m_nAISelectSuccess + m_nWaveSelectSuccess + m_nNormalSelectSuccess;
                CServerLog.Debug(
                    "TOTAL({0}), Normal({1}), AI({2}), Wave({3}), Normal_Error({4}), AI_Error({5}), Wave_Error({6})",
                    nSuccessSum, m_nNormalSelectSuccess, m_nAISelectSuccess, m_nWaveSelectSuccess,
                    m_nNormalSelectFail, m_nAISelectFail, m_nWaveSelectFail);
            }
            m_nTotalSelectCount++;

            return nRet;
        }

        #endregion

        #region Periodic tasks

        /// <summary>0x41E7F0 (timer 1, every 60 s): heartbeat sweep over the 300 GSM slots.</summary>
        public void CheckHeartbeat()
        {
            for (var i = 0; i < MAX_GSM_SLOT; i++)
            {
                int connKey;
                lock (m_pLock)
                {
                    connKey = m_aGsmSlots[i];
                }

                if (connKey == -1) continue;

                var ctx = FindContext(connKey);
                if (ctx == null) continue;
                if (!IsConnected(ctx)) continue;

                ctx.HeartbeatCount = ctx.HeartbeatCount + 1;
                if (ctx.HeartbeatCount > 5)
                {
                    CServerLog.Info("[GSM Hearbeat Stopped][GSM IP : {0},{1}]", ctx.IpString, (int) ctx.ServerID);
                    DisconnectContext(ctx);
                }
            }
        }

        /// <summary>0x41E6C0 (timer 4, every 30 s): aggregate room-ratio summary of all GSM slots.</summary>
        public void PrintRoomRatioSummary()
        {
            int nSettingSum = 0, nNormalSum = 0, nAISum = 0, nWaveSum = 0, nRoomSum = 0;

            lock (m_pLock)
            {
                for (var i = 0; i < MAX_GSM_SLOT; i++)
                {
                    var connKey = m_aGsmSlots[i];
                    if (connKey == -1) continue;
                    var ctx = FindContext(connKey);
                    if (ctx == null) continue;

                    nSettingSum += ctx.SettingRoomCount;
                    nNormalSum += ctx.NormalPlayCount;
                    nAISum += ctx.AIPlayCount;
                    nWaveSum += ctx.WavePlayCount;
                    nRoomSum += ctx.RoomCount;
                }
            }

            var nPlaySum = nNormalSum + nAISum + nWaveSum;
            CServerLog.Debug("[RoomRatio:N({0}),A({1}),W({2})]\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}",
                CServerConfig.GetNormalRatio(), CServerConfig.GetAIRatio(), CServerConfig.GetWaveRatio(),
                nSettingSum, nPlaySum, nNormalSum, nAISum, nWaveSum, nRoomSum);
        }

        /// <summary>0x41E450 (timer 0, every 600 s): AIDebugLogFlag controlled per-GSM state dump.</summary>
        public void PrintAllGsmState()
        {
            if (!CServerConfig.GetAIDebugLogFlag()) return;

            CServerLog.Debug("RoomRatio({0}:{1}:{2})",
                CServerConfig.GetAIRatio(), CServerConfig.GetWaveRatio(), CServerConfig.GetNormalRatio());

            lock (m_pLock)
            {
                for (var i = 0; i < MAX_GSM_SLOT; i++)
                {
                    var connKey = m_aGsmSlots[i];
                    if (connKey == -1) continue;
                    var ctx = FindContext(connKey);
                    if (ctx == null) continue;

                    var nSum = ctx.NormalPlayCount + ctx.AIPlayCount + ctx.WavePlayCount;
                    var szBuf = string.Format("{0}({1}) : {2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9}\t{10}",
                        ctx.IpString, (int) ctx.ServerID,
                        ctx.SettingRoomCount,
                        CServerConfig.GetNormalRatio(), CServerConfig.GetAIRatio(), CServerConfig.GetWaveRatio(),
                        nSum, ctx.NormalPlayCount, ctx.AIPlayCount, ctx.WavePlayCount, ctx.RoomCount);
                    CServerLog.Debug("{0}", szBuf);
                }
            }
        }

        /// <summary>
        ///     0x41D5F5 (timer 0x1E, every 30 s): status report in the original
        ///     "%d\t%d\t%d\t%d\t%d\t%ld\t%ld\t%d" shape. The original pulls six of the eight columns
        ///     from a statistics object outside this module; this rewrite prints the module counters
        ///     it owns in the same column layout.
        /// </summary>
        public void ReportState()
        {
            int nGsmUsed = 0, nMatchUsed = 0;
            lock (m_pLock)
            {
                for (var i = 0; i < MAX_GSM_SLOT; i++)
                    if (m_aGsmSlots[i] != -1) nGsmUsed++;
                for (var i = 0; i < MAX_MATCH_SLOT; i++)
                    if (m_aMatchSlots[i].ConnKey != -1) nMatchUsed++;
            }

            CServerLog.Debug("{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}",
                m_nIdleConnCount, m_nMMCount, m_nGSMCount, nGsmUsed, nMatchUsed,
                (long) m_nTotalSelectCount,
                (long) (m_nAISelectSuccess + m_nWaveSelectSuccess + m_nNormalSelectSuccess),
                nMatchUsed);
        }

        /// <summary>
        ///     0x41D6A0 (timer 0x28, every 3600 s): free disk space check against HDDCheckValueGB.
        ///     The original also notifies the PMS connection ("notify to pms : %s, ret: %d"); this
        ///     rewrite has no PMS client, so only the check and the warning log are implemented.
        /// </summary>
        public void CheckDiskSpace()
        {
            try
            {
                var szRoot = Path.GetPathRoot(AppDomain.CurrentDomain.BaseDirectory);
                if (string.IsNullOrEmpty(szRoot)) return;

                var drive = new DriveInfo(szRoot);
                if (!drive.IsReady) return;

                var nFreeGB = drive.AvailableFreeSpace / (1024L * 1024L * 1024L);
                var nLimitGB = CServerConfig.GetHDDCheckValueGB();
                if (nFreeGB < nLimitGB)
                {
                    CServerLog.Info(
                        "GameMgmt Server has Low space, Please Check HDD, HDD Space Less than {0}GB",
                        nLimitGB);
                    CServerLog.Debug("notify to pms : Low disk space ({0}GB free), ret: -1 (PMS not linked in rewrite)",
                        nFreeGB);
                }
            }
            catch (Exception e)
            {
                CServerLog.Warn("[CGameMgr::CheckDiskSpace] {0}", e.Message);
            }
        }

        #endregion
    }
}
