using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using cf_hostsrv.Log;

namespace cf_hostsrv.Net.Udp
{
    /// <summary>Per-peer state of one CUDPDriver conversation (server side).</summary>
    internal sealed class CUdpPeer
    {
        public IPEndPoint Remote;
        public byte[] SessionKey = new byte[16];
        public uint Nonce;
        public bool Connected;
        public DateTime LastSeen = DateTime.UtcNow;

        // ---- receive side ----
        public int RxAckSeq;                       // last in-order guaranteed seq accepted
        public bool NeedsAck;
        public readonly SortedDictionary<int, CUdpProtocol.CUdpFrame> OutOfOrder = new SortedDictionary<int, CUdpProtocol.CUdpFrame>();
        public readonly List<byte> Partial = new List<byte>();
        public bool PartialActive;
        public int RxFrames, RxMessages, TxFrames;

        // ---- send side ----
        public int TxSeq;                          // last guaranteed seq emitted
        public readonly LinkedList<byte[]> SendQueue = new LinkedList<byte[]>();

        public sealed class CSentFrame
        {
            public int Seq;
            public List<byte[]> Chunks;
            public bool TailIncomplete;
            public DateTime SentAt;
            public int Retries;
        }

        public readonly List<CSentFrame> Sent = new List<CSentFrame>();
    }

    internal delegate void UdpMessageHandler(CUdpPeer pPeer, byte[] pMessage);

    /// <summary>
    ///     Pure C# reimplementation of the server half of CF 1.0 CUDPDriver (server.dll 0x10049000..0x10051c00).
    ///     Handles the unconnected handshake (types 0/2/4), connected frame encoding/decoding,
    ///     13-bit reliable sequencing with an 8-slot out-of-order window, SACK masks and retransmission.
    /// </summary>
    internal sealed class CUdpHost
    {
        private readonly int m_nPort;
        private readonly IPAddress m_pBind;
        private Socket m_pSocket;
        private Thread m_pRecvThread;
        private Thread m_pPumpThread;
        private volatile bool m_bRunning;

        private readonly object m_pLock = new object();
        private readonly Dictionary<string, CUdpPeer> m_pPeers = new Dictionary<string, CUdpPeer>();

        // Session key the client must present in handshake type 0 / 2 (driver +0x158).
        private readonly byte[] m_pSessionKey = new byte[16];
        private bool m_bAcceptAnyKey = true;
        private string m_szQuery = "";
        private bool m_bFlag0;
        private byte m_nFlag1;

        public event UdpMessageHandler OnMessage;
        public int Port => m_nPort;
        public bool AcceptAnyKey { get => m_bAcceptAnyKey; set => m_bAcceptAnyKey = value; }
        public string Query { get => m_szQuery; set => m_szQuery = value ?? ""; }
        public bool Flag0 { get => m_bFlag0; set => m_bFlag0 = value; }
        public byte Flag1 { get => m_nFlag1; set => m_nFlag1 = value; }

        public CUdpHost(int nPort, string szBindIP, byte[] pSessionKey = null)
        {
            m_nPort = nPort;
            IPAddress pAddr;
            if (!IPAddress.TryParse(szBindIP ?? "0.0.0.0", out pAddr)) pAddr = IPAddress.Any;
            m_pBind = pAddr;
            if (pSessionKey != null)
            {
                Array.Copy(pSessionKey, m_pSessionKey, Math.Min(16, pSessionKey.Length));
                m_bAcceptAnyKey = false;
            }
        }

        public bool Start()
        {
            try
            {
                m_pSocket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                m_pSocket.Bind(new IPEndPoint(m_pBind, m_nPort));
                m_pSocket.ReceiveBufferSize = 1 << 20;
            }
            catch (Exception e)
            {
                CServerLog.Error("[UDP] bind {0}:{1} failed: {2}", m_pBind, m_nPort, e.Message);
                return false;
            }

            m_bRunning = true;
            m_pRecvThread = new Thread(ReceiveLoop) { IsBackground = true, Name = "UdpRecv-" + m_nPort };
            m_pPumpThread = new Thread(PumpLoop) { IsBackground = true, Name = "UdpPump-" + m_nPort };
            m_pRecvThread.Start();
            m_pPumpThread.Start();
            CServerLog.Info("[UDP] Hosting on {0}:{1}", m_pBind, m_nPort);
            return true;
        }

        public void Stop()
        {
            m_bRunning = false;
            try { m_pSocket?.Close(); } catch { }
            m_pSocket = null;
        }

        private static string KeyOf(IPEndPoint pEp)
        {
            return pEp.Address.ToString() + ":" + pEp.Port;
        }

        // ------------------------------------------------------------------ receive

        private void ReceiveLoop()
        {
            var pBuf = new byte[0x2000];
            var pAny = new IPEndPoint(IPAddress.Any, 0);
            while (m_bRunning)
            {
                try
                {
                    EndPoint pFrom = pAny;
                    var nRead = m_pSocket.ReceiveFrom(pBuf, ref pFrom);
                    if (nRead <= 0) continue;
                    var pRemote = (IPEndPoint)pFrom;
                    var pCopy = new byte[nRead];
                    Buffer.BlockCopy(pBuf, 0, pCopy, 0, nRead);
                    HandleDatagram(pRemote, pCopy);
                }
                catch (SocketException e)
                {
                    if (!m_bRunning) break;
                    if (e.SocketErrorCode == SocketError.ConnectionReset) continue;
                    CServerLog.Warn("[UDP] recv error: {0}", e.Message);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception e)
                {
                    if (!m_bRunning) break;
                    CServerLog.Warn("[UDP] recv error: {0}", e.Message);
                }
            }
        }

        private void HandleDatagram(IPEndPoint pRemote, byte[] pData)
        {
            var szKey = KeyOf(pRemote);
            CUdpPeer pPeer;
            lock (m_pLock) m_pPeers.TryGetValue(szKey, out pPeer);

            // unconnected message? (first 32 bits are the magic)
            CUdpProtocol.CHandshake pHs;
            if (pPeer == null || pPeer.RxMessages == 0)
            {
                if (CUdpProtocol.TryDecodeHandshake(pData, pData.Length, out pHs))
                {
                    HandleHandshake(pRemote, szKey, pHs);
                    return;
                }
            }

            if (pPeer == null)
            {
                CServerLog.Warn("[UDP] {0} unknown peer, {1} bytes: {2}", szKey, pData.Length,
                    CUdpProtocol.HexDump(pData));
                return;
            }

            pPeer.LastSeen = DateTime.UtcNow;

            if (CUdpProtocol.TryDecodeHandshake(pData, pData.Length, out pHs))
            {
                HandleHandshake(pRemote, szKey, pHs);
                return;
            }

            var pFrame = CUdpProtocol.DecodeDatagram(pData, pData.Length);
            if (pFrame == null)
            {
                CServerLog.Warn("[UDP] {0} bad checksum, {1} bytes: {2}", szKey, pData.Length,
                    CUdpProtocol.HexDump(pData));
                return;
            }

            lock (m_pLock)
            {
                pPeer.RxFrames++;
                HandleAckBlock(pPeer, pFrame);
                if (pFrame.HasGuaranteed) HandleGuaranteed(pPeer, pFrame);
                if (pFrame.HasUnguaranteed)
                {
                    foreach (var pMsg in pFrame.UnguarMessages) DeliverMessage(pPeer, pMsg);
                }
            }
        }

        private void HandleHandshake(IPEndPoint pRemote, string szKey, CUdpProtocol.CHandshake pHs)
        {
            CUdpPeer pPeer;
            lock (m_pLock) m_pPeers.TryGetValue(szKey, out pPeer);

            var bKeyOk = m_bAcceptAnyKey || (pHs.Key != null && KeysEqual(pHs.Key, m_pSessionKey));

            switch (pHs.Type)
            {
                case 0:
                    CServerLog.Info("[UDP] Received session confirm from {0} (id={1}) key={2}", pRemote,
                        pHs.Id8, pHs.Key != null ? CUdpProtocol.HexDump(pHs.Key, 16) : "-");
                    if (!bKeyOk)
                    {
                        SendRaw(pRemote, CUdpProtocol.BuildSessionReply(false, null, 0, false, 0));
                        break;
                    }
                    SendRaw(pRemote, CUdpProtocol.BuildSessionReply(true, m_szQuery, pHs.Id8, m_bFlag0, m_nFlag1));
                    lock (m_pLock)
                    {
                        if (pPeer != null) pPeer.Connected = true;
                    }
                    break;

                case 2:
                    CServerLog.Info("[UDP] Received conn request from {0} key={1} nonce={2:x8}", pRemote,
                        pHs.Key != null ? CUdpProtocol.HexDump(pHs.Key, 16) : "-", pHs.Nonce);
                    if (!bKeyOk)
                    {
                        SendRaw(pRemote, CUdpProtocol.BuildConnectReply(false, true));
                        break;
                    }
                    lock (m_pLock)
                    {
                        if (pPeer == null)
                        {
                            pPeer = new CUdpPeer { Remote = pRemote };
                            m_pPeers[szKey] = pPeer;
                        }
                        pPeer.Nonce = pHs.Nonce;
                        if (pHs.Key != null && pPeer.SessionKey[0] == 0) Array.Copy(pHs.Key, pPeer.SessionKey, 16);
                    }
                    SendRaw(pRemote, CUdpProtocol.BuildConnectReply(true));
                    break;

                case 4:
                    SendRaw(pRemote, CUdpProtocol.BuildPingReply(pHs.Token24));
                    break;

                case 5:
                    CServerLog.Info("[UDP] Received ping reply from {0} token={1:x6}", pRemote, pHs.Token24);
                    break;

                default:
                    CServerLog.Warn("[UDP] unhandled handshake type {0} from {1}", pHs.Type, pRemote);
                    break;
            }
        }

        private static bool KeysEqual(byte[] a, byte[] b)
        {
            for (var i = 0; i < 16; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // ------------------------------------------------------------------ ACK handling

        private void HandleAckBlock(CUdpPeer pPeer, CUdpProtocol.CUdpFrame pFrame)
        {
            if (!pFrame.HasAckBlock || pFrame.AckKind != 0) return;
            var nAck = pFrame.AckSeq;
            for (var i = pPeer.Sent.Count - 1; i >= 0; i--)
            {
                var pSent = pPeer.Sent[i];
                if (SeqLe(pSent.Seq, nAck, 12)) pPeer.Sent.RemoveAt(i);
            }
            if (pFrame.HasSack && pFrame.SackMask != 0)
            {
                for (var j = 0; j < 8; j++)
                {
                    if (((pFrame.SackMask >> j) & 1) == 0) continue;
                    var nSeq = (nAck + 2 + j) & CUdpProtocol.SEQ_MASK;
                    for (var i = pPeer.Sent.Count - 1; i >= 0; i--)
                    {
                        if (pPeer.Sent[i].Seq == nSeq) pPeer.Sent.RemoveAt(i);
                    }
                }
            }
        }

        /// <summary>mod-0x2000 comparison: seq a is at or before b (distance &lt;= 0x1000).</summary>
        private static bool SeqLe(int nA, int nB, int nBits)
        {
            var d = (nA - nB) & CUdpProtocol.SEQ_MASK;
            return d == 0 || d >= (1 << 12);
        }

        // ------------------------------------------------------------------ guaranteed receive

        private void HandleGuaranteed(CUdpPeer pPeer, CUdpProtocol.CUdpFrame pFrame)
        {
            var nSeq = pFrame.GuarSeq & CUdpProtocol.SEQ_MASK;
            var nNext = (pPeer.RxAckSeq + 1) & CUdpProtocol.SEQ_MASK;
            if (nSeq == nNext)
            {
                pPeer.RxAckSeq = nSeq;
                pPeer.NeedsAck = true;
                AcceptInOrder(pPeer, pFrame);
                DrainOutOfOrder(pPeer);
                return;
            }

            var nDist = (nSeq - pPeer.RxAckSeq - 1) & CUdpProtocol.SEQ_MASK;
            if (nDist > 0 && nDist <= CUdpProtocol.WINDOW)
            {
                if (!pPeer.OutOfOrder.ContainsKey(nSeq)) pPeer.OutOfOrder[nSeq] = pFrame;
                pPeer.NeedsAck = true;
            }
            else
            {
                // duplicate of an already accepted frame -> re-ack
                pPeer.NeedsAck = true;
            }
        }

        private void DrainOutOfOrder(CUdpPeer pPeer)
        {
            while (pPeer.OutOfOrder.Count > 0)
            {
                var nNext = (pPeer.RxAckSeq + 1) & CUdpProtocol.SEQ_MASK;
                CUdpProtocol.CUdpFrame pF;
                if (!pPeer.OutOfOrder.TryGetValue(nNext, out pF)) break;
                pPeer.OutOfOrder.Remove(nNext);
                pPeer.RxAckSeq = nNext;
                AcceptInOrder(pPeer, pF);
            }
        }

        /// <summary>
        ///     Reassembly of the guaranteed chunk stream of one in-order frame, matching the reader
        ///     0x1004e50d: chunks are complete messages, except when GuarTailIncomplete is set the last
        ///     chunk continues in the next frame; a continuation frame's first chunk is appended to the
        ///     pending message.
        /// </summary>
        private void AcceptInOrder(CUdpPeer pPeer, CUdpProtocol.CUdpFrame pFrame)
        {
            var pChunks = pFrame.GuarChunks;
            if (pChunks == null || pChunks.Count == 0) return;
            var n = pChunks.Count;
            var nStart = 0;
            var bWasPartial = pPeer.PartialActive;

            if (pPeer.PartialActive)
            {
                pPeer.Partial.AddRange(pChunks[0]);
                var bComplete = !pFrame.GuarTailIncomplete || n > 1;
                if (bComplete)
                {
                    var pMsg = pPeer.Partial.ToArray();
                    pPeer.Partial.Clear();
                    pPeer.PartialActive = false;
                    DeliverMessage(pPeer, pMsg);
                }
                nStart = 1;
            }

            var nLast = pFrame.GuarTailIncomplete ? n - 2 : n - 1;
            for (var i = nStart; i <= nLast; i++) DeliverMessage(pPeer, pChunks[i]);

            if (pFrame.GuarTailIncomplete && !(bWasPartial && n == 1))
            {
                if (!pPeer.PartialActive)
                {
                    pPeer.Partial.Clear();
                    pPeer.PartialActive = true;
                }
                pPeer.Partial.AddRange(pChunks[n - 1]);
            }
        }

        private void DeliverMessage(CUdpPeer pPeer, byte[] pMsg)
        {
            if (pMsg == null || pMsg.Length == 0) return;
            pPeer.RxMessages++;
            // CNetMgr packet layer: 8-bit packet id followed by the packet body (0x1002ef7a / 0x1002eda5).
            var pR = new BitReader(pMsg);
            var nPid = (int)pR.ReadBits(8);
            CServerLog.Info("[UDP] {0} msg #{1} packet id={2} len={3} data={4}", pPeer.Remote, pPeer.RxMessages,
                nPid, pMsg.Length, CUdpProtocol.HexDump(pMsg, 48));
            var pHandler = OnMessage;
            if (pHandler != null)
            {
                try
                {
                    pHandler(pPeer, pMsg);
                }
                catch (Exception e)
                {
                    CServerLog.Warn("[UDP] message handler error: {0}", e.Message);
                }
            }
        }

        // ------------------------------------------------------------------ send pump

        private void PumpLoop()
        {
            var pLastKeep = DateTime.UtcNow;
            while (m_bRunning)
            {
                try
                {
                    List<CUdpPeer> pPeers;
                    lock (m_pLock) pPeers = new List<CUdpPeer>(m_pPeers.Values);

                    foreach (var pPeer in pPeers) PumpPeer(pPeer);

                    if ((DateTime.UtcNow - pLastKeep).TotalMilliseconds >= 200)
                    {
                        pLastKeep = DateTime.UtcNow;
                        lock (m_pLock) CheckTimeouts();
                    }
                }
                catch (Exception e)
                {
                    if (m_bRunning) CServerLog.Warn("[UDP] pump error: {0}", e.Message);
                }
                Thread.Sleep(10);
            }
        }

        private void CheckTimeouts()
        {
            var pDead = new List<string>();
            foreach (var kv in m_pPeers)
            {
                if ((DateTime.UtcNow - kv.Value.LastSeen).TotalSeconds > 30) pDead.Add(kv.Key);
            }
            foreach (var k in pDead) m_pPeers.Remove(k);
        }

        private void PumpPeer(CUdpPeer pPeer)
        {
            CUdpProtocol.CUdpFrame pFrame = null;

            lock (m_pLock)
            {
                var pAck = BuildAckBlock(pPeer);

                // retransmit: re-send unacked frames older than 250 ms
                CUdpPeer.CSentFrame pResend = null;
                for (var i = 0; i < pPeer.Sent.Count; i++)
                {
                    var pS = pPeer.Sent[i];
                    if ((DateTime.UtcNow - pS.SentAt).TotalMilliseconds < 250) continue;
                    if (pResend == null || pS.SentAt < pResend.SentAt) pResend = pS;
                }
                if (pResend != null)
                {
                    pResend.SentAt = DateTime.UtcNow;
                    pResend.Retries++;
                    pFrame = new CUdpProtocol.CUdpFrame
                    {
                        HasGuaranteed = true,
                        GuarSeq = pResend.Seq,
                        GuarTailIncomplete = pResend.TailIncomplete,
                        GuarChunks = pResend.Chunks
                    };
                    if (pAck != null) CopyAck(pAck, pFrame);
                    CServerLog.Info("[UDP] {0} resend frame {1}", pPeer.Remote, pResend.Seq);
                }
                else if (pPeer.SendQueue.Count > 0 || pAck != null)
                {
                    pFrame = new CUdpProtocol.CUdpFrame();
                    if (pAck != null) CopyAck(pAck, pFrame);
                    if (pPeer.SendQueue.Count > 0) BuildGuaranteed(pPeer, pFrame);
                    if (pFrame.HasAckBlock || pFrame.HasGuaranteed)
                    {
                        pPeer.NeedsAck = false;
                    }
                    else
                    {
                        pFrame = null;
                    }
                }
            }

            if (pFrame == null) return;
            var pBytes = CUdpProtocol.EncodeDatagram(pFrame);
            SendRaw(pPeer.Remote, pBytes);
            lock (m_pLock) pPeer.TxFrames++;
        }

        private static void CopyAck(CUdpProtocol.CUdpFrame pAck, CUdpProtocol.CUdpFrame pDst)
        {
            pDst.HasAckBlock = true;
            pDst.AckKind = pAck.AckKind;
            pDst.AckSeq = pAck.AckSeq;
            pDst.HasSack = pAck.HasSack;
            pDst.SackMask = pAck.SackMask;
            pDst.CtrlValue = pAck.CtrlValue;
        }

        private CUdpProtocol.CUdpFrame BuildAckBlock(CUdpPeer pPeer)
        {
            var nMask = 0;
            foreach (var nSeq in pPeer.OutOfOrder.Keys)
            {
                var nBit = (nSeq - pPeer.RxAckSeq - 2) & CUdpProtocol.SEQ_MASK;
                if (nBit >= 0 && nBit < 8) nMask |= 1 << nBit;
            }
            if (!pPeer.NeedsAck && nMask == 0) return null;
            return new CUdpProtocol.CUdpFrame
            {
                HasAckBlock = true,
                AckKind = 0,
                AckSeq = pPeer.RxAckSeq,
                HasSack = nMask != 0,
                SackMask = nMask
            };
        }

        private static int VarIntBits(uint v)
        {
            var n = 8;
            if (v <= 0x7F) return n;
            n = 12;
            v >>= 7;
            if (v <= 7) return n;
            n = 13;
            v >>= 3;
            while (v != 0)
            {
                n += 2;
                v >>= 1;
            }
            return n;
        }

        /// <summary>
        ///     Pack queued guaranteed messages into one frame (0x1004f3a2): as many whole messages as fit
        ///     in the 0x2260-bit budget; a message that does not fit is split at a byte boundary and the
        ///     remainder stays queued as a continuation (GuarTailIncomplete = 1).
        /// </summary>
        private void BuildGuaranteed(CUdpPeer pPeer, CUdpProtocol.CUdpFrame pFrame)
        {
            const int nBudget = 7600; // bits left for the chunk stream inside an 8800 bit frame
            var pChunks = new List<byte[]>();
            var nUsed = 0;
            var bTailIncomplete = false;

            while (pPeer.SendQueue.Count > 0)
            {
                var pMsg = pPeer.SendQueue.First.Value;
                var nNeed = VarIntBits((uint)pMsg.Length) + pMsg.Length * 8;
                if (nUsed + nNeed + 16 <= nBudget)
                {
                    pChunks.Add(pMsg);
                    nUsed += nNeed + 2;
                    pPeer.SendQueue.RemoveFirst();
                    continue;
                }

                // split: take the longest byte prefix that fits
                var nAvail = nBudget - nUsed - 16;
                if (nAvail < 8 + 16) break; // nothing usable; try next pump
                var nMaxBytes = (nAvail - 13) / 8;
                if (nMaxBytes <= 0) break;
                if (nMaxBytes >= pMsg.Length) nMaxBytes = pMsg.Length - 1;
                var pPart = new byte[nMaxBytes];
                Buffer.BlockCopy(pMsg, 0, pPart, 0, nMaxBytes);
                var pRest = new byte[pMsg.Length - nMaxBytes];
                Buffer.BlockCopy(pMsg, nMaxBytes, pRest, 0, pRest.Length);
                pPeer.SendQueue.First.Value = pRest;
                pChunks.Add(pPart);
                bTailIncomplete = true;
                break;
            }

            if (pChunks.Count == 0) return;

            var nSeq = (pPeer.TxSeq + 1) & CUdpProtocol.SEQ_MASK;
            pPeer.TxSeq = nSeq;
            pFrame.HasGuaranteed = true;
            pFrame.GuarSeq = nSeq;
            pFrame.GuarTailIncomplete = bTailIncomplete;
            pFrame.GuarChunks = pChunks;

            pPeer.Sent.Add(new CUdpPeer.CSentFrame
            {
                Seq = nSeq,
                Chunks = pChunks,
                TailIncomplete = bTailIncomplete,
                SentAt = DateTime.UtcNow
            });
        }

        private void SendRaw(IPEndPoint pTo, byte[] pData)
        {
            try
            {
                var pSock = m_pSocket;
                if (pSock == null) return;
                pSock.SendTo(pData, pTo);
            }
            catch (Exception e)
            {
                CServerLog.Warn("[UDP] sendto {0} failed: {1}", pTo, e.Message);
            }
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Queue a reliable message (one CNetMgr packet: 8-bit id + body) to a peer.</summary>
        public bool SendGuaranteed(string szRemoteKey, byte[] pMessage)
        {
            CUdpPeer pPeer;
            lock (m_pLock)
            {
                if (!m_pPeers.TryGetValue(szRemoteKey, out pPeer)) return false;
                pPeer.SendQueue.AddLast(pMessage);
                return true;
            }
        }
    }
}
