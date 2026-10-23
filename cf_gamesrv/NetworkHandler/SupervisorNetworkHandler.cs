using System.Runtime.InteropServices;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.SV_PK;
using static Network.Protocol.LG_PK;
using static Network.Protocol.MM_PK;
using static Network.Protocol.LMS_PK;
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
using static Network.Protocol.SP_PK.GM_MACRO;
using static Network.Protocol.SP_PK.SP_RESULT;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static void OnSPNotifySend(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_NOTIFY_SEND tProtoNotifySend = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoNotifySend) );
            
            CMainServer.GetNetworkManager().BroadcastPacket(
                PROTOCOL_SUPERVISOR,
                PROTOCOL_SUPERVISOR_NOTIFY_SEND_NOTIFY,
                tProtoNotifySend);
        }
        
        private static void OnSPNotifySendChannel(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_NOTIFY_SEND_CH tProtoNotifySendCh = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoNotifySendCh) );
            
            if (tProtoNotifySendCh.nChannel < 0 || tProtoNotifySendCh.nChannel >= MM_CHANNEL_MAX_COUNT)
                return;

            var tProtoNotifySendChNty = new PROTO_SUPERVISOR_NOTIFY_SEND_CH_NTY();
            NativeUtil.strncpy(ref tProtoNotifySendChNty.aszCharacterName,
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            tProtoNotifySendChNty.tProtoNotifySendCh = tProtoNotifySendCh;
            
            CMainServer.GetNetworkManager().BCastChannelSend(
                -1,
                (short) tProtoNotifySendCh.nChannel,
                PROTOCOL_SUPERVISOR,
                PROTOCOL_SUPERVISOR_NOTIFY_SEND_CH_NOTIFY,
                0,
                tProtoNotifySendChNty.tProtoNotifySendCh,
                NativeUtil.strlen(tProtoNotifySendChNty.tProtoNotifySendCh.aszContent) + 1);
        }

        private static void OnSPNotify(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_NOTIFY tProtoNotify = default;
            var iLen = cPacket.CopyFromUserDataAreaRanged(ref tProtoNotify);
            
            if (iLen != SIZEOF_NOTIFY(ref tProtoNotify))
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_NOTIFY: iLen != SIZEOF_NOTIFY(&tProtoNotify)");
                return;
            }

            if (tProtoNotify.nNotifyLength >= MAX_CHATTING_LENGTH)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_NOTIFY: tProtoNotify.nNotifyLength >= MAX_CHATTING_LENGTH");
                return;
            }

            tProtoNotify.aszContent[tProtoNotify.nNotifyLength] = 0;

            var tProtoMgmtNotify = new PROTO_MGMT_SUPERVISOR_NOTIFY();
            tProtoMgmtNotify.nServerNo = tProtoNotify.nServerNo;
            tProtoMgmtNotify.nChannelNo = tProtoNotify.nChannelNo;
            tProtoMgmtNotify.nNotifyLength = tProtoNotify.nNotifyLength;
            NativeUtil.strncpy(ref tProtoMgmtNotify.aszCharacterName, 
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            tProtoMgmtNotify.aszContent = tProtoNotify.aszContent;
            
            var cSirPacket = new CSirPacket();
            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_NOTIFY);
            cSirPacket.CopyToUserDataArea(tProtoMgmtNotify);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPRolling(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_ROLLING tProtoRolling = default;
            var iLen = cPacket.CopyFromUserDataAreaRanged(ref tProtoRolling);
            
            if (iLen != SIZEOF_ROLLING(ref tProtoRolling))
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_ROLLING: iLen != SIZEOF_ROLLING(&tProtoRolling)");
                return;
            }

            if (tProtoRolling.nRollLength >= MAX_CHATTING_LENGTH)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_ROLLING: tProtoRolling.nRollLength >= MAX_CHATTING_LENGTH");
                return;
            }
            
            tProtoRolling.aszContent[tProtoRolling.nRollLength] = 0;

            var tProtoMgmtRolling = new PROTO_MGMT_SUPERVISOR_ROLLING();
            tProtoMgmtRolling.tProtoRolling = tProtoRolling;
            
            var cSirPacket = new CSirPacket();
            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_ROLLING);
            cSirPacket.CopyToUserDataArea(tProtoMgmtRolling);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }

        private static void OnSPRollStop(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_ROLLSTOP tProtoRollStop = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoRollStop) );
            
            var tProtoMgmtRollStop = new PROTO_MGMT_SUPERVISOR_ROLLSTOP();
            tProtoMgmtRollStop.nServerNo = tProtoRollStop.nServerNo;
            tProtoMgmtRollStop.nChannelNo = tProtoRollStop.nChannelNo;
            
            var cSirPacket = new CSirPacket();
            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_ROLLSTOP);
            cSirPacket.CopyToUserDataArea(tProtoMgmtRollStop);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPKick(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_KICK tProtoKick = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoKick) );
            
            var nTime = NativeUtil.GetTimestamp();
            switch (tProtoKick.eMacro)
            {
                case GM_MACRO_5_MINS:
                    nTime += 5 * 60;
                    break;
                case GM_MACRO_ETERNAL:
                    nTime = 0;
                    break;
                case GM_MACRO_10_DAYS:
                    nTime += 10 * 24 * 60 * 60;
                    break;
                case GM_MACRO_30_DAYS:
                    nTime += 30 * 24 * 60 * 60;
                    break;
                case GM_MACRO_90_DAYS:
                    nTime += 90 * 24 * 60 * 60;
                    break;
                default:
                    nTime += 5 * 60;
                    CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_KICK: NOT defined GM_MACRO !!! ");
                    break;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(STORE_SUPERVISOR_BANISH, out var cParser, 
                CBase64.Encode(NativeUtil.BArrToStr(tProtoKick.aszCharacterName)), nTime);
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_KICK: (bSuccess != TRUE)");
                return;
            }

            if (cParser.IsResultError())
            {
                var tProtoKickResult = new PROTO_SUPERVISOR_KICK_RESULT();
                tProtoKickResult.aszCharacterName = tProtoKick.aszCharacterName;
                tProtoKickResult.eResult = SP_RESULT_ERROR;
                
                cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
                cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_KICK_RESULT);
                cPacket.CopyToUserDataArea(tProtoKickResult);
                CServer.SendMessage(cContext, cPacket);
                
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_KICK: (g_cGDBGWParser.dbqueryfailed() == TRUE)");
                return;
            }
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtKick = new PROTO_MGMT_SUPERVISOR_KICK();
            tProtoMgmtKick.nRequesterUSN = cContext.tStatInfo.nUserID;
            tProtoMgmtKick.nTargetUSN = cParser.GetLong(1);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_KICK);
            cSirPacket.CopyToUserDataArea(tProtoMgmtKick);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPQKick(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_KICK tProtoQKick = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoQKick) );

            var bSuccess = CServerDataManager.ExecuteGameQuery(QUERY_SUPERVISOR_GET_USN, out var cParser, 
                CBase64.Encode(NativeUtil.BArrToStr(tProtoQKick.aszCharacterName)));
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_QKICK: (bSuccess != TRUE)");
                return;
            }

            if (cParser.IsResultError())
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_QKICK: (g_cGDBGWParser.dbqueryfailed() == TRUE)");
                return;
            }

            if (cParser.RowCount == 0)
            {
                var tProtoQKickResult = new PROTO_SUPERVISOR_KICK_RESULT();
                tProtoQKickResult.aszCharacterName = tProtoQKick.aszCharacterName;
                tProtoQKickResult.eResult = SP_RESULT_ERROR;
                
                cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
                cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_QKICK_RESULT);
                cPacket.CopyToUserDataArea(tProtoQKickResult);
                CServer.SendMessage(cContext, cPacket);
                
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_QKICK: (NO_MORE_ROWS == status)");
                return;
            }
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtQKick = new PROTO_MGMT_SUPERVISOR_QKICK();
            tProtoMgmtQKick.nRequesterUSN = cContext.tStatInfo.nUserID;
            tProtoMgmtQKick.nTargetUSN = cParser.GetLong(1);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_QKICK);
            cSirPacket.CopyToUserDataArea(tProtoMgmtQKick);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPWhisper(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_WHISPER tProtoWhisper = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataAreaRanged(ref tProtoWhisper) > 0 );
            
            tProtoWhisper.aszContent[MAX_CHATTING_LENGTH - 1] = 0;

            var cSirPacket = new CSirPacket();
            var tProtoMgmtWhisper = new PROTO_MGMT_SUPERVISOR_WHISPER();
            tProtoMgmtWhisper.nRequesterUSN = cContext.tStatInfo.nUserID;
            NativeUtil.strncpy(ref tProtoMgmtWhisper.aszRequesterCharacterName,
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            tProtoMgmtWhisper.aszTargetCharacterName = tProtoWhisper.aszCharacterName;
            tProtoMgmtWhisper.aszContent = tProtoWhisper.aszContent;

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_WHISPER);
            cSirPacket.CopyToUserDataArea(tProtoMgmtWhisper);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }

        private static void OnSPChangeTitle(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_CHANGE_TITLE tProtoChangeTitle = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChangeTitle) );

            if (g_pChannelMgmt.SetRoomTitle(cContext.tStatInfo.nChannelID, tProtoChangeTitle.nRoomNumbber,
                NativeUtil.BArrToStr(tProtoChangeTitle.aszNewRoomName)))
            {
                SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, 
                    -1, cContext.tStatInfo.nChannelID, tProtoChangeTitle.nRoomNumbber);
            }
        }

        private static void OnSPChatOff(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_CHATOFF tProtoChatOff = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChatOff) );

            var nTime = NativeUtil.GetTimestamp() + 5 * 60;
            var bSuccess = CServerDataManager.ExecuteGameSP(STORE_SUPERVISOR_MUTE, out var cParser,
                CBase64.Encode(NativeUtil.BArrToStr(tProtoChatOff.aszCharacterName)), nTime);
            
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_CHATOFF: (bSuccess != TRUE)");
                return;
            }

            if (cParser.IsResultError())
            {
                var tProtoChatOffResult = new PROTO_SUPERVISOR_CHATOFF_RESULT();
                tProtoChatOffResult.aszCharacterName = tProtoChatOff.aszCharacterName;
                tProtoChatOffResult.eResult = SP_RESULT_ERROR;
                
                cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
                cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_CHATOFF_RESULT);
                cPacket.CopyToUserDataArea(tProtoChatOffResult);
                CServer.SendMessage(cContext, cPacket);
                
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_CHATOFF: (g_cGDBGWParser.dbqueryfailed() == TRUE)");
                return;
            }
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtChatOff = new PROTO_MGMT_SUPERVISOR_CHATOFF();
            tProtoMgmtChatOff.nRequesterUSN = cContext.tStatInfo.nUserID;
            tProtoMgmtChatOff.nTargetUSN = cParser.GetLong(1);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_CHATOFF);
            cSirPacket.CopyToUserDataArea(tProtoMgmtChatOff);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPChatOn(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_CHATON tProtoChatOn = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChatOn) );

            var nTime = NativeUtil.GetTimestamp();
            var bSuccess = CServerDataManager.ExecuteGameSP(STORE_SUPERVISOR_MUTE, out var cParser,
                CBase64.Encode(NativeUtil.BArrToStr(tProtoChatOn.aszCharacterName)), nTime);
            
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_CHATON: (bSuccess != TRUE)");
                return;
            }

            if (cParser.IsResultError())
            {
                var tProtoChatOnResult = new PROTO_SUPERVISOR_CHATON_RESULT();
                tProtoChatOnResult.aszCharacterName = tProtoChatOn.aszCharacterName;
                tProtoChatOnResult.eResult = SP_RESULT_ERROR;
                
                cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
                cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_CHATON_RESULT);
                cPacket.CopyToUserDataArea(tProtoChatOnResult);
                CServer.SendMessage(cContext, cPacket);
                
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_CHATON: (g_cGDBGWParser.dbqueryfailed() == TRUE)");
                return;
            }
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtChatOn = new PROTO_MGMT_SUPERVISOR_CHATON();
            tProtoMgmtChatOn.nRequesterUSN = cContext.tStatInfo.nUserID;
            tProtoMgmtChatOn.nTargetUSN = cParser.GetLong(1);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_CHATON);
            cSirPacket.CopyToUserDataArea(tProtoMgmtChatOn);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPUnblock(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SUPERVISOR_UNBLOCK tProtoUnblock = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoUnblock) );
            
            var nTime = NativeUtil.GetTimestamp();
            
            var bSuccess = CServerDataManager.ExecuteGameSP(STORE_SUPERVISOR_BANISH, out var cParser, 
                CBase64.Encode(NativeUtil.BArrToStr(tProtoUnblock.aszCharacterName)), nTime);
            if (!bSuccess)
            {
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_UNBLOCK: (bSuccess != TRUE)");
                return;
            }

            var tProtoUnblockResult = new PROTO_SUPERVISOR_UNBLOCK_RESULT();
            tProtoUnblockResult.aszCharacterName = tProtoUnblock.aszCharacterName;
            tProtoUnblockResult.eResult = SP_RESULT_SUCCESS;
            
            if (cParser.IsResultError())
            {
                tProtoUnblockResult.eResult = SP_RESULT_ERROR;
                CServerLog.GetLogger().error("PROTOCOL_SUPERVISOR_UNBLOCK: (g_cGDBGWParser.dbqueryfailed() == TRUE)");
            }
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_UNBLOCK_RESULT);
            cPacket.CopyToUserDataArea(tProtoUnblockResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static string OnSupervisorMsg(CMMUserContext cContext, CPacket cPacket)
        {
            if (!cContext.tStatInfo.bSupervisor)
            {
                CServerLog.PrintPrimaryError(
                    "Failed to {0} @ {1} - {2}",
                    "CBaseGameNetworkHandler::OnSupervisorMsg",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName);
            }
            
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_SUPERVISOR_NOTIFY_SEND:
                    OnSPNotifySend(cContext, cPacket);
                    return "SP_NOTIFY_SEND";
                case PROTOCOL_SUPERVISOR_NOTIFY_SEND_CH:
                    OnSPNotifySendChannel(cContext, cPacket);
                    return "SP_NOTIFY_SEND";
                case PROTOCOL_SUPERVISOR_NOTIFY:
                    OnSPNotify(cContext, cPacket);
                    return "SP_NOTIFY";
                case PROTOCOL_SUPERVISOR_ROLLING:
                    OnSPRolling(cContext, cPacket);
                    return "SP_ROLLING";
                case PROTOCOL_SUPERVISOR_ROLLSTOP:
                    OnSPRollStop(cContext, cPacket);
                    return "SP_ROLLSTOP";
                case PROTOCOL_SUPERVISOR_KICK:
                    OnSPKick(cContext, cPacket);
                    return "SP_KICK";
                case PROTOCOL_SUPERVISOR_QKICK:
                    OnSPQKick(cContext, cPacket);
                    return "SP_QKICK";
                case PROTOCOL_SUPERVISOR_CHATOFF:
                    OnSPChatOff(cContext, cPacket);
                    return "SP_CHATOFF";
                case PROTOCOL_SUPERVISOR_CHATON:
                    OnSPChatOn(cContext, cPacket);
                    return "SP_CHATON";
                case PROTOCOL_SUPERVISOR_WHISPER:
                    OnSPWhisper(cContext, cPacket);
                    return "SP_WHISPER";
                case PROTOCOL_SUPERVISOR_CHANGE_TITLE:
                    OnSPChangeTitle(cContext, cPacket);
                    return "SP_CHANGE_TITLE";
                case PROTOCOL_SUPERVISOR_UNBLOCK:
                    OnSPUnblock(cContext, cPacket);
                    return "SP_UNBLOCK";
                default:
                    return null;
            }
        }
    }
}