using System.Runtime.InteropServices;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;
using static Network.Protocol.SV_PK;
using static Network.Protocol.LG_PK;
using static Network.Protocol.MM_PK;
using static Network.Protocol.CHATTING_PK;
using static Network.Protocol.SP_PK;
using static Network.Protocol.P_IGC;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.MMACTION;
using static Network.Protocol.SPECTATING_PK;
using static Network.Protocol.GMS_PK;
using static Network.Assert.ProtocolAssert;

using static Network.Protocol.P_SZ;
using static cf_gamesrv.Util.GlobalVariable;

using static DBGWMGR.E_GDBGW_DEFS;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static void OnBroadMsgSend(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_CHATTING_SEND tProtoChattingSend = default;
            
            if (cPacket.GetReceivedSize() > Marshal.SizeOf<PROTO_CHATTING_SEND>())
            {
                CServerLog.PrintPrimaryError(
                    "PROTOCOL_BROADMSG_SEND:: err over size wSize[{0}].. usn : [{1}]-[{2}], room[{3}]",
                    cPacket.GetReceivedSize(), cContext.tStatInfo.nUserID, 
                    cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
                return;
            }
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChattingSend, cPacket.GetReceivedSize()) );
            
            var szContent = NativeUtil.BArrToStr(tProtoChattingSend.szContent);

            CMainServer.GetNetworkManager().BroadcastPacket(cContext.nClientKey, 
                PROTOCOL_CHATTING, PROTOCOL_BROADMSG_NOTI, 0, tProtoChattingSend, cPacket.GetReceivedSize());
            CServerLog.PrintChatHistory("[BCAST] {0} : {1}", cContext.tStatInfo.szCallName, szContent);
        }
        
        private static void OnTeamChattingSend(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_CHATTING_SEND tProtoChattingSend = default;
            
            if (cPacket.GetReceivedSize() > Marshal.SizeOf<PROTO_CHATTING_SEND>())
            {
                CServerLog.PrintPrimaryError(
                    "PROTOCOL_TEAM_CHATTING_SEND:: err over size wSize[{0}].. usn : [{1}]-[{2}], room[{3}]",
                    cPacket.GetReceivedSize(), cContext.tStatInfo.nUserID, 
                    cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
                return;
            }

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChattingSend, cPacket.GetReceivedSize()) );

            var szContent = NativeUtil.BArrToStr(tProtoChattingSend.szContent);
            var wMsgLen = (ushort) NativeUtil.strlen(tProtoChattingSend.szContent);

            if (cContext.tStatInfo.iUserInChannelLobby == 3)
            {
                var tSlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, cContext.nClientKey);
                if (tSlotInfo.nClientKey < 0) return;
                if (!tSlotInfo.bPlay) return;
                
                CMainServer.GetNetworkManager().BCastRoomChatting(cContext.nClientKey, PROTOCOL_TEAM_CHATTING_NOTI,
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName, szContent, wMsgLen);
                
                CServerLog.PrintChatHistory("[TEAM] ({0},{1},{2}) [{3}] {4} : {5}", 
                    nChannelID, nRoomID,
                    tSlotInfo.bPlay ? "Y" : "N", tSlotInfo.nTeamIndex,
                    cContext.tStatInfo.szCallName, szContent);
            }
        }
        
        private static void OnMacroChattingSend(CMMUserContext cContext, CPacket cPacket)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            
            PROTO_MACRO_CHATTING_SEND tProtoMacroChattingSend = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMacroChattingSend) );

            var szContent = NativeUtil.BArrToStr(tProtoMacroChattingSend.szContent);
            var wMsgLen = (ushort) NativeUtil.strlen(tProtoMacroChattingSend.szContent);

            if (cContext.tStatInfo.iUserInChannelLobby == 2)
            {
                if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
                {
                    
                }
                else
                {
                    CMainServer.GetNetworkManager().BCastChannelLobbyChatting(cContext.nClientKey,
                        nChannelID, cContext.tStatInfo.szCallName,
                        szContent, wMsgLen);
                }
                
                CServerLog.PrintChatHistory("[MACRO] ({0},{1},{2}) {3} : {4}", 
                    nChannelID, nRoomID,
                    "N", cContext.tStatInfo.szCallName, szContent);
            }

            if (cContext.tStatInfo.iUserInChannelLobby == 3)
            {
                var tSlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, cContext.nClientKey);
                if (tSlotInfo.nClientKey < 0) return;
                
                CServerLog.PrintChatHistory("[MACRO] ({0},{1},{2}) {3} : {4}", 
                    nChannelID, nRoomID,
                    tSlotInfo.bPlay ? "Y" : "N", cContext.tStatInfo.szCallName, szContent);
                
                if (tSlotInfo.bPlay)
                {
                    CMainServer.GetNetworkManager().BCastRoomChatting(cContext.nClientKey, PROTOCOL_MACRO_CHATTING_SEND_NOTI,
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName, tSlotInfo.bPlay, szContent, wMsgLen);
                    return;
                }

                if (szContent != "addbot")
                {
                    CMainServer.GetNetworkManager().BCastRoomChatting(cContext.nClientKey, PROTOCOL_MACRO_CHATTING_SEND_NOTI,
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName, tSlotInfo.bPlay, szContent, wMsgLen);
                    return;
                }

                if (CServerConfig.GetIsBotEnable())
                {
                    var tProtoRoomBotsAddResult = new PROTO_ROOMBOTS_ADD_RESULT();
                    cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(PROTOCOL_ROOMBOTS_ADD_RESULT);
                    cPacket.CopyToUserDataArea(tProtoRoomBotsAddResult);

                    // Alternate teams: the original loop fills the host's own team first
                    // (BL slots 0..n before GR is ever touched), so a single-player room
                    // ends up with everyone on one side and IsAllReady's balance check
                    // (other side == 0) rejects START_GAME forever. Alternating keeps
                    // both sides populated regardless of how many bots are added.
                    for (short i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        var nFirst = (short)(i % 2 == 0 ? TEAM_INDEX_BLACK_LIST : TEAM_INDEX_GLOBAL_RISK);
                        var nSecond = (short)(nFirst == TEAM_INDEX_BLACK_LIST
                            ? TEAM_INDEX_GLOBAL_RISK
                            : TEAM_INDEX_BLACK_LIST);

                        var nSlotIndex = g_pChannelMgmt.AddBot(
                            cContext.tStatInfo.nChannelID,
                            cContext.tStatInfo.nRoomID,
                            nFirst,
                            i);

                        if (nSlotIndex >= 0)
                        {
                            tProtoRoomBotsAddResult.eResult = ROOMBOTSADD.ROOMBOTSADD_SUCCESS;
                            CServer.SendMessage(cContext, cPacket);
                            SendChangeBotsData(CHANGEBOTSDATA.CHANGEBOTSDATA_ADD,
                                nFirst, nSlotIndex, cContext);
                            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE,
                                -1, cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, -1);
                            return;
                        }

                        nSlotIndex = g_pChannelMgmt.AddBot(
                            cContext.tStatInfo.nChannelID,
                            cContext.tStatInfo.nRoomID,
                            nSecond,
                            i);

                        if (nSlotIndex >= 0)
                        {
                            tProtoRoomBotsAddResult.eResult = ROOMBOTSADD.ROOMBOTSADD_SUCCESS;
                            CServer.SendMessage(cContext, cPacket);
                            SendChangeBotsData(CHANGEBOTSDATA.CHANGEBOTSDATA_ADD,
                                nSecond, nSlotIndex, cContext);
                            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE,
                                -1, cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, -1);
                            return;
                        }
                    }
                }
            }
        }

        private static void OnMacroTeamChattingSend(CMMUserContext cContext, CPacket cPacket)
        {
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            
            PROTO_MACRO_CHATTING_SEND tProtoMacroChattingSend = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMacroChattingSend) );

            var szContent = NativeUtil.BArrToStr(tProtoMacroChattingSend.szContent);
            var wMsgLen = (ushort) NativeUtil.strlen(tProtoMacroChattingSend.szContent);

            if (cContext.tStatInfo.iUserInChannelLobby == 3)
            {
                var tSlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, cContext.nClientKey);
                if (tSlotInfo.nClientKey < 0) return;
                if (!tSlotInfo.bPlay) return;
                
                CMainServer.GetNetworkManager().BCastRoomChatting(cContext.nClientKey, PROTOCOL_MACRO_TEAM_CHATTING_NOTI,
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName, szContent, wMsgLen);
                
                CServerLog.PrintChatHistory("[MACRO_TEAM] ({0},{1},{2}) [{3}] {4} : {5}", 
                    nChannelID, nRoomID,
                    tSlotInfo.bPlay ? "Y" : "N", tSlotInfo.nTeamIndex,
                    cContext.tStatInfo.szCallName, szContent);
            }
        }
        
        private static void OnNanoTeamChattingSend(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_CHATTING_SEND tProtoChattingSend = default;
            
            if (cPacket.GetReceivedSize() > Marshal.SizeOf<PROTO_CHATTING_SEND>())
            {
                CServerLog.PrintPrimaryError(
                    "PROTOCOL_NANO_TEAM_CHATTING_SEND:: err over size wSize[{0}].. usn : [{1}]-[{2}], room[{3}]",
                    cPacket.GetReceivedSize(), cContext.tStatInfo.nUserID, 
                    cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
                return;
            }

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChattingSend, cPacket.GetReceivedSize()) );

            var szContent = NativeUtil.BArrToStr(tProtoChattingSend.szContent);
            var wMsgLen = (ushort) NativeUtil.strlen(tProtoChattingSend.szContent);

            if (cContext.tStatInfo.iUserInChannelLobby == 3)
            {
                var tSlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, cContext.nClientKey);
                if (tSlotInfo.nClientKey < 0) return;

                CMainServer.GetNetworkManager().BCastRoomChatting(cContext.nClientKey, PROTOCOL_NANO_TEAM_CHATTING_NOTI,
                    nChannelID, nRoomID, cContext.tStatInfo.szCallName, tSlotInfo.bPlay, szContent, wMsgLen);
                
                CServerLog.PrintChatHistory("[NANO_TEAM] ({0},{1},{2}) [{3}] {4} : {5}", 
                    nChannelID, nRoomID,
                    tSlotInfo.bPlay ? "Y" : "N", tSlotInfo.nTeamIndex,
                    cContext.tStatInfo.szCallName, szContent);
            }
        }
         
        private static void OnChattingSend(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_CHATTING_SEND tProtoChattingSend = default;
            
            if (cPacket.GetReceivedSize() > Marshal.SizeOf<PROTO_CHATTING_SEND>())
            {
                CServerLog.PrintPrimaryError(
                    "PROTOCOL_CHATTING_SEND:: err over size wSize[{0}].. usn : [{1}]-[{2}], room[{3}]",
                    cPacket.GetReceivedSize(), cContext.tStatInfo.nUserID, 
                    cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
                return;
            }

            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChattingSend, cPacket.GetReceivedSize()) );

            var szContent = NativeUtil.BArrToStr(tProtoChattingSend.szContent);
            var wMsgLen = (ushort) NativeUtil.strlen(tProtoChattingSend.szContent);

            if (cContext.tStatInfo.iUserInChannelLobby == 2)
            {
                if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
                {
                    
                }
                else
                {
                    CMainServer.GetNetworkManager().BCastChannelLobbyChatting(cContext.nClientKey,
                        nChannelID, cContext.tStatInfo.szCallName,
                        szContent, wMsgLen);
                }
                
                CServerLog.PrintChatHistory("[NORMAL] ({0},{1},{2}) {3} : {4}", 
                    nChannelID, nRoomID,
                    "N", cContext.tStatInfo.szCallName, szContent);
            }

            if (cContext.tStatInfo.iUserInChannelLobby == 3)
            {
                var tSlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, cContext.nClientKey);
                if (tSlotInfo.nClientKey < 0) return;
                
                CServerLog.PrintChatHistory("[NORMAL] ({0},{1},{2}) {3} : {4}", 
                    nChannelID, nRoomID,
                    tSlotInfo.bPlay ? "Y" : "N", cContext.tStatInfo.szCallName, szContent);
                
                if (tSlotInfo.bPlay)
                {
                    CMainServer.GetNetworkManager().BCastRoomChatting(cContext.nClientKey, PROTOCOL_CHATTING_NOTI,
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName, tSlotInfo.bPlay, szContent, wMsgLen);
                    return;
                }

                if (szContent != "addbot")
                {
                    CMainServer.GetNetworkManager().BCastRoomChatting(cContext.nClientKey, PROTOCOL_CHATTING_NOTI,
                        nChannelID, nRoomID, cContext.tStatInfo.szCallName, tSlotInfo.bPlay, szContent, wMsgLen);
                    return;
                }

                if (CServerConfig.GetIsBotEnable())
                {
                    var tProtoRoomBotsAddResult = new PROTO_ROOMBOTS_ADD_RESULT();
                    cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(PROTOCOL_ROOMBOTS_ADD_RESULT);
                    cPacket.CopyToUserDataArea(tProtoRoomBotsAddResult);

                    // Alternate teams (see OnMacroChattingSend): keep both sides
                    // populated so the START_GAME balance check can pass.
                    for (short i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        var nFirst = (short)(i % 2 == 0 ? TEAM_INDEX_BLACK_LIST : TEAM_INDEX_GLOBAL_RISK);
                        var nSecond = (short)(nFirst == TEAM_INDEX_BLACK_LIST
                            ? TEAM_INDEX_GLOBAL_RISK
                            : TEAM_INDEX_BLACK_LIST);

                        var nSlotIndex = g_pChannelMgmt.AddBot(
                            cContext.tStatInfo.nChannelID,
                            cContext.tStatInfo.nRoomID,
                            nFirst,
                            i);

                        if (nSlotIndex >= 0)
                        {
                            tProtoRoomBotsAddResult.eResult = ROOMBOTSADD.ROOMBOTSADD_SUCCESS;
                            CServer.SendMessage(cContext, cPacket);
                            SendChangeBotsData(CHANGEBOTSDATA.CHANGEBOTSDATA_ADD,
                                nFirst, nSlotIndex, cContext);
                            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE,
                                -1, cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, -1);
                            return;
                        }

                        nSlotIndex = g_pChannelMgmt.AddBot(
                            cContext.tStatInfo.nChannelID,
                            cContext.tStatInfo.nRoomID,
                            nSecond,
                            i);

                        if (nSlotIndex >= 0)
                        {
                            tProtoRoomBotsAddResult.eResult = ROOMBOTSADD.ROOMBOTSADD_SUCCESS;
                            CServer.SendMessage(cContext, cPacket);
                            SendChangeBotsData(CHANGEBOTSDATA.CHANGEBOTSDATA_ADD,
                                nSecond, nSlotIndex, cContext);
                            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE,
                                -1, cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, -1);
                            return;
                        }
                    }
                }
            }
        }

        private static void OnSpeakerNoticeCS(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SPEAKER_NOTICE_CS tProtoNotify = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoNotify) );
            
            if (tProtoNotify.wLen >= MAX_SPEAKER_NOTICE_LENGTH)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_NOTIFY: tProtoNotify.nNotifyLength >= MAX_CHATTING_LENGTH");
                return;
            }

            long nInvenSRL = -1;
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
            {
                var cItem = cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                if (cItem == null || cItem.GetPropertyVal() != IP_MEGAPHONE) continue;
                if (cItem.GetGauge() <= 0) continue;

                if (tProtoNotify.eType == MEGAPHONETYPE.SMALL_MEGAPHONE  && cItem.GetItemCode() == "I0021")
                {
                    nInvenSRL = cItem.GetInvenSRL();
                }
                else if (tProtoNotify.eType == MEGAPHONETYPE.BIG_MEGAPHONE && cItem.GetItemCode() == "I0022")
                {
                    nInvenSRL = cItem.GetInvenSRL();
                }
                else if (tProtoNotify.eType == MEGAPHONETYPE.WORLD_MEGAPHONE && cItem.GetItemCode() == "I0023")
                {
                    nInvenSRL = cItem.GetInvenSRL();
                }
            }

            if (nInvenSRL != -1)
            {
                if (tProtoNotify.eType == MEGAPHONETYPE.SMALL_MEGAPHONE ||
                    tProtoNotify.eType == MEGAPHONETYPE.BIG_MEGAPHONE)
                {
                    var nUseResult = UseFuncItem(cContext, nInvenSRL, true);
                    if (nUseResult > -1)
                        CMegaphone.GetInstance().AddSpeakerNotice(cContext, ref tProtoNotify);
                }
                else if (tProtoNotify.eType == MEGAPHONETYPE.WORLD_MEGAPHONE)
                {
                
                }
            }
        }
        
        private static string OnNetworkChattingMsg(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_CHATTING_SEND:
                    OnChattingSend(cContext, cPacket);
                    return "CHATTING_SEND";
                case PROTOCOL_TEAM_CHATTING_SEND:
                    OnTeamChattingSend(cContext, cPacket);
                    return "TEAM_CHATTING_SEND";
                case PROTOCOL_BROADMSG_SEND:
                    OnBroadMsgSend(cContext, cPacket);
                    return "BROADMSG_SEND";
                case PROTOCOL_MACRO_CHATTING_SEND:
                    OnMacroChattingSend(cContext, cPacket);
                    return "MACRO_CHATTING_SEND";
                case PROTOCOL_MACRO_TEAM_CHATTING_SEND:
                    OnMacroTeamChattingSend(cContext, cPacket);
                    return "MACRO_TEAM_CHATTING_SEND";
                case PROTOCOL_SPEAKER_NOTICE_CS:
                    OnSpeakerNoticeCS(cContext, cPacket);
                    return "SPEAKER_NOTICE_CS";
                case PROTOCOL_NANO_TEAM_CHATTING_SEND:
                    OnNanoTeamChattingSend(cContext, cPacket);
                    return "NANO_TEAM_CHATTING_SEND";
                default:
                    return null;
            }
        }
    }
}