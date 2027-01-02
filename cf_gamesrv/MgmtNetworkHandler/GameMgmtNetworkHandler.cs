using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Network.Packet;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Host;

using static Network.Protocol.P_SZ;
using static Network.Protocol.GMS_PK;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.MgmtNetworkHandler
{
    /// <summary>
    ///     First = 2 (GameMgmtServer / cf_gms) receive handlers.  cf_gamesrv is a 1.0 server:
    ///     every reply is parsed straight from its 1.0 body layout (see CGmsLink10).
    /// </summary>
    internal class CGameMgmtNetworkHandler : CBaseGameNetworkHandler
    {
        /// <summary>
        ///     2/03 GMSTART_RESULT (0x18): { gsmIP u32, gsmID i16, pad u16, ch u16, room u16,
        ///     gamePort u32, gameAddr u32, eResult u32 }.  Records the GSM key on the room and
        ///     hands the game host endpoint to the normal start-host result path.
        /// </summary>
        private static void OnGMgmtStartingGameResult(CPacket cPacket)
        {
            var b = CGmsLink10.GetBody(cPacket);
            if (b == null || b.Length < 0x18)
            {
                CServerLog.GetLogger().error("[GMGMT_GAMESTART_RESULT] short packet, len : {0}",
                    b == null ? 0 : b.Length);
                return;
            }

            var nGsmIP = CGmsLink10.ReadU32(b, 0x00);
            var nGsmID = CGmsLink10.ReadI16(b, 0x04);
            var nChannelId = CGmsLink10.ReadI16(b, 0x08);
            var nRoomId = CGmsLink10.ReadI16(b, 0x0A);
            var nGamePort = CGmsLink10.ReadU32(b, 0x0C);
            var nGameAddr = CGmsLink10.ReadU32(b, 0x10);
            var nResult = CGmsLink10.ReadU32(b, 0x14);

            CServerLog.GetLogger().info(
                "MGMT_STARTING_GAME_RESULT ({0},{1}) gsmIP {2} gsmID {3} appIP {4} appPort {5} eResult {6}",
                nChannelId, nRoomId, nGsmIP, nGsmID, nGameAddr, nGamePort, nResult);

            if (nChannelId < 0 || nChannelId >= MM_CHANNEL_MAX_COUNT ||
                nRoomId < 0 || nRoomId >= MM_CHANNEL_MAX_ROOM)
            {
                CServerLog.GetLogger().error(
                    "[GMGMT_GAMESTART_RESULT]Invalid Channel/Room : {0} {1}", nChannelId, nRoomId);
                return;
            }

            g_pChannelMgmt.SetRoomGameServerManagerKey(nChannelId, nRoomId, nGsmID, nGsmIP);
            // The 1.0 start-result path recovers the host from sHostTeam/sHostIndex; refresh
            // those legacy fields from the live boss slot before ProcessStartHostResult runs.
            g_pChannelMgmt.SyncHostInfo(nChannelId, nRoomId);
            var cDbgRoom = g_pChannelMgmt.GetRoomInfo(nChannelId, nRoomId);
            CServerLog.GetLogger().info(
                "[GMGMT_START_KEY] ch={0} room={1} gsmKey={2} gsmIP=0x{3:X8} hostTeam={4} hostSlot={5} hostKey={6}",
                nChannelId, nRoomId, nGsmID, nGsmIP,
                cDbgRoom == null ? -99 : cDbgRoom.sHostTeam,
                cDbgRoom == null ? -99 : cDbgRoom.sHostIndex,
                g_pChannelMgmt.GetHostKey(nChannelId, nRoomId));

            var tStartHostResult = new PROTO_START_HOST_RESULT
            {
                gamePort = nGamePort,
                gameAddr = nGameAddr,
                eResult = (START_HOST_RESULT) nResult
            };
            ProcessStartHostResult(nChannelId, nRoomId, ref tStartHostResult, -1);
        }

        /// <summary>2/10 BAN_USER (0x08): { ch u16, room u16, usn u32 }.</summary>
        private static void OnGMgmtBanUser(CPacket cPacket)
        {
            var b = CGmsLink10.GetBody(cPacket);
            if (b == null || b.Length < 0x08)
            {
                CServerLog.GetLogger().info("[GMGMT_BAN_USER] short packet, len : {0}",
                    b == null ? 0 : b.Length);
                return;
            }

            ProcessBanUser(CGmsLink10.ReadI16(b, 0x00), CGmsLink10.ReadI16(b, 0x02),
                CGmsLink10.ReadU32(b, 0x04), cPacket);
        }

        /// <summary>2/11 ROUND_CHANGE_NTY (0x06): { ch u16, room u16, round u8, pad }.</summary>
        private static void OnGMgmtRoundChangeNty(CPacket cPacket)
        {
            var b = CGmsLink10.GetBody(cPacket);
            if (b == null || b.Length < 0x05)
            {
                CServerLog.GetLogger().info("[PROTO_GAMEGT_ROUND_CHANGE_NTY] short packet, len : {0}",
                    b == null ? 0 : b.Length);
                return;
            }

            ProcessEscapeRoundChange(CGmsLink10.ReadI16(b, 0x00), CGmsLink10.ReadI16(b, 0x02), b[0x04]);
        }

        /// <summary>2/12 MAPLOADING_COMPLETE_NTY (0x0C): { ch u16, room u16, u32, u8, pad3 }.</summary>
        private static void OnGMgmtMapLoadingCompleteNty(CPacket cPacket)
        {
            var b = CGmsLink10.GetBody(cPacket);
            if (b == null || b.Length < 0x04)
            {
                CServerLog.GetLogger().info("[PROTOCOL_GMGMT_MAPLOADING_COMPLETE_NTY] short packet, len : {0}",
                    b == null ? 0 : b.Length);
                return;
            }

            CServerLog.GetLogger().info("[PROTOCOL_GMGMT_MAPLOADING_COMPLETE_NTY] CHANNEL({0}), ROOM({1})",
                CGmsLink10.ReadI16(b, 0x00), CGmsLink10.ReadI16(b, 0x02));
        }

        /// <summary>
        ///     2/15 KICK_USER (0x14): { ch u16, room u16, usnLo u32, usnHi u32, team u8, slot u8,
        ///     pad u16, u32 }.  The kick itself is a game-host action; the manager side only
        ///     records it (the 3.0 dispatcher never handled this message either).
        /// </summary>
        private static void OnGMgmtKickUser(CPacket cPacket)
        {
            var b = CGmsLink10.GetBody(cPacket);
            if (b == null || b.Length < 0x14)
            {
                CServerLog.GetLogger().info("[PROTOCOL_GAMEMGT_KICK_USER] short packet, len : {0}",
                    b == null ? 0 : b.Length);
                return;
            }

            CServerLog.GetLogger().info(
                "[PROTOCOL_GAMEMGT_KICK_USER] CHANNEL({0}), ROOM({1}), USN({2}), TEAM({3}), SLOT({4})",
                CGmsLink10.ReadI16(b, 0x00), CGmsLink10.ReadI16(b, 0x02), CGmsLink10.ReadU32(b, 0x04),
                b[0x0C], b[0x0D]);
        }

        private static void LogNotWired10(string szName, CPacket cPacket)
        {
            var b = CGmsLink10.GetBody(cPacket);
            CServerLog.GetLogger().info("[GMS10] {0} not handled yet, dropped (len {1})",
                szName, b == null ? 0 : b.Length);
        }

        public static string OnReceive(CPacket cPacket)
        {
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_MM_SECOND_255:

                    for (short i = 0; i < MM_CHANNEL_MAX_COUNT; i++)
                    for (short j = 0; j < MM_CHANNEL_MAX_ROOM; j++)
                    {
                        SetForceFinishedGame(i, j);
                    }

                    CServerLog.PrintGMGMTDestroyInfo("[PushForceFinishedGame] GMS is Disconnected");
                    
                    return "MM_SECOND_255";
                case PROTOCOL_GMGMT_GSM_TERMINATED:
                    
                    for (short i = 0; i < MM_CHANNEL_MAX_COUNT; i++)
                    for (short j = 0; j < MM_CHANNEL_MAX_ROOM; j++)
                    {
                        var cRoomInfo = g_pChannelMgmt.GetRoomInfo(i, j);
                        SetForceFinishedGame(i, j);
                    }

                    return "GMGMT_GSM_TERMINATED";
                case PROTOCOL_GMGMT_GMSTART_RESULT:
                    OnGMgmtStartingGameResult(cPacket);
                    return "GMGMT_GMSTART_RESULT";
                case PROTOCOL_GMGMT_GMJOIN_RESULT:
                    // 1.0 2/0A (0x14) carries a 1.0 join-host result that is not wired yet.
                    LogNotWired10("2/0A INSERT_CHARACTER_RESULT(0x14)", cPacket);
                    return "GMGMT_GMJOIN_RESULT";
                case PROTOCOL_GMGMT_GAMEFINISHED:
                    // 1.0 2/04 (0x36B0) is a single frame, not the 3.0 head/body pair.
                    LogNotWired10("2/04 FINISHED_GAME(0x36B0)", cPacket);
                    return "GMGMT_GAMEFINISHED";
                case PROTOCOL_GMGMT_UPDATE_CHARACTER_STAT:
                    LogNotWired10("2/06 UPDATE_CHARACTER_STAT(0x370)", cPacket);
                    return "GMGMT_UDT_CHAR_STAT";
                case PROTOCOL_GMGMT_ROUND_CHANGE_NTY:
                    OnGMgmtRoundChangeNty(cPacket);
                    return "GMGMT_ROUND_CHANGE_NTY";
                case PROTOCOL_GMGMT_MAPLOADING_COMPLETE_NTY:
                    OnGMgmtMapLoadingCompleteNty(cPacket);
                    return "GMGMT_MAPLOADING_COMPLETE_NTY";
                case PROTOCOL_GMGMT_BAN_USER:
                    OnGMgmtBanUser(cPacket);
                    return "GMGMT_BAN_USER";
                case PROTOCOL_GMGMT_KICK_USER:
                    OnGMgmtKickUser(cPacket);
                    return "GMGMT_KICK_USER";
                default:
                    CServerLog.GetLogger().info(
                        "unknown gms packet ({0}, {1})",
                        cPacket.GetSecondClass(), cPacket.GetThirdClass());
                    break;
            }

            return null;
        }
    }
}
