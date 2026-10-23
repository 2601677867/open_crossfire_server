using System;
using System.Diagnostics;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.LMS_PK;
using static Network.Protocol.MM_PK;
using static Network.Protocol.SP_PK;
using static Network.Protocol.P_SZ;
using static Network.Assert.ProtocolAssert;

using static cf_gamesrv.Util.GlobalVariable;
using static Network.Protocol.SP_PK.SP_RESULT;

namespace cf_gamesrv.MgmtNetworkHandler
{
    internal class CLoginMgmtNetworkHandler : CBaseNetworkHandler
    {
        private static void OnMgmtConnectResult(CPacket cPacket)
        {
            PROTO_MGMT_CONNECT_RESULT tConnectRet = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tConnectRet) );
            
            if (tConnectRet.m_eResult != PROTO_MGMT_CONNECT_RESULT.CONNECTRESULT.SUCCESS)
            {
                CServerLog.GetLogger().warn("OnMgmtConnectResult - error result {0}", tConnectRet.m_eResult);
                CMainServer.GetLoginMgmtClient().Disconnect();
                return;
            }
            
            if (tConnectRet.m_sServerIndex > 0)
            {
                CMainServer.SetServerNumber(tConnectRet.m_sServerIndex);
                CServerLog.GetLogger().info("Key In LMS: {0}, ServerNumber In LMS : {1}", 
                    tConnectRet.m_sServerIndex, tConnectRet.m_sServerIndex);
                
                CGlobalJoinServerManager.GetInstance().SetUseGlobalJoin(tConnectRet.m_byGlobalJoin == 1);
                CGlobalJoinServerManager.GetInstance().ConnectToGlobalJoinServer();
            }
        }

        private static void OnUserInfoUpdateResult(CPacket cPacket)
        {
            PROTO_MGMT_USERINFO_UPDATE_RESULT tUpdateRet = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tUpdateRet) );
            
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(tUpdateRet.m_iClientKey);
            if (cContext == null || cContext.tStatInfo.nUserID != tUpdateRet.m_lUSN)
            {
                return;
            }

            byte byFirst = PROTOCOL_MATCHMAKING;
            byte bySecond = PROTOCOL_MMCONNECT_RESULT;

            if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                byFirst = 5;
                bySecond = 101;
            }
            else if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.TOURNAMENT_SERVER)
            {
                byFirst = 100;
                bySecond = 2;
            }

            if (tUpdateRet.m_eResult == PROTO_MGMT_USERINFO_UPDATE_RESULT.RESULT.SUCCESS)
            {
                if (cContext.bConnected) return;
                
                cContext.bConnected = true;
                CBaseGameNetworkHandler.ExtraHandleConnection(cContext, byFirst, bySecond, (byte)tUpdateRet.m_eResult);
            }
            else
            {
                CServerLog.GetLogger().info("MGMT_USERINFO_UPDATE Error {0} / USN: {1}, ClientKey {2}", 
                    tUpdateRet.m_eResult, tUpdateRet.m_lUSN, tUpdateRet.m_iClientKey);
                CBaseGameNetworkHandler.ExtraHandleConnection(cContext, byFirst, bySecond, (byte)tUpdateRet.m_eResult);
            }
        }

        private static void OnSameConnectForceLeave(CPacket cPacket)
        {
            PROTO_MGMT_SAMEIDCONNECT_FORCE_LEAVE tForceLeave = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tForceLeave) );
            
            CServerLog.GetLogger().info("MGMT_SAMECNCT_F_LEAVE / USN: {0}", tForceLeave.m_lUSN);
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_SAMEIDCONNECT);
            for (var i = 0; i < CServerConfig.GetServerMaxUser(); i ++)
            {
                var cContext = CMainServer.GetNetworkManager().GetSocketContext(i);
                if (cContext != null && cContext.tStatInfo.nUserID == tForceLeave.m_lUSN)
                {
                    // must be sync as we are going to clear the user information
                    CServer.SendMessage(cContext, cPacket, true);
                    g_pNetworkHandler.ProcessFinishedClient(cContext);
                }
            }
        }

        private static void OnSPNotify(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_NOTIFY tProtoNotify = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoNotify) );

            var tProtoNotifyNty = new PROTO_SUPERVISOR_NOTIFY_NTY();
            tProtoNotifyNty.nNotifyLength = tProtoNotify.nNotifyLength;
            tProtoNotifyNty.aszContent = tProtoNotify.aszContent;
            if (tProtoNotify.nServerNo == -1 || 
                tProtoNotify.nServerNo == CMainServer.GetServerNumber() && tProtoNotify.nChannelNo == -1)
            {
                g_pNetworkMgr.BroadcastPacket(PROTOCOL_SUPERVISOR, PROTOCOL_SUPERVISOR_NOTIFY_NTY, 
                    tProtoNotifyNty, tProtoNotifyNty.GetSize());
            }
            else if (tProtoNotify.nServerNo == CMainServer.GetServerNumber() && tProtoNotify.nChannelNo != -1)
            {
                g_pNetworkMgr.BCastChannelSend(-1, tProtoNotify.nChannelNo, 
                    PROTOCOL_SUPERVISOR, PROTOCOL_SUPERVISOR_NOTIFY_NTY, 0,
                    tProtoNotifyNty, tProtoNotifyNty.GetSize() + 4);
            }
        }
        
        private static void OnSPRolling(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_ROLLING tProtoRolling = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoRolling) );

            var tProtoRollingNty = tProtoRolling.tProtoRolling;
            
            if (tProtoRolling.tProtoRolling.nServerNo == -1)
            {
                CAutoEvent.GetInstance().SetAutoEvent(tProtoRollingNty.nRollCount, 
                    tProtoRollingNty.nRollLength, tProtoRollingNty.aszContent);
                g_pNetworkMgr.BroadcastPacket(PROTOCOL_SUPERVISOR, PROTOCOL_ROLLING, 
                    tProtoRollingNty, SIZEOF_ROLLING(ref tProtoRollingNty));
            }
            else if (tProtoRolling.tProtoRolling.nServerNo == CMainServer.GetServerNumber())
            {
                if (tProtoRolling.tProtoRolling.nChannelNo != -1)
                {
                    CAutoEvent.GetInstance().SetAutoEvent(tProtoRollingNty.nRollCount, 
                        tProtoRollingNty.nRollLength, tProtoRollingNty.aszContent);
                    g_pNetworkMgr.BCastChannelSend(-1, tProtoRollingNty.nChannelNo, 
                        PROTOCOL_SUPERVISOR, PROTOCOL_ROLLING, 0,
                        tProtoRollingNty, SIZEOF_ROLLING(ref tProtoRollingNty));
                }
                else
                {
                    CAutoEvent.GetInstance().SetAutoEvent(tProtoRollingNty.nRollCount, 
                        tProtoRollingNty.nRollLength, tProtoRollingNty.aszContent);
                    g_pNetworkMgr.BroadcastPacket(PROTOCOL_SUPERVISOR, PROTOCOL_ROLLING, 
                        tProtoRollingNty, SIZEOF_ROLLING(ref tProtoRollingNty));
                }
            }
        }
        
        private static void OnSPRollStop(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_ROLLSTOP tProtoRollStop = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoRollStop) );

            var tProtoRollStopNty = new PROTO_SUPERVISOR_ROLLSTOP();
            tProtoRollStopNty.nServerNo = tProtoRollStop.nServerNo;
            tProtoRollStopNty.nChannelNo = tProtoRollStop.nChannelNo;
            
            if (tProtoRollStop.nServerNo == -1)
            {
                CAutoEvent.GetInstance().EndAutoEvent();
                g_pNetworkMgr.BroadcastPacket(PROTOCOL_SUPERVISOR, PROTOCOL_ROLLING_END, tProtoRollStopNty);
            }
            else if (tProtoRollStop.nChannelNo == -1)
            {
                CAutoEvent.GetInstance().EndAutoEvent();
                g_pNetworkMgr.BroadcastPacket(PROTOCOL_SUPERVISOR, PROTOCOL_ROLLING_END, tProtoRollStopNty);
            }
            else
            {
                CAutoEvent.GetInstance().EndAutoEvent();
                g_pNetworkMgr.BCastChannelSend(-1, tProtoRollStopNty.nChannelNo, 
                    PROTOCOL_SUPERVISOR, PROTOCOL_ROLLING_END, 0,
                    tProtoRollStopNty);
            }
        }
        
        private static void OnSPKick(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_KICK tProtoKick = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoKick) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoKick.nTargetUSN);
            if (cContext == null) return;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_KICK_NTY);
            cPacket.CopyToUserDataArea(null);
            if (!CServer.SendMessage(cContext, cPacket, true)) return;
            g_pNetworkMgr.GetSocket().CloseClient(cContext);
            //g_pNetworkHandler.ProcessFinishedClient(cContext);
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtKickResult = new PROTO_MGMT_SUPERVISOR_KICK_RESULT();
            tProtoMgmtKickResult.nUSN = tProtoKick.nRequesterUSN;
            NativeUtil.strncpy(ref tProtoMgmtKickResult.aszCharacterName, 
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_KICK_RESULT);
            cSirPacket.CopyToUserDataArea(tProtoMgmtKickResult);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPKickResult(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_KICK_RESULT tProtoMgmtKickResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMgmtKickResult) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoMgmtKickResult.nUSN);
            if (cContext == null) return;

            var tProtoKickResult = new PROTO_SUPERVISOR_KICK_RESULT();
            tProtoKickResult.eResult = SP_RESULT_SUCCESS;
            tProtoKickResult.aszCharacterName = tProtoMgmtKickResult.aszCharacterName;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_KICK_RESULT);
            cPacket.CopyToUserDataArea(tProtoKickResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnSPQKick(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_QKICK tProtoQKick = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoQKick) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoQKick.nTargetUSN);
            if (cContext == null) return;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_QKICK_NTY);
            cPacket.CopyToUserDataArea(null);
            CServer.SendMessage(cContext, cPacket, true);
            g_pNetworkMgr.GetSocket().CloseClient(cContext);
            //g_pNetworkHandler.ProcessFinishedClient(cContext);
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtQKickResult = new PROTO_MGMT_SUPERVISOR_QKICK_RESULT();
            tProtoMgmtQKickResult.nUSN = tProtoQKick.nRequesterUSN;
            NativeUtil.strncpy(ref tProtoMgmtQKickResult.aszCharacterName, 
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_QKICK_RESULT);
            cSirPacket.CopyToUserDataArea(tProtoMgmtQKickResult);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPQKickResult(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_QKICK_RESULT tProtoMgmtQKickResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMgmtQKickResult) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoMgmtQKickResult.nUSN);
            if (cContext == null) return;

            var tProtoQKickResult = new PROTO_SUPERVISOR_QKICK_RESULT();
            tProtoQKickResult.eResult = SP_RESULT_SUCCESS;
            tProtoQKickResult.aszCharacterName = tProtoMgmtQKickResult.aszCharacterName;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_QKICK_RESULT);
            cPacket.CopyToUserDataArea(tProtoQKickResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnSPChatOff(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_CHATOFF tProtoChatOff = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChatOff) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoChatOff.nTargetUSN);
            if (cContext == null) return;

            cContext.tStatInfo.iChatDenyUDate = NativeUtil.GetTimestamp() + 5 * 60;
            cContext.tStatInfo.bChatDeny = true;
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_CHATOFF_NTY);
            cPacket.CopyToUserDataArea(null);
            CServer.SendMessage(cContext, cPacket);
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtChatOffResult = new PROTO_MGMT_SUPERVISOR_CHATOFF_RESULT();
            tProtoMgmtChatOffResult.nUSN = tProtoChatOff.nRequesterUSN;
            NativeUtil.strncpy(ref tProtoMgmtChatOffResult.aszCharacterName, 
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_CHATOFF_RESULT);
            cSirPacket.CopyToUserDataArea(tProtoMgmtChatOffResult);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPChatOffResult(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_CHATOFF_RESULT tProtoMgmtChatOffResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMgmtChatOffResult) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoMgmtChatOffResult.nUSN);
            if (cContext == null) return;

            var tProtoChatOffResult = new PROTO_SUPERVISOR_KICK_RESULT();
            tProtoChatOffResult.eResult = SP_RESULT_SUCCESS;
            tProtoChatOffResult.aszCharacterName = tProtoMgmtChatOffResult.aszCharacterName;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_CHATOFF_RESULT);
            cPacket.CopyToUserDataArea(tProtoChatOffResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnSPChatOn(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_CHATON tProtoChatOn = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChatOn) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoChatOn.nTargetUSN);
            if (cContext == null) return;

            cContext.tStatInfo.iChatDenyUDate = NativeUtil.GetTimestamp();
            cContext.tStatInfo.bChatDeny = false;
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_CHATON_NTY);
            cPacket.CopyToUserDataArea(null);
            CServer.SendMessage(cContext, cPacket);
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtChatOnResult = new PROTO_MGMT_SUPERVISOR_CHATON_RESULT();
            tProtoMgmtChatOnResult.nUSN = tProtoChatOn.nRequesterUSN;
            NativeUtil.strncpy(ref tProtoMgmtChatOnResult.aszCharacterName, 
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_CHATON_RESULT);
            cSirPacket.CopyToUserDataArea(tProtoMgmtChatOnResult);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPChatOnResult(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_CHATON_RESULT tProtoMgmtChatOnResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMgmtChatOnResult) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoMgmtChatOnResult.nUSN);
            if (cContext == null) return;

            var tProtoChatOnResult = new PROTO_SUPERVISOR_CHATON_RESULT();
            tProtoChatOnResult.eResult = SP_RESULT_SUCCESS;
            tProtoChatOnResult.aszCharacterName = tProtoMgmtChatOnResult.aszCharacterName;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_CHATON_RESULT);
            cPacket.CopyToUserDataArea(tProtoChatOnResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnSPWhisper(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_WHISPER tProtoWhisper = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoWhisper) );

            var szTargetCallName = NativeUtil.BArrToStr(tProtoWhisper.aszTargetCharacterName);
            var bFound = false;
            CMMUserContext cTargetContext = null;
            
            for (var i = 0; i < CServerConfig.GetServerMaxUser(); i++)
            {
                var cContext = g_pNetworkMgr.GetSocketContext(i);
                
                if (cContext.tStatInfo.szCallName == szTargetCallName &&
                    cContext.tStatInfo.iUserInChannelLobby >= 0)
                {
                    cTargetContext = cContext;
                    bFound = true;
                    break;
                }
            }

            if (!bFound) return;

            var tProtoWhisperNty = new PROTO_SUPERVISOR_WHISPER_NTY();
            tProtoWhisperNty.aszCharacterName = tProtoWhisper.aszTargetCharacterName;
            tProtoWhisperNty.aszFromCharacterName = tProtoWhisper.aszRequesterCharacterName;
            tProtoWhisperNty.aszContent = tProtoWhisper.aszContent;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_WHISPER_NTY);
            cPacket.CopyToUserDataArea(tProtoWhisperNty);
            if (!CServer.SendMessage(cTargetContext, cPacket)) return;
            
            var cSirPacket = new CSirPacket();
            var tProtoMgmtWhisperResult = new PROTO_MGMT_SUPERVISOR_WHISPER_RESULT();
            tProtoMgmtWhisperResult.nRequesterUSN = tProtoWhisper.nRequesterUSN;
            tProtoMgmtWhisperResult.aszRequesterCharacterName = tProtoWhisper.aszRequesterCharacterName;
            tProtoMgmtWhisperResult.aszTargetCharacterName = tProtoWhisper.aszTargetCharacterName;
            tProtoMgmtWhisperResult.aszContent = tProtoWhisper.aszContent;

            cSirPacket.SetFirstClass(PROTOCOL_LOGIN_MGMT);
            cSirPacket.SetSecondClass(PROTOCOL_MGMT_SUPERVISOR_WHISPER_RESULT);
            cSirPacket.CopyToUserDataArea(tProtoMgmtWhisperResult);
            CMainServer.GetLoginMgmtClient().SendToMgmt(cSirPacket);
        }
        
        private static void OnSPWhisperResult(CPacket cPacket)
        {
            PROTO_MGMT_SUPERVISOR_WHISPER_RESULT tProtoMgmtWhisperResult = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoMgmtWhisperResult) );
            
            var cContext = g_pNetworkMgr.GetSocketContextByUSN(tProtoMgmtWhisperResult.nRequesterUSN);
            if (cContext == null) return;

            var tProtoWhisperResult = new PROTO_SUPERVISOR_WHISPER_RESULT();
            tProtoWhisperResult.aszCharacterName = tProtoMgmtWhisperResult.aszTargetCharacterName;
            tProtoWhisperResult.aszContent = tProtoMgmtWhisperResult.aszContent;
            
            cPacket.SetFirstClass(PROTOCOL_SUPERVISOR);
            cPacket.SetSecondClass(PROTOCOL_SUPERVISOR_WHISPER_RESULT);
            cPacket.CopyToUserDataArea(tProtoWhisperResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnAutoEventStart(CPacket cPacket)
        {
            if (CAutoEvent.GetInstance().m_bAutoEventStarted && 
                CAutoEvent.GetInstance().m_bAutoEventContinue)
                return;
            
            PROTO_AUTO_EVENT_START tAutoEventStart = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tAutoEventStart) );

            CAutoEvent.GetInstance().m_bAutoEventContinue = tAutoEventStart.bAutoEventContinue;
            if (!tAutoEventStart.bDeathReset && 
                tAutoEventStart.iExpPercentage <= 0 &&
                tAutoEventStart.iGPPercentage <= 0)
            {
                if (CAutoEvent.GetInstance().m_bAutoEventStarted)
                {
                    var tRollingEnd = new PROTO_ROLLING_END();
                    tRollingEnd.nServerID = CMainServer.GetServerNumber();
                    
                    CMainServer.GetNetworkManager().BroadcastPacket(
                        PROTOCOL_SUPERVISOR,
                        PROTOCOL_ROLLING_END,
                        tRollingEnd);
                    CAutoEvent.GetInstance().m_bAutoEventStarted = false;
                }
            }
            else if (tAutoEventStart.iServerNo == -1 || tAutoEventStart.iServerNo == CMainServer.GetServerNumber())
            {
                var tRolling = new PROTO_ROLLING();
                tRolling.nServerNo = CMainServer.GetServerNumber();
                tRolling.nChannelNo = -1;
                tRolling.nRollCount = 1;
                tRolling.nRollLength = (short) NativeUtil.strlen(tAutoEventStart.aszMemo);
                tRolling.aszContent = tAutoEventStart.aszMemo;

                if (tAutoEventStart.iExpPercentage >= 0)
                    CAutoEvent.GetInstance().m_iExpPercentage = tAutoEventStart.iExpPercentage;
                if (tAutoEventStart.iGPPercentage >= 0)
                    CAutoEvent.GetInstance().m_iGPPercentage = tAutoEventStart.iGPPercentage;
                CAutoEvent.GetInstance().m_bDeathReset = tAutoEventStart.bDeathReset;
                CAutoEvent.GetInstance().m_iMapID = tAutoEventStart.iMapID;
                CAutoEvent.GetInstance().m_iSubMapID = tAutoEventStart.iSubMapID;
                CAutoEvent.GetInstance().SetAutoEvent(1, tRolling.nRollLength, tRolling.aszContent);

                CMainServer.GetNetworkManager().BroadcastPacket(
                    PROTOCOL_SUPERVISOR,
                    PROTOCOL_ROLLING,
                    tRolling, SIZEOF_ROLLING(ref tRolling));
            }
        }

        private static void OnAutoEventEnd(CPacket cPacket)
        {
            if (CAutoEvent.GetInstance().m_bAutoEventStarted)
            {
                var tRollingEnd = new PROTO_ROLLING_END();
                tRollingEnd.nServerID = CMainServer.GetServerNumber();
                tRollingEnd.nChannelID = -1;
                CAutoEvent.GetInstance().EndAutoEvent();
            
                CMainServer.GetNetworkManager().BroadcastPacket(
                    PROTOCOL_SUPERVISOR,
                    PROTOCOL_ROLLING_END,
                    tRollingEnd);   
            }

            CAutoEvent.GetInstance().m_bAutoEventStarted = false;
            CAutoEvent.GetInstance().m_bAutoEventContinue = false;
        }

        private static void OnGachaWinnerNty(CPacket cPacket)
        {
            PROTO_GACHA_WINNER_NTY tGachaWinnerNty = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tGachaWinnerNty) );
            
            CMainServer.GetNetworkManager().BroadcastPacket(
                -1,
                PROTOCOL_MM_FIRST,
                PROTOCOL_GACHA_SECOND,
                PROTOCOL_GACHA_WINNER_NTY,
                tGachaWinnerNty);
        }
        
        private static string OnRecvLoginMgmtMsg(CPacket cPacket)
        {
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_MGMT_CONNECT_RESULT:
                    OnMgmtConnectResult(cPacket);
                    return "MGMT_CONNECT_RESULT";
                case PROTOCOL_MGMT_USERINFO_UPDATE_RESULT:
                    OnUserInfoUpdateResult(cPacket);
                    return "MGMT_USRUPDATE_RESULT";
                case PROTOCOL_MGMT_SAMEIDCONNECT_FORCE_LEAVE:
                    OnSameConnectForceLeave(cPacket);
                    return "MGMT_SAMECNCT_F_LEAVE";
                case PROTOCOL_MGMT_SUPERVISOR_NOTIFY:
                    OnSPNotify(cPacket);
                    return "MGMT_SP_NOTIFY";
                case PROTOCOL_MGMT_SUPERVISOR_ROLLING:
                    OnSPRolling(cPacket);
                    return "MGMT_SP_ROLLING";
                case PROTOCOL_MGMT_SUPERVISOR_ROLLSTOP:
                    OnSPRollStop(cPacket);
                    return "MGMT_SP_ROLLSTOP";
                case PROTOCOL_MGMT_SUPERVISOR_KICK:
                    OnSPKick(cPacket);
                    return "MGMT_SP_KICK";
                case PROTOCOL_MGMT_SUPERVISOR_KICK_RESULT:
                    OnSPKickResult(cPacket);
                    return "MGMT_SP_KICK_RESULT";
                case PROTOCOL_MGMT_SUPERVISOR_QKICK:
                    OnSPQKick(cPacket);
                    return "MGMT_SP_QKICK";
                case PROTOCOL_MGMT_SUPERVISOR_QKICK_RESULT:
                    OnSPQKickResult(cPacket);
                    return "MGMT_SP_QKICK_RESULT";
                case PROTOCOL_MGMT_SUPERVISOR_CHATOFF:
                    OnSPChatOff(cPacket);
                    return "MGMT_SP_CHATOFF";
                case PROTOCOL_MGMT_SUPERVISOR_CHATOFF_RESULT:
                    OnSPChatOffResult(cPacket);
                    return "MGMT_SP_CHATOFF_RESULT";
                case PROTOCOL_MGMT_SUPERVISOR_CHATON:
                    OnSPChatOn(cPacket);
                    return "MGMT_SP_CHATON";
                case PROTOCOL_MGMT_SUPERVISOR_CHATON_RESULT:
                    OnSPChatOnResult(cPacket);
                    return "MGMT_SP_CHATON_RESULT";
                case PROTOCOL_MGMT_SUPERVISOR_WHISPER:
                    OnSPWhisper(cPacket);
                    return "MGMT_SP_WHISPER";
                case PROTOCOL_MGMT_SUPERVISOR_WHISPER_RESULT:
                    OnSPWhisperResult(cPacket);
                    return "MGMT_SP_WHISPER_RESULT";
                case PROTOCOL_MGMT_AUTO_EVENT_START:
                    OnAutoEventStart(cPacket);
                    return "MGMT_AUTO_EVENT_START";
                case PROTOCOL_MGMT_AUTO_EVENT_END:
                    OnAutoEventEnd(cPacket);
                    return "MGMT_AUTO_EVENT_END";
                case PROTOCOL_MGMT_GACHA_WINNER_NTY:
                    OnGachaWinnerNty(cPacket);
                    return "MGMT_GACHA_WINNER_NTY";
                case PROTOCOL_MGMT_HEARTBEAT:
                    CMainServer.GetLoginMgmtClient().SetSkippedHeartbeatCount(0);
                    return "MGMT_HEARTBEAT";
                case PROTOCOL_MGMT_FAME_LIST_UPDATE_FINISHED:
                    FameSystem.GetInstance().SetNextResetTime(NativeUtil.GetTimestamp() + 300);
                    CServerLog.GetLogger().info("[MGMT_FAME_LIST_UPDATE_FINISHED] Set Reset_Time_FameGradeList...");
                    return null;
            }

            return null;
        }
        
        #region Base Methods
        
        public static void OnNetworkMsg(byte[] buff, double recv_time)
        {
            var cPacket = new CPacket(buff);

            if (cPacket.GetFirstClass() == PROTOCOL_LOGIN_MGMT)
            {
                var swProcessTime = new Stopwatch();

                swProcessTime.Reset();
                swProcessTime.Start();
                var szProtoName = OnRecvLoginMgmtMsg(cPacket);
                swProcessTime.Stop();

                if (szProtoName != null)
                {
                    CServerLog.GetLogger().packet_info(
                        szProtoName, 
                        CServerConfig.GetLoginMgmtIP(),
                        CServerConfig.GetLoginMgmtPort(), 
                        (int) CMainServer.GetLoginMgmtClient().GetHandle(),
                        recv_time, 
                        swProcessTime.Elapsed.TotalSeconds,
                        cPacket.GetFirstClass(), 
                        cPacket.GetSecondClass());
                }
            }
            else
            {
                CServerLog.GetLogger().info(
                    "[CLoginMgmtNetworkHandler::OnNetworkMsg] Invalid First Class {0}",
                    cPacket.GetFirstClass());
            }
        }
        
        #endregion
    }
}