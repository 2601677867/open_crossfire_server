using System;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.HashMaker;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.P_SZ;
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

using static DBGWMGR.E_GDBGW_DEFS;
using static cf_gamesrv.Util.GlobalVariable;

using static Network.ProtocolStruct.ITEM_TYPE;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static void OnPing(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_PING tPing = default;
            PROTO_PONG tPong;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tPing) );
            
            tPong.dwTickCount = tPing.dwTickCount;
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_PONG);
            cPacket.CopyToUserDataArea(tPong);
            CServer.SendMessage(cContext, cPacket);
            
            CFeverSystem.GetInstance().Fever_Ping(cContext, CFeverSystem.GetInstance().CheckFeverTime(cContext));
        }

        private static void OnDailyScore(CMMUserContext cContext, CPacket cPacket)
        {
            var tDailyScoreRet = new PROTO_DAILY_SCORE_RESULT();
            tDailyScoreRet.nTotalEP = cContext.tStatInfo.nExp;
            tDailyScoreRet.nTotalGP = (uint) cContext.tStatInfo.nGamePoint;
            tDailyScoreRet.nTotalMP = cContext.tStatInfo.nMileagePoint;
            
            tDailyScoreRet.nTodayWin = cContext.tStatInfo.nTodayWin;
            tDailyScoreRet.nTodayLose = cContext.tStatInfo.nTodayLose;

            tDailyScoreRet.nTodayEPAmount = cContext.tStatInfo.nTodayExp;
            tDailyScoreRet.nTodayGP = (uint) cContext.tStatInfo.nTodayGamePoint;
            tDailyScoreRet.nTodayMP = cContext.tStatInfo.nTodayMP;
            tDailyScoreRet.nTodayKillCnt = cContext.tStatInfo.nTodayKill;
            tDailyScoreRet.nTodayDeathCnt = cContext.tStatInfo.nTodayDeath;
            tDailyScoreRet.nTodayHeadShotCnt = cContext.tStatInfo.nTodayHeadshot;

            var nExtep = CMainServer.m_aLevelLimits[cContext.tStatInfo.nLevel] - cContext.tStatInfo.nExp;
            var nAverageExpPerPlay = 0;
            if (cContext.tStatInfo.nTodayPlay > 0)
                nAverageExpPerPlay = cContext.tStatInfo.nTodayExp / cContext.tStatInfo.nTodayPlay;
            if (nAverageExpPerPlay <= 0)
            {
                tDailyScoreRet.nMorePlayCountToNextLevel = 0;
            }
            else
            {
                tDailyScoreRet.nMorePlayCountToNextLevel = (int) (nExtep / nAverageExpPerPlay);
                if (nExtep % nAverageExpPerPlay != 0) tDailyScoreRet.nMorePlayCountToNextLevel++;
            }

            tDailyScoreRet.nNextLev = (short) (cContext.tStatInfo.nLevel + 1);

            tDailyScoreRet.tRankMatchType = 2;
            //tDailyScoreRet.tRankMatchMedal = 36;
            tDailyScoreRet.bFirstShow = cContext.tStatInfo.bFirstShowDailyScore;

            cContext.tStatInfo.bFirstShowDailyScore = false;
            
            CServerLog.GetLogger().info("PROTOCOL_DAILY_SCORE | " + 
                                        "USN: {0}, levelep: {1}, myep: {2}, extep: {3}, nTodayEPAmount: {4}, " + 
                                        "nTodayPlayCnt: {5}, nAveEP: {6}, nMorePlayCountToNextLevel: {7} ", 
                cContext.tStatInfo.nUserID, 
                CMainServer.m_aLevelLimits[cContext.tStatInfo.nLevel], cContext.tStatInfo.nExp,
                nExtep, cContext.tStatInfo.nTodayExp, cContext.tStatInfo.nTodayPlay, nAverageExpPerPlay,
                tDailyScoreRet.nMorePlayCountToNextLevel);
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_DAILY_SCORE_RESULT);
            cPacket.CopyToUserDataArea(tDailyScoreRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnGetWeaponBuyList(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_WEAPONBUYLIST);
            cPacket.SetThirdClass(PROTOCOL_WEAPONBUYLIST_RET);
            cPacket.CopyToUserDataArea(cContext.tStatInfo.tProtoWeaponBuyList);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnMMDisconnect(CMMUserContext cContext, CPacket cPacket)
        {
            //if (!COperationGap.CheckGap(token.iClientKey, COperationGap.EOpCode.MM_GENERATE_COMM_KEY, 3)) return;

            var tDisconnectRet = new PROTO_MMDISCONNECT_RESULT();
            tDisconnectRet.tProtoReturnInfo.lTimeStamp = NativeUtil.GetTimestamp();
            tDisconnectRet.tProtoReturnInfo.szPartKeyDay = cContext.tStatInfo.szPartKeyDay;
            tDisconnectRet.tProtoReturnInfo.lLoginTime = cContext.tStatInfo.iLoginTime;
            tDisconnectRet.tProtoReturnInfo.dConnectTime = cContext.tStatInfo.dConnectTime;
            tDisconnectRet.tProtoReturnInfo.szLoginDate = cContext.tStatInfo.szLoginDate;
            tDisconnectRet.tProtoReturnInfo.nLev = cContext.tStatInfo.nLevel;
            tDisconnectRet.tProtoReturnInfo.nKill = cContext.tStatInfo.nKill;
            tDisconnectRet.tProtoReturnInfo.nDeath = cContext.tStatInfo.nDeath;
            tDisconnectRet.tProtoReturnInfo.nSuperVisor = cContext.tStatInfo.bSupervisor ? (short)1 : (short)0;
            
            tDisconnectRet.tProtoReturnInfo.ClanKey = cContext.tStatInfo.lClanKey;
            tDisconnectRet.tProtoReturnInfo.ClanGrade = cContext.tStatInfo.byClanUserGrade;
            tDisconnectRet.tProtoReturnInfo.ClanUnitInfo = new CLAN_UNIT_INFO();
            tDisconnectRet.tProtoReturnInfo.nClanUser = cContext.tStatInfo.byClanMember;
            tDisconnectRet.tProtoReturnInfo.szClanID = cContext.tStatInfo.szClanID;
            tDisconnectRet.tProtoReturnInfo.nClanSuperVisor = 0;
            tDisconnectRet.tProtoReturnInfo.nClanLLevel = cContext.tStatInfo.sClanLLevel;
            tDisconnectRet.tProtoReturnInfo.szClanSrl = cContext.tStatInfo.szClanSrl;
            tDisconnectRet.tProtoReturnInfo.szClanUserSrl = cContext.tStatInfo.szClanUserSrl;
            tDisconnectRet.tProtoReturnInfo.byWaveLevel = cContext.tStatInfo.byWaveLevel;

            tDisconnectRet.tProtoReturnInfo.lEP = cContext.tStatInfo.nExp;
            tDisconnectRet.tProtoReturnInfo.nGP = cContext.tStatInfo.nGamePoint;
            tDisconnectRet.tProtoReturnInfo.nTodayGP = cContext.tStatInfo.nTodayGamePoint;
            tDisconnectRet.tProtoReturnInfo.nTodayEPAmount = cContext.tStatInfo.nTodayExp;

            tDisconnectRet.tProtoReturnInfo.szHashedValue = 
                CHashMaker.CalculateMMServerReturnHash(tDisconnectRet.tProtoReturnInfo);
            
            CMainServer.GetLoginMgmtClient().SendUserInfoUpdateMsg(
                LMS_PK.PROTO_MGMT_USERINFO_UPDATE.ACTION.LOGOUTUSER,
                cContext.tStatInfo.nUserID, cContext.tStatInfo.iLoginTime, cContext.tStatInfo.dConnectTime, 
                cContext.nClientKey, 0, 0, cContext.IPAddress.ToString());
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_MM_DISCONNECT_RESULT);
            cPacket.CopyToUserDataArea(tDisconnectRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnMMExit(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_MM_SERVER_EXIT tExit = default;
            PROTO_MM_SERVER_EXIT_RESULT tExitRet;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tExit) );
            
            tExitRet.eServerExitType = tExit.eServerExitType;

            if (tExit.eServerExitType == MMSERVER_EXITTYPE.MMSERVER_EXIT)
            {
                
            }
            else if (tExit.eServerExitType == MMSERVER_EXITTYPE.MMSERVER_MOVE)
            {
                
            }
            
            CServerLog.GetLogger().info("PROTO_MM_SERVER_EXIT / USN {0}", cContext.tStatInfo.nUserID);

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_MM_EXIT_RESULT);
            cPacket.CopyToUserDataArea(tExitRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnCashItemCountInfo(CMMUserContext cContext, CPacket cPacket)
        {
            var tCashItemCountInfoResult = new PROTO_CASHITEM_COUNT_INFO_RESULT();

            var nCount = 0;
            tCashItemCountInfoResult.aFuncItemInfoIndex = new int[MAX_CASH_ITEM_COUNT_INFO];
            tCashItemCountInfoResult.ItemCount = new ushort[MAX_CASH_ITEM_COUNT_INFO];
            for (var i = 0; i < MAX_CASH_ITEM_COUNT_INFO; i++)
            {
                tCashItemCountInfoResult.aFuncItemInfoIndex[i] = -1;
                tCashItemCountInfoResult.ItemCount[i] = 0;
            }

            for (var i = 0; i < cContext.cInven.GetItemCount(IT_FUNC); i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItem(IT_FUNC, i);
                if (cFuncItem == null) continue;
                if (cFuncItem.GetModeFlag() == 0) continue;
                if (cFuncItem.GetGauge() == MAX_ITEM_GAUGE) continue;

                tCashItemCountInfoResult.aFuncItemInfoIndex[nCount] = cFuncItem.GetIndex();
                tCashItemCountInfoResult.ItemCount[nCount] = (ushort) cFuncItem.GetGauge();
                nCount++;
            }
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_CASHITEM_COUNT_INFO_RESULT);
            cPacket.CopyToUserDataArea(tCashItemCountInfoResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnTutorialComplete(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_TUTORIAL_COMPLETE tTutorialComplete = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tTutorialComplete) );
            
            var tTutorialCompleteRet = new PROTO_TUTORIAL_COMPLETE_RESULT();

            if (tTutorialComplete.byTutorial > 1 || 
                tTutorialComplete.byTutorial != cContext.tStatInfo.byTutorial + 1 ||
                cContext.tStatInfo.nLevel >= 9) return;

            var nOldLevel = cContext.tStatInfo.nLevel;
            var nGiveExp = 0;
            var nGiveGP = 0;

            cContext.tStatInfo.nExp += nGiveExp;
            cContext.tStatInfo.nGamePoint += nGiveGP;
            cContext.tStatInfo.nNumPercentageNextLevelEPs = CMainServer.GetNumPercentageNextLevelEPs(cContext, out _);

            var bSuccess = CServerDataManager.ExecuteGameSP(
                QUERY_SELECT_FEVER_INFO, out var cParser,
                cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, nGiveExp, nGiveGP);

            if (!bSuccess) return;
            if (cParser.IsResultError())
            {
                CServerLog.GetLogger().error("OnTutorialComplete nSPErr: {0}", cParser.Result);
                return;
            }

            cContext.tStatInfo.byTutorial++;

            tTutorialCompleteRet.nOldLevel = nOldLevel;
            tTutorialCompleteRet.nNewLevel = cContext.tStatInfo.nLevel;
            tTutorialCompleteRet.bIsRUEventApply = false;
            tTutorialCompleteRet.nGetEP = nGiveExp;
            tTutorialCompleteRet.nGetGP = nGiveGP;
            tTutorialCompleteRet.nCurrentEP = cContext.tStatInfo.nExp;
            tTutorialCompleteRet.nCurrentGP = (uint) cContext.tStatInfo.nGamePoint;
            tTutorialCompleteRet.nNumPercentageNextLevelEPs = cContext.tStatInfo.nNumPercentageNextLevelEPs;
            tTutorialCompleteRet.nNumNextLevelEPs = CMainServer.m_aLevelLimits[cContext.tStatInfo.nLevel];
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_TUTORIAL_COMPLETE_RESULT);
            cPacket.CopyToUserDataArea(tTutorialCompleteRet);
            CServer.SendMessage(cContext, cPacket);

            SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_CHANGE_NAMECARD, cContext);
        }

        public static int DBUpdateUserSetting(CMMUserContext cContext)
        {
            bool bSuccess;
            
            if (cContext.tStatInfo.bHasHidden2VolSetItem)
            {
                var cItem = cContext.cInven.GetItemByPropertyVal(IT_FUNC, IP_HIDDEN2_SOUND_SETTING);
                if (cItem == null) return -1;

                var szCharItemId = "";
                if (cContext.tStatInfo.nHidden2HumanVol == 100)
                    szCharItemId += "M";
                else
                    szCharItemId += cContext.tStatInfo.nHidden2HumanVol;
                                
                if (cContext.tStatInfo.nHidden2GhostVol == 100)
                    szCharItemId += "/M";
                else
                    szCharItemId += "/" + cContext.tStatInfo.nHidden2GhostVol;
                
                if (cContext.tStatInfo.nHidden2EnvVol == 100)
                    szCharItemId += "/M";
                else
                    szCharItemId += "/" + cContext.tStatInfo.nHidden2EnvVol;
                
                bSuccess = CServerDataManager.AExecuteGameQuery(
                    QUERY_UPDATE_FUNCTION_ITEM_SETTING,
                    null, null,
                    szCharItemId, cItem.GetInvenSRL());
                if (!bSuccess) return -1;
            }

            if (!cContext.tStatInfo.bUserSettingUpdated) return -1;
            
            var szMacro1_Encoded = CBase64.Encode(NativeUtil.BArrToStr(cContext.tStatInfo.tUserSetting.aszChatMacro[0].szChatMacro));
            var szMacro2_Encoded = CBase64.Encode(NativeUtil.BArrToStr(cContext.tStatInfo.tUserSetting.aszChatMacro[1].szChatMacro));
            var szMacro3_Encoded = CBase64.Encode(NativeUtil.BArrToStr(cContext.tStatInfo.tUserSetting.aszChatMacro[2].szChatMacro));
            var szMacro4_Encoded = CBase64.Encode(NativeUtil.BArrToStr(cContext.tStatInfo.tUserSetting.aszChatMacro[3].szChatMacro));
            
            bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_SAVE_USER_KEYSETTING, out var cParser,
                cContext.tStatInfo.nUserID,
                cContext.tStatInfo.tUserSetting.nKeyUp, 
                cContext.tStatInfo.tUserSetting.nKeyDown, 
                cContext.tStatInfo.tUserSetting.nKeyLeft, 
                cContext.tStatInfo.tUserSetting.nKeyRight,
                cContext.tStatInfo.tUserSetting.nKeyWalk,
                cContext.tStatInfo.tUserSetting.nKeyDuck,
                cContext.tStatInfo.tUserSetting.nKeyJump,
                cContext.tStatInfo.tUserSetting.nKeyFire,
                cContext.tStatInfo.tUserSetting.nKeyReload,
                cContext.tStatInfo.tUserSetting.nKeyWSAction,
                cContext.tStatInfo.tUserSetting.nKeyDropEquip,
                cContext.tStatInfo.tUserSetting.nKeyPrevEquip,
                cContext.tStatInfo.tUserSetting.nKeyAction, 
                cContext.tStatInfo.tUserSetting.nKeyViewBag,
                cContext.tStatInfo.tUserSetting.nKeyEquip1, 
                cContext.tStatInfo.tUserSetting.nKeyEquip2, 
                cContext.tStatInfo.tUserSetting.nKeyEquip3, 
                cContext.tStatInfo.tUserSetting.nKeyEquip4, 
                cContext.tStatInfo.tUserSetting.nKeyEquip5,
                cContext.tStatInfo.tUserSetting.nMouseSens,
                //cContext.tStatInfo.tUserSetting.nSniperSens,
                cContext.tStatInfo.tUserSetting.bRejectInvitation ? 'Y' : 'N',
                cContext.tStatInfo.tUserSetting.bRejectWhisper ? 'Y' : 'N',
                cContext.tStatInfo.tUserSetting.bRejectFriendInvitation ? 1 : 0,
                szMacro1_Encoded,
                szMacro2_Encoded,
                szMacro3_Encoded,
                szMacro4_Encoded,
                cContext.tStatInfo.tUserSetting.nKeyRadio1, 
                cContext.tStatInfo.tUserSetting.nKeyRadio2, 
                cContext.tStatInfo.tUserSetting.nKeyRadio3, 
                cContext.tStatInfo.tUserSetting.bViewToolTip ? 'Y' : 'N', 
                cContext.tStatInfo.tUserSetting.bGetC4 ? 'Y' : 'N',
                cContext.tStatInfo.tUserSetting.bViewHintOnGame ? 'Y' : 'N',
                cContext.tStatInfo.tUserSetting.bMouseReverse ? 'Y' : 'N',
                cContext.tStatInfo.tUserSetting.nCrossStyle,
                cContext.tStatInfo.tUserSetting.nCrossColor,
                cContext.tStatInfo.tUserSetting.bIsLeftHandView ? 'Y' : 'N',
                cContext.tStatInfo.tUserSetting.nKeyMedicKit, 
                cContext.tStatInfo.tUserSetting.nOptionOutputType, 
                cContext.tStatInfo.tUserSetting.nOptionOutputInChat,
                cContext.tStatInfo.tUserSetting.nWaveReality, 
                cContext.tStatInfo.tUserSetting.byShowBadge, 
                cContext.tStatInfo.tUserSetting.byShowKillMark,
                cContext.tStatInfo.tUserSetting.byShowClanMedal);
            
            if (!bSuccess) return -1;
            if (cParser.Result != 1) return -1;
            
            var szClanAllChat = cContext.tStatInfo.tUserSetting.bClanAllChat == 1 ? "Y" : "N";
            var szClanStepChat = cContext.tStatInfo.tUserSetting.bClanStepChat == 1 ? "Y" : "N";
            var szClanBossChat = cContext.tStatInfo.tUserSetting.bClanBossChat == 1 ? "Y" : "N";
            var szClanUnitChat = cContext.tStatInfo.tUserSetting.bClanUnitChat == 1 ? "Y" : "N";
            
            bSuccess = CServerDataManager.AExecuteGuildSP(
                STORE_CLAN_CHAT_OPTION_SAVE,
                null, null,
                cContext.tStatInfo.nUserID,
                szClanAllChat, szClanStepChat, szClanBossChat, szClanUnitChat);
            
            if (!bSuccess) return -1;
            if (cParser.Result != 1) return -1;

            return 1;
        }

        private static int SaveUserSetting(CMMUserContext cContext, ref PROTO_USER_SETTING ptUserSetting, bool bForceUpdate = false)
        {
            cContext.tStatInfo.tUserSetting = ptUserSetting;

            for (var i = 0; i < MAX_MACRO_SAVE_COUNT; i++)
            {
                if (cContext.tStatInfo.tUserSetting.aszChatMacro[i].szChatMacro[0] == 0)
                {
                    NativeUtil.strncpy(ref cContext.tStatInfo.tUserSetting.aszChatMacro[i].szChatMacro,
                        "''", MAX_MACRO_CHATTING_LENGTH);
                }
            }
            
            if (cContext.tStatInfo.tUserSetting.nOptionOutputType < 0 ||
                cContext.tStatInfo.tUserSetting.nOptionOutputType > 2)
            {
                CServerLog.GetLogger().error(
                    "[SaveUserSetting] usn : {0}, OptionOutputType : {1}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.tUserSetting.nOptionOutputType);
                cContext.tStatInfo.tUserSetting.nOptionOutputType = 0;
            }
            
            if (cContext.tStatInfo.tUserSetting.nOptionOutputInChat < 0 ||
                cContext.tStatInfo.tUserSetting.nOptionOutputInChat > 1)
            {
                CServerLog.GetLogger().error(
                    "[SaveUserSetting] usn : {0}, OptionOutputInChat : {1}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.tUserSetting.nOptionOutputInChat);
                cContext.tStatInfo.tUserSetting.nOptionOutputInChat = 0;
            }
            
            if (cContext.tStatInfo.tUserSetting.nWaveReality < 1 || cContext.tStatInfo.tUserSetting.nWaveReality > 5)
                cContext.tStatInfo.tUserSetting.nWaveReality = 1;
            
            if (bForceUpdate)
            {
                cContext.tStatInfo.bUserSettingUpdated = true;
                DBUpdateUserSetting(cContext);
            }
            
            //CServerLog.GetLogger().error("nKeyMedicKit {0} nDummy {1}", 
            //    cContext.tStatInfo.tUserSetting.nKeyMedicKit, cContext.tStatInfo.tUserSetting.nDummy);

            return 1;
        }
        
        private static void OnSaveUserSetting(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SAVE_USERSETTING tSaveUserSetting = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tSaveUserSetting) );
            
            var tSaveUserSettingResult = new PROTO_SAVE_USERSETTING_RESULT();

            var nResult = SaveUserSetting(cContext, ref tSaveUserSetting.tUserSetting);
            if (nResult == -1)
                tSaveUserSettingResult.eResult = SAVEUSERSETTING.SAVEUSERSETTING_FAIL;
            else if (nResult <= 0)
                tSaveUserSettingResult.eResult = SAVEUSERSETTING.SAVEUSERSETTING_UNKNOWNERROR;
            else
            {
                cContext.tStatInfo.bUserSettingUpdated = true;
                tSaveUserSettingResult.eResult = SAVEUSERSETTING.SAVEUSERSETTING_SUCCESS;
            }
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_SAVE_USERSETTING_RESULT);
            cPacket.CopyToUserDataArea(tSaveUserSettingResult);
            CServer.SendMessage(cContext, cPacket);
        }

        // 1.0 QUICKJOIN (original handler 0x4c9419) carries a 0x18-byte request and is
        // answered with one fixed 0xFBC-byte frame at class (1, 74): an int result and,
        // on success only, the same room record MM_ROOMENTER sends.  A request whose
        // length is not 0x18 gets no answer at all, and the lobby, channel room list and
        // room member broadcasts run after the reply.
        private const int MM_QUICKJOIN_REQUEST_SIZE_10 = 0x18;
        private const int MM_QUICKJOIN_RESULT_SIZE_10 = 0xFBC;

        private static void OnQuickJoin(CMMUserContext cContext, CPacket cPacket)
        {
            var wSize = cPacket.GetReceivedSize();
            if (wSize != MM_QUICKJOIN_REQUEST_SIZE_10)
            {
                CServerLog.GetLogger().info("[QUICKJOIN] bad request size = {0}", wSize);
                return;
            }

            var tRequest = new byte[wSize];
            Array.Copy(cPacket.GetPacketData(), 6, tRequest, 0, wSize);

            var tQuickJoin = new PROTO_QUICKJOIN
            {
                eRoundType = (ROUNDTYPE) BitConverter.ToInt32(tRequest, 0x00),
                bwWeaponType = BitConverter.ToInt32(tRequest, 0x04),
                iMap = BitConverter.ToInt16(tRequest, 0x08),
                bwRoomStatus = BitConverter.ToInt32(tRequest, 0x0C),
                nUserCount = tRequest[0x10],
                bEliteMode = tRequest[0x11],
                iAILevel = BitConverter.ToInt32(tRequest, 0x14)
            };

            var tData = new byte[MM_QUICKJOIN_RESULT_SIZE_10];

            if (cContext.tStatInfo.iUserInChannelLobby != 2)
            {
                WriteRoom10Int32(tData, 0x00, (int) QUICKJOIN_RESULT.QUICKJOIN_UNKNOWNERROR);
            }
            else
            {
                var nRoomID = g_pChannelMgmt.QuickJoin(
                    cContext.tStatInfo.nChannelID, cContext.nClientKey,
                    cContext.tStatInfo.nUserID, ref tQuickJoin);

                if (nRoomID < 0)
                {
                    WriteRoom10Int32(tData, 0x00, (int) QUICKJOIN_RESULT.QUICKJOIN_NOROOM);
                }
                else
                {
                    cContext.tStatInfo.iUserInChannelLobby = 3;
                    cContext.tStatInfo.nRoomID = nRoomID;

                    var cRoomInfo = g_pChannelMgmt.GetRoomInfo(
                        cContext.tStatInfo.nChannelID, nRoomID);

                    PackRoomEnter10(tData, cRoomInfo, nRoomID);

                    // The quick join record drops the free camera, playing-enter, team
                    // effect and VVIP counts the join record carries and adds the live
                    // viewing marker in front of them.
                    var p = MM_ROOMENTER_ROOM_10;
                    tData[p + 0x08] = 0;
                    tData[p + 0xF20] = 0;
                    tData[p + 0xF40] = (byte) (cRoomInfo.bLiveViewing ? 1 : 0);
                    WriteRoom10Int32(tData, p + 0xF44, 0);
                    WriteRoom10Int32(tData, p + 0xF48, 0);

                    CServerLog.GetLogger().etcinfo(
                        "<<<iUserInChannelLobby>> PROTOCOL_QUICKJOIN : {0} CHANNEL : {1} ROOM ======================== {2}[{3}]",
                        cContext.tStatInfo.nChannelID, nRoomID,
                        cContext.tStatInfo.szCallName, cContext.tStatInfo.nUserID);
                }
            }

            SendQuickJoinResult10(cContext, tData);

            if (BitConverter.ToInt32(tData, 0x00) != (int) QUICKJOIN_RESULT.QUICKJOIN_SUCCESS) return;

            SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_REMOVE, cContext);
            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, cContext.nClientKey, -1, -1, -1);
            SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_ADD, cContext.nClientKey);
        }

        private static void SendQuickJoinResult10(CMMUserContext cContext, byte[] tData)
        {
#if DEBUG
            CServerLog.GetLogger().packet(
                "[QUICKJOIN] sent {0} bytes, result = {1}, room = {2}",
                tData.Length, BitConverter.ToInt32(tData, 0), BitConverter.ToInt16(tData, 4));
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_QUICKJOIN_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        private static void OnSecondAuthRecycleReq(CMMUserContext cContext, CPacket cPacket)
        {
            var tSecondAuthManageRet = new PROTO_SECOND_AUTH_RET();

            tSecondAuthManageRet.eResult = SECOND_AUTH_RESULT.SECOND_AUTH_VERIFY_PASSED;
            //tSecondAuthManageRet.szSecondAuthURL = "http://gamesafe.qq.com/pl_manage.shtml?short=A6AFCA44485AE5E545F98F1D83EF63FF";
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_SECOND_AUTH);
            cPacket.SetThirdClass(PROTOCOL_SECOND_AUTH_RECYCLE_RET);
            cPacket.CopyToUserDataArea(tSecondAuthManageRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnSecondAuthManageReq(CMMUserContext cContext, CPacket cPacket)
        {
            var tSecondAuthManageRet = new PROTO_SECOND_AUTH_RET();

            tSecondAuthManageRet.eResult = SECOND_AUTH_RESULT.SECOND_AUTH_SUCCESS;
            tSecondAuthManageRet.szSecondAuthURL = "https://ipgra.org/pl_manage?short=";
            //tSecondAuthManageRet.szSecondAuthURL = "http://gamesafe.qq.com/pl_manage.shtml?short=A6AFCA44485AE5E545F98F1D83EF63FF";
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_SECOND_AUTH);
            cPacket.SetThirdClass(PROTOCOL_SECOND_AUTH_MANAGE_RET);
            cPacket.CopyToUserDataArea(tSecondAuthManageRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static string OnSecondAuthPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_SECOND_AUTH_RECYCLE_REQ:
                    OnSecondAuthRecycleReq(cContext, cPacket);
                    return "SECOND_AUTH_RECYCLE_REQ";
                case PROTOCOL_SECOND_AUTH_MANAGE_REQ:
                    OnSecondAuthManageReq(cContext, cPacket);
                    return "SECOND_AUTH_MANAGE_REQ";
                default:
                    return null;
            }
        }

        private static bool CheckUCCAbuseWord(ref PROTO_UCC_SPRAY_ITEM_C_REQ tReq)
        {
            return true;
        }

        private static void OnUCCSprayItemClientReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_UCC_SPRAY_ITEM_C_REQ tUCCSprayItemCReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tUCCSprayItemCReq) );
            
            var tUCCSprayItemRet = new PROTO_UCC_SPRAY_ITEM_RET();

            if (tUCCSprayItemCReq.nCBackGroudIndex > 14)
            {
                CServerLog.GetLogger().info("배경 인덱스 값 오류[{0}]", cContext.tStatInfo.nUserID);
                tUCCSprayItemRet.eResult = EUCCSPRAY_RET.UCCSPRAY_INVALID_BACKGROUND_COLOR;
                goto SEND_RESULT;
            }

            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(IT_FUNC, tUCCSprayItemCReq.nInvenSRL);
            if (cFuncItem == null)
            {
                tUCCSprayItemRet.eResult = EUCCSPRAY_RET.UCCSPRAY_DB_SAVE_FAIL;
                CServerLog.GetLogger().info("아이템 정보 실패[{0}]", cContext.tStatInfo.nUserID);
                return;
            }

            if (!CheckUCCAbuseWord(ref tUCCSprayItemCReq))
            {
                CServerLog.GetLogger().info("금칙어 입니다.[{0}]", cContext.tStatInfo.nUserID);
                tUCCSprayItemRet.eResult = EUCCSPRAY_RET.UCCSPRAY_ABUSE_WORDS;
                goto SEND_RESULT;
            }

            if (NativeUtil.strlen(tUCCSprayItemCReq.szCSprayText1) == 0)
            {
                tUCCSprayItemCReq.szCSprayText1[0] = (byte) ' ';
                tUCCSprayItemCReq.szCSprayText1[1] = 0;
            }
            
            if (NativeUtil.strlen(tUCCSprayItemCReq.szCSprayText2) == 0)
            {
                tUCCSprayItemCReq.szCSprayText2[0] = (byte) ' ';
                tUCCSprayItemCReq.szCSprayText2[1] = 0;
            }

            var szUCCSprayText1 = NativeUtil.BArrToStr(tUCCSprayItemCReq.szCSprayText1);
            var szUCCSprayText2 = NativeUtil.BArrToStr(tUCCSprayItemCReq.szCSprayText2);

            var bSuccess = CServerDataManager.ExecuteGameSP(STORE_UPDATE_USER_UCC_SPRAY, out var cParser,
                cContext.tStatInfo.nUserID, tUCCSprayItemCReq.nCBackGroudIndex, tUCCSprayItemCReq.nCTextColorIndex,
                CBase64.Encode(szUCCSprayText1), CBase64.Encode(szUCCSprayText2));
            if (!bSuccess)
            {
                tUCCSprayItemRet.eResult = EUCCSPRAY_RET.UCCSPRAY_DB_SAVE_FAIL;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result == -100)
                {
                    CServerLog.GetLogger().info("UCC_UPDATE FAIL [{0}] UCC_UPDATE FAIL", cContext.tStatInfo.nUserID);
                }
                else if (cParser.Result == -1)
                {
                    CServerLog.GetLogger().info("UCC 알수 없는 오류[{0}]", cContext.tStatInfo.nUserID);
                }
                
                tUCCSprayItemRet.eResult = EUCCSPRAY_RET.UCCSPRAY_DB_SAVE_FAIL;
                CServerLog.GetLogger().info("UCC_SPRAY UPDATE FAIL [{0}]", cContext.tStatInfo.nUserID);
                goto SEND_RESULT;
            }
            
            tUCCSprayItemRet.eResult = EUCCSPRAY_RET.UCCSPRAY_SUCCESS;
            cFuncItem.SetUCCBackGroundIndex(tUCCSprayItemCReq.nCBackGroudIndex);
            cFuncItem.SetUCCTextColorIndex(tUCCSprayItemCReq.nCTextColorIndex);
            cFuncItem.SetUCCText(szUCCSprayText1, szUCCSprayText2);
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_UCC_SPRAY_ITEM);
            cPacket.SetThirdClass(PROTOCOL_UCC_SPRAY_ITEM_RET);
            cPacket.CopyToUserDataArea(tUCCSprayItemRet);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnColorChattingItemClientReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_COLOR_CHATTING_ITEM_C_REQ tColorChattingItemCReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tColorChattingItemCReq) );
            
            var tColorChattingItemRet = new PROTO_COLOR_CHATTING_ITEM_RET();
            
            if (tColorChattingItemCReq.nCChattingColorIndex == 0 ||
                tColorChattingItemCReq.nCChattingColorIndex >= (int) UCCCOLOR.UCCCOLOR_MAX)
            {
                tColorChattingItemCReq.nCChattingColorIndex = 1;
            }
            
            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(IT_FUNC, tColorChattingItemCReq.nInvenSRL);
            if (cFuncItem == null)
            {
                tColorChattingItemRet.eResult = ECHATTING_RET.COLOR_CHATTING_DB_SAVE_FAIL;
                CServerLog.GetLogger().info("아이템 정보 실패[{0}]", cContext.tStatInfo.nUserID);
                return;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_UPDATE_PLAYER_COLOR, out var cParser,
                cContext.tStatInfo.nUserID, tColorChattingItemCReq.nInvenSRL, tColorChattingItemCReq.nCChattingColorIndex, 2);
            if (!bSuccess)
            {
                tColorChattingItemRet.eResult = ECHATTING_RET.COLOR_CHATTING_DB_SAVE_FAIL;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result == -2)
                {
                    CServerLog.GetLogger().info("변경 데이터 없음  [{0}] 변경 데이터 없음", cContext.tStatInfo.nUserID);
                }
                else if (cParser.Result == -1)
                {
                    CServerLog.GetLogger().info("UCC 알수 없는 오류[{0}]", cContext.tStatInfo.nUserID);
                }
                
                tColorChattingItemRet.eResult = ECHATTING_RET.COLOR_CHATTING_DB_SAVE_FAIL;
                CServerLog.GetLogger().info("UCC_SPRAY UPDATE FAIL [{0}]", cContext.tStatInfo.nUserID);
                goto SEND_RESULT;
            }

            cContext.tStatInfo.m_eChattingColor = (UCCCOLOR) tColorChattingItemCReq.nCChattingColorIndex;
            tColorChattingItemRet.eResult = ECHATTING_RET.COLOR_CHATTING_SUCCESS;
            cFuncItem.SetColorChatting(cContext.tStatInfo.m_eChattingColor);
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_UCC_SPRAY_ITEM);
            cPacket.SetThirdClass(PROTOCOL_COLOR_CHATTING_ITEM_RET);
            cPacket.CopyToUserDataArea(tColorChattingItemRet);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }
        
        private static void OnColorCallnameItemClientReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_COLOR_CALLNAME_ITEM_C_REQ tCallNameItemCReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tCallNameItemCReq) );
            
            var tColorCallNameItemRet = new PROTO_COLOR_CALLNAME_ITEM_RET();

            if (tCallNameItemCReq.nCCallNameColorIndex == 0 ||
                tCallNameItemCReq.nCCallNameColorIndex >= (int) UCCCOLOR.UCCCOLOR_MAX)
            {
                tCallNameItemCReq.nCCallNameColorIndex = 1;
            }

            var nTickNow = NativeUtil.GetTickCount();
            if (nTickNow - cContext.tStatInfo.nLastChangeColorCallnameTick <= 60000)
            {
                tColorCallNameItemRet.eResult = ECALLNAME_RET.COLOR_CALLNAME_CHANGE_INTERVAL;
                return;
            }

            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(IT_FUNC, tCallNameItemCReq.nInvenSRL);
            if (cFuncItem == null)
            {
                tColorCallNameItemRet.eResult = ECALLNAME_RET.COLOR_CALLNAME_DB_SAVE_FAIL;
                CServerLog.GetLogger().info("아이템 정보 실패[{0}]", cContext.tStatInfo.nUserID);
                return;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_UPDATE_PLAYER_COLOR, out var cParser,
                cContext.tStatInfo.nUserID, tCallNameItemCReq.nInvenSRL, tCallNameItemCReq.nCCallNameColorIndex, 1);
            if (!bSuccess)
            {
                tColorCallNameItemRet.eResult = ECALLNAME_RET.COLOR_CALLNAME_DB_SAVE_FAIL;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result == -2)
                {
                    CServerLog.GetLogger().info("변경 데이터 없음  [{0}] 변경 데이터 없음", cContext.tStatInfo.nUserID);
                }
                else if (cParser.Result == -1)
                {
                    CServerLog.GetLogger().info("UCC 알수 없는 오류[{0}]", cContext.tStatInfo.nUserID);
                }
                
                tColorCallNameItemRet.eResult = ECALLNAME_RET.COLOR_CALLNAME_DB_SAVE_FAIL;
                CServerLog.GetLogger().info("UCC_SPRAY UPDATE FAIL [{0}]", cContext.tStatInfo.nUserID);
                goto SEND_RESULT;
            }

            cContext.tStatInfo.m_eNameColor = (UCCCOLOR) tCallNameItemCReq.nCCallNameColorIndex;
            tColorCallNameItemRet.eResult = ECALLNAME_RET.COLOR_CALLNAME_SUCCESS;
            cContext.tStatInfo.nLastChangeColorCallnameTick = nTickNow;
            cFuncItem.SetColorCallName(cContext.tStatInfo.m_eNameColor);
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_UCC_SPRAY_ITEM);
            cPacket.SetThirdClass(PROTOCOL_COLOR_CALLNAME_ITEM_RET);
            cPacket.CopyToUserDataArea(tColorCallNameItemRet);
            g_pNetworkMgr.SendPacket(cContext, cPacket);

            if (tColorCallNameItemRet.eResult == ECALLNAME_RET.COLOR_CALLNAME_SUCCESS)
            {
                var nChannelID = cContext.tStatInfo.nChannelID;
                var nRoomID = cContext.tStatInfo.nRoomID;
                
                if (nChannelID != -1 && nRoomID == -1)
                {
                    SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_CHANGE_NAMECARD, cContext);
                }
                else if (nChannelID != -1 && nRoomID != -1)
                {
                    var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);

                    var bFound = false;
                    for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        if (cRoomInfo.m_aBlackListPlayers[i].nClientKey < 0 && 
                            cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey < 0)
                            continue;
                        
                        if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == cContext.nClientKey)
                        {
                            cRoomInfo.m_aBlackListPlayers[i].nColorCallNameIndex = (byte) cContext.tStatInfo.m_eNameColor;
                            bFound = true;
                            break;
                        }
                        
                        if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == cContext.nClientKey)
                        {
                            cRoomInfo.m_aGlobalRiskPlayers[i].nColorCallNameIndex = (byte) cContext.tStatInfo.m_eNameColor;
                            bFound = true;
                            break;
                        }
                    }

                    if (bFound)
                    {
                        var tSetCallnameColorChange = new PROTO_SET_CALLNAME_COLOR_CHANGE();
                        tSetCallnameColorChange.szCharacterName = cContext.tStatInfo.szCallName;
                        tSetCallnameColorChange.nSCallNameColorIndex = (byte) cContext.tStatInfo.m_eNameColor;
                        
                        g_pNetworkMgr.BCastRoomLobbySend(cContext.nClientKey, nChannelID, nRoomID,
                            PROTOCOL_MATCHMAKING, PROTOCOL_UCC_SPRAY_ITEM, PROTOCOL_SET_CALLNAME_COLOR_CHANGE,
                            tSetCallnameColorChange);

                        cPacket.Assemble(
                            PROTOCOL_MATCHMAKING, PROTOCOL_UCC_SPRAY_ITEM, PROTOCOL_SET_CALLNAME_COLOR_CHANGE,
                            tSetCallnameColorChange);
                        g_pNetworkMgr.SendPacket(cContext, cPacket);
                    }
                    else
                    {
                        AutoLog.LogError(
                            "[ FAIL - FIND USN({0}) szName({1}) ]",
                            cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName);
                    }
                }
                
                // buddy onlocalcallnamecolorchanged
            }
        }

        private static string OnUCCSprayItem(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_UCC_SPRAY_ITEM_C_REQ:
                    OnUCCSprayItemClientReq(cContext, cPacket);
                    return "UCC_SPRAY_ITEM_C_REQ";
                case PROTOCOL_COLOR_CHATTING_ITEM_C_REQ:
                    OnColorChattingItemClientReq(cContext, cPacket);
                    return "COLOR_CHATTING_ITEM_C_REQ";
                case PROTOCOL_COLOR_CALLNAME_ITEM_C_REQ:
                    OnColorCallnameItemClientReq(cContext, cPacket);
                    return "COLOR_CALLNAME_ITEM_C_REQ";
                default:
                    return null;
            }
        }
        
        private static void OnReqViewProfileImprove(CMMUserContext cContext, CPacket cPacket)
        {
            var tProtoRes = new PROTO_VIEW_PROFILE_IMPROVE_RESULT();
            tProtoRes.nUserID = cContext.tStatInfo.nUserID;
            NativeUtil.strncpy(ref tProtoRes.szCharacterName,
                cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
            tProtoRes.nNumKill = cContext.tStatInfo.nKill;
            tProtoRes.nNumDeath = cContext.tStatInfo.nDeath;
            tProtoRes.nNumWin = cContext.tStatInfo.nWin;
            tProtoRes.nNumLose = cContext.tStatInfo.nLose;
            
            tProtoRes.aRankInfo =
                new PROTO_VIEW_PROFILE_IMPROVE_RANK_INFO[MAX_PROFILE_DISPLAY_RANK_INFO_COUNT];
            tProtoRes.aRankInfo[0].nRankType = 1;
            tProtoRes.aRankInfo[1].nRankType = 2;
            tProtoRes.aRankInfo[2].nRankType = 3;
            
            tProtoRes.nAI3Level = 1;
            tProtoRes.nAI3Exp = 0;
            tProtoRes.nAI3Unk = 1;
            tProtoRes.nAI3NextLevelExp = 32;
            tProtoRes.nTotalAchieve = CAchievementSystem.GetInstance().GetAchievementCount();
            tProtoRes.nNumAchieve = cContext.tStatInfo.tAchieve.m_achieves.Count;
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_VIEW_PROFILE_IMPROVE_RESULT);
            cPacket.CopyToUserDataArea(tProtoRes);
            g_pNetworkMgr.SendPacket(cContext, cPacket);
        }

        private static string OnDefaultMMConnectMsg(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_ALIVECHECK:
                    return "ALIVECHECK";
                case PROTOCOL_MM_DISCONNECT:
                    OnMMDisconnect(cContext, cPacket);
                    return "MM_DISCONNECT";
                case PROTOCOL_BUDDY_RETURN_INFO:
                    return "BUDDY_RETURN_INFO";
                case PROTOCOL_MM_EXIT:
                    OnMMExit(cContext, cPacket);
                    return "MM_EXIT";
                case PROTOCOL_SAVE_USERSETTING:
                case PROTOCOL_SAVE_MOUSESETTING:
                    OnSaveUserSetting(cContext, cPacket);
                    return "SAVE_USERSETTING";
                case PROTOCOL_DAILY_SCORE:
                    OnDailyScore(cContext, cPacket);
                    return "DAILY_SCORE";
                case PROTOCOL_REQUEST_CHANNELLIST:
                    OnRequestChannelList(cContext, cPacket);
                    return "CHANNELLIST";
                case PROTOCOL_CHCONNECT:
                    OnChannelConnect(cContext, cPacket);
                    return "CHCONNECT";
                case PROTOCOL_CHANNEL_USERLIST:
                    OnChannelUserList(cContext, cPacket);
                    return "CHANNEL_USERLIST";
                case PROTOCOL_CHLEAVE:
                    OnChannelLeave(cContext, cPacket);
                    return "CHLEAVE";
                case PROTOCOL_CHANGE_OBSERVERDATA:
                    OnChangeObserverData(cContext, cPacket);
                    return "CHANGE_OBSERVERDATA";
                case PROTOCOL_MM_ROOMLIST:
                    OnMMRoomList(cContext, cPacket);
                    return "MM_ROOMLIST";
                case PROTOCOL_MM_ROOMCREATE:
                    OnMMRoomCreate(cContext, cPacket);
                    return "MM_ROOMCREATE";
                case PROTOCOL_MM_ROOMENTER:
                    OnMMRoomEnter(cContext, cPacket);
                    return "MM_ROOMENTER";
                case PROTOCOL_ROOMBOTS_ADD:
                    OnRoomBotsAdd(cContext, cPacket);
                    return "ROOMBOTS_ADD";
                case PROTOCOL_ROOMBOTS_REMOVE:
                    OnRoomBotsRemove(cContext, cPacket);
                    return "ROOMBOTS_REMOVE";
                case PROTOCOL_ROOMTEAM_CHANGE:
                    OnRoomTeamChange(cContext, cPacket);
                    return "ROOMTEAM_CHANGE";
                case PROTOCOL_MM_ROOMSETTING_CHANGE:
                    OnMMRoomSettingChange(cContext, cPacket);
                    return "MM_RMSETTING_CHANGE";
                case PROTOCOL_MM_ROOMLEAVE:
                    OnMMRoomLeave(cContext, cPacket);
                    return "MM_ROOMLEAVE";
                case PROTOCOL_START_GAME:
                    OnStartGame(cContext, cPacket);
                    return "START_GAME";
                case PROTOCOL_FORCE_ROOMLEAVE:
                    OnForceRoomLeave(cContext, cPacket);
                    return "FORCE_ROOMLEAVE";
                case PROTOCOL_SETREADY:
                    OnSetReady(cContext, cPacket);
                    return "SETREADY";
                case PROTOCOL_QUICKJOIN:
                    OnQuickJoin(cContext, cPacket);
                    return "QUICKJOIN";
                case PROTOCOL_INVITE:
                    OnInvite(cContext, cPacket);
                    return "INVITE";
                case PROTOCOL_JOIN_GAME:
                    OnJoinGame(cContext, cPacket);
                    return "JOIN_GAME";
                case PROTOCOL_TUTORIAL_COMPLETE:
                    OnTutorialComplete(cContext, cPacket);
                    return "TUTORIAL_COMPLETE";
                case PROTOCOL_CASHITEM_COUNT_INFO:
                    OnCashItemCountInfo(cContext, cPacket);
                    return "CASHITEM_COUNT_INFO";
                case PROTOCOL_HOST_REPORT:
                    OnHostReport(cContext, cPacket);
                    return "HOST_REPORT";
                case PROTOCOL_INVITEE_LIST:
                    OnInviteeList(cContext, cPacket);
                    return "INVITEE_LIST";
                case PROTOCOL_BUY_ITEM:
                    OnBuyItem(cContext, cPacket);
                    return "BUY_ITEM";
                case PROTOCOL_REPAIR_ITEM:
                    OnRepairItem(cContext, cPacket);
                    return "REPAIR_ITEM";
                case PROTOCOL_REPAIR_ALLITEM:
                    OnRepairAllItem(cContext, cPacket);
                    return "REPAIR_ALLITEM";
                case PROTOCOL_RESELL_ITEM:
                    OnResellItem(cContext, cPacket);
                    return "RESELL_ITEM";
                case PROTOCOL_CASH:
                    CPayLetter.GetInstance().OnGetCash_PayLetter(cContext);
                    return "CASH";
                case PROTOCOL_RESELL_ITEM_COMPENSATION_REQ:
                    OnResellItemReq(cContext, cPacket);
                    return "RESELL_ITEM_REQ";
                case PROTOCOL_TRY_WEAPON_ITEM:
                    return "TRY_WEAPON_ITEM";
                case PROTOCOL_START_HOST_RESULT:
                    OnStartHostResult(cContext, cPacket);
                    return "START_HOST_RESULT";
                case PROTOCOL_JOIN_HOST_RESULT:
                    OnJoinHostResult(cContext, cPacket);
                    return "JOIN_HOST_RESULT";
                case PROTOCOL_HOST_EXIT_REQ:
                    return "HOST_EXIT_REQ";
                case PROTOCOL_HOST_SHIFTING_RESULT:
                    return "HOST_SHIFTING_RESULT";
                case PROTOCOL_HOST_QUALIFY:
                    return "HOST_QUALIFY";
                case PROTOCOL_ENTER_INVEN_REQ:
                    OnEnterInvenReq(cContext, cPacket);
                    return "ENTER_INVEN_REQ";
                case PROTOCOL_INVEN_REQ:
                    OnInvenReq(cContext, cPacket);
                    return "INVEN_REQ";
                case PROTOCOL_UPDATECHARITEM_REQ:
                    OnUpdateCharItemReq(cContext, cPacket);
                    return "UPDATECHARITEM_REQ";
                case PROTOCOL_UPDATESACK_REQ:
                    OnUpdateSackReq(cContext, cPacket);
                    return "UPDATESACK_REQ";
                case PROTOCOL_SETMAINCHAR_REQ:
                    OnSetMainCharReq(cContext, cPacket);
                    return "SETMAINCHAR_REQ";
                case PROTOCOL_SETMAINSACK_REQ:
                    OnSetMainSackReq(cContext, cPacket);
                    return "SETMAINSACK_REQ";
                case PROTOCOL_GETMAINCHAR_REQ:
                    OnGetMainCharReq(cContext, cPacket);
                    return "GETMAINCHAR_REQ";
                case PROTOCOL_GETMAINSACK_REQ:
                    OnGetMainSackReq(cContext, cPacket);
                    return "GETMAINSACK_REQ";
                case PROTOCOL_WEAPONBUYLIST:
                    if (cPacket.GetThirdClass() == PROTOCOL_WEAPONBUYLIST_REQ)
                        OnGetWeaponBuyList(cContext, cPacket);
                    return "WEAPONBUYLIST";
                case PROTOCOL_CONFESS_HACK:
                    PROTO_CONFESS_HACK tConfessHack = default;
                    PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tConfessHack) );
                    
                    CMainServer.GetNetworkManager().GetSocket().CloseClient(cContext);
            
                    // todo print hackinfo log
                    CServerLog.GetLogger().etcinfo(
                        "[CloseClient()Ex]usn({0}), case PROTOCOL_CONFESS_HACK:",
                        cContext.tStatInfo.nUserID);
                    return "CONFESS_HACK";
                case PROTOCOL_ANTI_ADDICTION_INFO_REQ:
                    return "ANTI_ADD_INFO_REQ";
                case PROTOCOL_ANTIBOT_ANTIBOT:
                    return "ANTIBOT_ANTIBOT";
                case PROTOCOL_USEFUNCITEM_REQ:
                    OnUseFuncItemReq(cContext, cPacket);
                    return "USEFUNCITEM_REQ";
                case PROTOCOL_SETFUNCITEMUSEON_REQ:
                    OnSetFuncItemUseOnReq(cContext, cPacket);
                    return "SETFUNCITEMUSEON_REQ";
                case PROTOCOL_FEVER:
                    return OnFeverSystemPacket(cContext, cPacket);
                case PROTOCOL_GACHA_IDENTIFY:
                case PROTOCOL_GACHA_USE_COUPON:
                case PROTOCOL_GACHA_DISPLAY_LIST:
                case PROTOCOL_GACHA_COUPON_LIST:
                    return CGachaHandler.OnDefaultMMPacket(cContext, cPacket);
                case PROTOCOL_GIFT_SECOND:
                    CGiftHandler.OnPacket(cContext, cPacket);
                    return "";
                case PROTOCOL_PING:
                    OnPing(cContext, cPacket);
                    return "PING";
                case PROTOCOL_HOST_BANUSER:
                    OnHostBanUser(cContext, cPacket);
                    return "HOST_BANUSER";
                case PROTOCOL_UCC_SPRAY_ITEM:
                    return OnUCCSprayItem(cContext, cPacket);
                case PROTOCOL_VIEW_PROFILE_IMPROVE:
                    OnReqViewProfileImprove(cContext, cPacket);
                    return "VIEW_PROFILE_IMPROVE";
                case PROTOCOL_SECOND_AUTH:
                    return OnSecondAuthPacket(cContext, cPacket);
                default:
                    return null;
            }
        }
    }
}