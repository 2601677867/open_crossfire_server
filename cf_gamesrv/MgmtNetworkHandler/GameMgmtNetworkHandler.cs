using System.Linq;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Host;
using Network.Server;

using static Network.Protocol.P_SZ;
using static Network.Protocol.GMS_PK;
using static cf_gamesrv.Util.GlobalVariable;
using static Network.Assert.ProtocolAssert;

namespace cf_gamesrv.MgmtNetworkHandler
{
    internal class CGameMgmtNetworkHandler : CBaseGameNetworkHandler
    {
        private static void OnGMgmtStaringGameResult(CPacket cPacket)
        {
            PROTO_GMGMT_STARTING_GAME_RESULT tStartingGameResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tStartingGameResult) );
           
            if (tStartingGameResult.m_nChannelId >= 0 && tStartingGameResult.m_nChannelId < MM_CHANNEL_MAX_COUNT &&
                tStartingGameResult.m_nRoomId >= 0 && tStartingGameResult.m_nRoomId < MM_CHANNEL_MAX_ROOM)
            {
                CServerLog.GetLogger().info(
                    "MGMT_STARTING_GAME_RESULT ({0},{1}) gmsIP {2} gsmIP {3} appIP {4} appPort {5} eResult {6}",
                    tStartingGameResult.m_nChannelId, tStartingGameResult.m_nRoomId,
                    tStartingGameResult.m_dwGMSAddrInet, tStartingGameResult.m_dwGSMAddrInet,
                    tStartingGameResult.tStartHostResult.gameAddr, tStartingGameResult.tStartHostResult.gamePort,
                    (int)tStartingGameResult.tStartHostResult.eResult);
                tStartingGameResult.m_dwGSMAddrInet = tStartingGameResult.m_dwGMSAddrInet;
                tStartingGameResult.tStartHostResult.gameAddr = tStartingGameResult.m_dwGMSAddrInet;
                
                g_pChannelMgmt.SetRoomGameServerManagerKey(
                    tStartingGameResult.m_nChannelId, tStartingGameResult.m_nRoomId, ref tStartingGameResult);
                ProcessStartHostResult(
                    tStartingGameResult.m_nChannelId, tStartingGameResult.m_nRoomId, 
                    ref tStartingGameResult.tStartHostResult, -1);
            }
            else
            {
                CServerLog.GetLogger().error(
                    "[GMGMT_GAMESTART_RESULT]Invalid Channel/Room : {0} {1}",
                    tStartingGameResult.m_nChannelId, tStartingGameResult.m_nRoomId);
                return;
            }
        }

        private static void OnGMgmtInsertCharacterResult(CPacket cPacket)
        {
            PROTO_GMGMT_INSERT_CHARACTER_RESULT tInsertCharacterResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tInsertCharacterResult) );
            
            CServerLog.GetLogger().info("[OnGMgmtInsertCharacterResult] USN {0} / MM {1}, CH {2}, RM {3}",
                tInsertCharacterResult.tProtoJoinHostResult.iUserID,
                tInsertCharacterResult.m_nMMKey,
                tInsertCharacterResult.m_nChannelId,
                tInsertCharacterResult.m_nRoomId);
            
            if (tInsertCharacterResult.m_nChannelId >= 0 && tInsertCharacterResult.m_nChannelId < MM_CHANNEL_MAX_COUNT &&
                tInsertCharacterResult.m_nRoomId >= 0 && tInsertCharacterResult.m_nRoomId < MM_CHANNEL_MAX_ROOM)
            {
                tInsertCharacterResult.tProtoJoinHostResult.gameAddr = tInsertCharacterResult.m_dwGMSAddrInet;
                ProcessJoinHostResult(
                    tInsertCharacterResult.m_nChannelId, tInsertCharacterResult.m_nRoomId, 
                    ref tInsertCharacterResult.tProtoJoinHostResult);
            }
            else
            {
                CServerLog.GetLogger().error("[GMGMT_GAMEJOIN_RESULT]Invalid Channel/Room : {0} {1}",
                    tInsertCharacterResult.m_nChannelId, tInsertCharacterResult.m_nRoomId);
                return;
            }
        }

        private static void OnGameFinished(CPacket cPacket)
        {
            var iGMSIndex = cPacket.GetThirdClass();
            var cConnection = CGMSConnHandlerList.GetInstance().GetConnection(iGMSIndex);
            if (cConnection == null)
            {
                CServerLog.GetLogger().info("[GMGMT_GAMEFINISHED]Invalid Gms Index : {0}", iGMSIndex);
                return;
            }
            
            if (cConnection.CopyProtoFinishedGame(cPacket) && cConnection.IsFinishedGamePacketValid())
            {
                cConnection.ProcessGameFinished(ref cConnection.GetProtoFinishedGame());
            }
        }

        private static void OnGMgmtUpdateCharacterStat(CPacket cPacket)
        {
            PROTO_GMGMT_UPDATE_CHARACTER_STAT tUpdateCharacterStat = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tUpdateCharacterStat) );
            
            if (tUpdateCharacterStat.nChannelNumber >= 0 &&
                tUpdateCharacterStat.nChannelNumber <= MM_CHANNEL_MAX_COUNT &&
                tUpdateCharacterStat.nRoomNumber >= 0 &&
                tUpdateCharacterStat.nRoomNumber <= MM_CHANNEL_MAX_ROOM)
            {
                ProcessHostUserStat(
                    tUpdateCharacterStat.nChannelNumber,
                    tUpdateCharacterStat.nRoomNumber,
                    ref tUpdateCharacterStat.tUserStat,
                    -1);
            }
            else
            {
                CServerLog.GetLogger().info(
                    "[GMGMT_UPDATE_CHARACTER_STAT]Invalid Channel/Room : {0}, {1}", 
                    tUpdateCharacterStat.nChannelNumber, tUpdateCharacterStat.nRoomNumber);
            }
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
                    OnGMgmtStaringGameResult(cPacket);
                    return "GMGMT_GMSTART_RESULT";
                case PROTOCOL_GMGMT_GMJOIN_RESULT:
                    OnGMgmtInsertCharacterResult(cPacket);
                    return "GMGMT_GMJOIN_RESULT";
                case PROTOCOL_GMGMT_GAMEFINISHED:
                    return "GMGMT_GAMEFINISHED";
                case PROTOCOL_GMGMT_GAMEFINISHED_HEAD:
                    OnGameFinished(cPacket);
                    return "GMGMT_GAMEFINISHED_HEAD";
                case PROTOCOL_GMGMT_GAMEFINISHED_BODY:
                    OnGameFinished(cPacket);
                    return "GMGMT_GAMEFINISHED_USER";
                case PROTOCOL_GMGMT_UPDATE_CHARACTER_STAT:
                    OnGMgmtUpdateCharacterStat(cPacket);
                    return "GMGMT_UDT_CHAR_STAT";
                case PROTOCOL_GMGMT_ROUND_CHANGE_NTY:
                    ProcessEscapeRoundChange(cPacket);
                    return "GMGMT_ROUND_CHANGE_NTY";
                case PROTOCOL_GMGMT_MAPLOADING_COMPLETE_NTY:
                    return "GMGMT_MAPLOADING_COMPLETE_NTY";
                case PROTOCOL_GMGMT_BAN_USER:
                    ProcessBanUser(cPacket);
                    return "GMGMT_BAN_USER";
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