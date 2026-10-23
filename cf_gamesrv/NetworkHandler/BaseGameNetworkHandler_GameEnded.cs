using System;
using System.Collections.Generic;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Host;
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

using static DBGWMGR.E_GDBGW_DEFS;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler
    {
        private static void SendUserBadgeResult(
            CMMUserContext cContext, ref PROTO_USER_BADGE_RESULT ptUserBadgeResult,
            short nChannelNumber, short nRoomNumber, out bool bSent)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BADGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_USER_BADGE_RESULT);
            cPacket.CopyToUserDataArea(ptUserBadgeResult);
            CServer.SendMessage(cContext, cPacket);

            var tBadgeLevelUpNty = new PROTO_BADGE_LEVELUP_NTY();
            tBadgeLevelUpNty.nBadgeKind = new int[P_SZ.BADGE_KIND_MAX];
            tBadgeLevelUpNty.nBadgeLevel = new int[P_SZ.BADGE_KIND_MAX];

            for (var i = 0; i < P_SZ.BADGE_KIND_MAX; i++)
            {
                if (ptUserBadgeResult.eAchieveResult[i] == E_MISSION_RESULT.E_MISSION_RESULT_SUCCESS)
                {
                    tBadgeLevelUpNty.nBadgeKind[tBadgeLevelUpNty.nLevelupCount] = i;
                    tBadgeLevelUpNty.nBadgeLevel[tBadgeLevelUpNty.nLevelupCount] =
                        ptUserBadgeResult.stUserBadgeInfo.nBadgeLevel[i];
                    tBadgeLevelUpNty.nLevelupCount++;
                }
            }

            if (tBadgeLevelUpNty.nLevelupCount > 0)
            {
                NativeUtil.strncpy(
                    ref tBadgeLevelUpNty.aszNickName,
                    cContext.tStatInfo.szCallName, 
                    P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
                
                CRoomUtil.BCastRoomLobbySend(-1, nChannelNumber, nRoomNumber,
                    PROTOCOL_MM_FIRST, PROTOCOL_BADGE_SYSTEM, PROTOCOL_BADGE_LEVELUP_NTY,
                    tBadgeLevelUpNty);
            }

            if (cContext.tStatInfo.nUserID != -1 &&
                ptUserBadgeResult.eAchieveResult[cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind] ==
                E_MISSION_RESULT.E_MISSION_RESULT_SUCCESS)
            {
                bSent = true;
            }
            else
            {
                bSent = false;
            }
        }
        
        private static void InsertGamePlayLog(short nChannelID, short nRoomID)
        {
            
        }

        private static void UpdateCharacterStat_Calc(CMMUserContext cContext, ref PROTO_USER_STAT ptUserStat)
        { 
            ushort usTotalHeadshots = 0;
            for (var i = 0; i < P_SZ.MAX_WEAPON_CATEGORY2; i++)
            {
                usTotalHeadshots += ptUserStat.iWeaponTypeHeadshotCount[i];
            }

            cContext.tStatInfo.tGameEndData.nHeadshots = usTotalHeadshots;
            
            cContext.tStatInfo.tGameEndData.nOldLevel = cContext.tStatInfo.nLevel;

            // Bind Basic EPs & GPs first
            cContext.tStatInfo.tGameEndData.nAddEP = ptUserStat.iAcquiredEP;
            cContext.tStatInfo.tGameEndData.nAddGP = ptUserStat.iAcquiredGP;
            cContext.tStatInfo.tGameEndData.nPlusEP = 0;
            cContext.tStatInfo.tGameEndData.nAchieveAddGP = 0;
            cContext.tStatInfo.tGameEndData.nAchieveAddEP = 0;
            cContext.tStatInfo.tGameEndData.nAchieveAddFP = 0;
            
            // Fever Lucky Gauge Calculate
            
            if (CRandomUtil.GetRandomNumber() % 100 >= 20)
                cContext.tStatInfo.nFeverLuckyGauge = 0;
            else
                CFeverSystem.GetInstance().AddFeverGauge(cContext, cContext.tStatInfo.nFeverLuckyGauge);
            
            // todo: calculate VVIP add percentage & achieve add percentage
            
            
            
            // Add all together

            cContext.tStatInfo.tGameEndData.nAddEP += cContext.tStatInfo.tGameEndData.nPlusEP;
            cContext.tStatInfo.tGameEndData.nAddEP += cContext.tStatInfo.tGameEndData.nAchieveAddEP;
            cContext.tStatInfo.tGameEndData.nAddGP += cContext.tStatInfo.tGameEndData.nAchieveAddGP;

            // Calc -> multiply by server event boost percentage
            
            cContext.tStatInfo.tGameEndData.nAddEP =
                (int) (cContext.tStatInfo.tGameEndData.nAddEP * CAutoEvent.GetInstance().m_iExpPercentage * 0.01);
            
            cContext.tStatInfo.tGameEndData.nAddGP =
                (int) (cContext.tStatInfo.tGameEndData.nAddGP * CAutoEvent.GetInstance().m_iGPPercentage * 0.01);
            
            // FeverBonus
            if (cContext.tStatInfo.nFerverBonusEPPercent > 0)
                cContext.tStatInfo.tGameEndData.nAddEP =
                    (int) (cContext.tStatInfo.tGameEndData.nAddEP * cContext.tStatInfo.nFerverBonusEPPercent * 0.01);
            if (cContext.tStatInfo.nFerverBonusGPPercent > 0)
                cContext.tStatInfo.tGameEndData.nAddGP =
                    (int) (cContext.tStatInfo.tGameEndData.nAddGP * cContext.tStatInfo.nFerverBonusGPPercent * 0.01);
        }

        private static void SendMyGameResultData(CMMUserContext cContext, ref PROTO_USER_STAT ptUserStat)
        {
            var tMyGameResult = new PROTO_UPDATE_GAMERESULT();

            tMyGameResult.nOldLevel = cContext.tStatInfo.tGameEndData.nOldLevel;
            tMyGameResult.nNewLevel = cContext.tStatInfo.nLevel;
            tMyGameResult.nGetEP = cContext.tStatInfo.tGameEndData.nAddEP;
            tMyGameResult.nGetGP = cContext.tStatInfo.tGameEndData.nAddGP;
            tMyGameResult.nCurrentGP = cContext.tStatInfo.nGamePoint;
            tMyGameResult.nCurrentEP = cContext.tStatInfo.nExp;
            tMyGameResult.nNumPercentageNextLevelEPs = cContext.tStatInfo.nNumPercentageNextLevelEPs;
            tMyGameResult.nNumNextLevelEPs = CMainServer.m_aLevelLimits[cContext.tStatInfo.nLevel];
            tMyGameResult.nMyTotalKill = cContext.tStatInfo.nKill;
            tMyGameResult.nMyTotalDeath = cContext.tStatInfo.nDeath;
            tMyGameResult.nMyTotalWin = cContext.tStatInfo.nWin;
            tMyGameResult.nMyTotalLose = cContext.tStatInfo.nLose;
            tMyGameResult.nMyTotalFriendKill = cContext.tStatInfo.nFriendKillCount;
            tMyGameResult.nMyTotalBadExit = cContext.tStatInfo.nEscapeCount;
            tMyGameResult.nMyHeadShot = cContext.tStatInfo.tGameEndData.nHeadshots;
            tMyGameResult.nMyDrawKill = ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.DRAW];
            tMyGameResult.nMyKnifeKill = ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.KNIFE];
            tMyGameResult.nMySetupC4 = ptUserStat.iNumC4Plant;
            tMyGameResult.nMyBurstC4 = ptUserStat.iNumC4Explode;
            tMyGameResult.nMyRemoveC4 = ptUserStat.iNumC4Defuse;
            tMyGameResult.nMyFriendKill = ptUserStat.iTeamKillCount;

            //tMyGameResult._sbDummy_ = 1;
            //tMyGameResult.byDummy_ = 1;
            //tMyGameResult.b_dummy = 1;
            //tMyGameResult.s_dummy2 = 2;
            tMyGameResult.nSuppliedWeaponInfoIndex = -1;
            tMyGameResult.nNoSuppliedWeaponGP = 0;
            
            tMyGameResult.bShowResult = 0;
            tMyGameResult.nPlusEP = cContext.tStatInfo.tGameEndData.nPlusEP;
            tMyGameResult.nAchievePlusEp = cContext.tStatInfo.tGameEndData.nAchieveAddEP;
            tMyGameResult.nAchievePlusGp = cContext.tStatInfo.tGameEndData.nAchieveAddGP;
            tMyGameResult.nAchievePlusFp = cContext.tStatInfo.tGameEndData.nAchieveAddFP;
            
            tMyGameResult.nFeverBonusGP = cContext.tStatInfo.nFerverBonusGPPercent;
            tMyGameResult.nFeverBonusEP = cContext.tStatInfo.nFerverBonusEPPercent;
            tMyGameResult.nFeverLuckyGauge = cContext.tStatInfo.nFeverLuckyGauge;
            tMyGameResult.nFeverGameGauge = cContext.tStatInfo.nFeverGameGauge;
            tMyGameResult.byFeverLevel = cContext.tStatInfo.byFeverLevel;
            
            tMyGameResult.iFeverTime = 
                cContext.tStatInfo.byFeverLevel < 3 ?
                cContext.tStatInfo.iFeverTime : 
                cContext.tStatInfo.iEndFeverTime;

            cContext.tStatInfo.nFerverBonusAPPercent = 0;
            cContext.tStatInfo.nFerverBonusGPPercent = 0;
            cContext.tStatInfo.nFerverBonusEPPercent = 0;
            cContext.tStatInfo.nFeverLuckyGauge = 0;
            cContext.tStatInfo.nFeverGameGauge = 0;
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_UPDATE_MYGAMERESULT);
            cPacket.CopyToUserDataArea(tMyGameResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void UpdateCharacterStat_BindData(CMMUserContext cContext,
            ref PROTO_FINISHED_GAME_HEAD tFinishedGameHead,
            ref PROTO_USER_STAT ptUserStat)
        {
            cContext.tStatInfo.nLevel = cContext.tStatInfo.tGameEndData.nNewLevel;

            // #### EXP
            cContext.tStatInfo.nTodayExp += cContext.tStatInfo.tGameEndData.nAddEP;
            cContext.tStatInfo.nExp += cContext.tStatInfo.tGameEndData.nAddEP;
            
            // #### GP
            cContext.tStatInfo.nTodayGamePoint += cContext.tStatInfo.tGameEndData.nAddGP;
            cContext.tStatInfo.nGamePoint += cContext.tStatInfo.tGameEndData.nAddGP;

            cContext.tStatInfo.nKill += ptUserStat.iKill;
            cContext.tStatInfo.nDeath += ptUserStat.iDeath;
            cContext.tStatInfo.nWin += ptUserStat.iWinRounds;
            cContext.tStatInfo.nLose += ptUserStat.iLoseRounds;
            cContext.tStatInfo.nFriendKillCount += ptUserStat.iKill;
            cContext.tStatInfo.nDraw += ptUserStat.iDrawRounds;

            cContext.tStatInfo.nTodayPlay++;
            cContext.tStatInfo.nTodayKill += ptUserStat.iKill;
            cContext.tStatInfo.nTodayDeath += ptUserStat.iDeath;
            cContext.tStatInfo.nTodayWin += ptUserStat.iWinRounds;
            cContext.tStatInfo.nTodayLose += ptUserStat.iLoseRounds;
            cContext.tStatInfo.nTodayDraw += ptUserStat.iDrawRounds;
            cContext.tStatInfo.nTodayHeadshot += cContext.tStatInfo.tGameEndData.nHeadshots;
            
            cContext.tStatInfo.nNumPercentageNextLevelEPs = 
                CMainServer.GetNumPercentageNextLevelEPs(cContext, out var nSteppedLev);
            if (nSteppedLev > 0)
            {
                cContext.tStatInfo.tGameEndData.nNewLevel = cContext.tStatInfo.nLevel;
                CServerLog.GetLogger().etcinfo(
                    "[LEVEL_UP_LOG] USN = {0} FROM: {1} -> {2}, exp gained : {3}",
                    cContext.tStatInfo.nUserID,
                    cContext.tStatInfo.tGameEndData.nOldLevel,
                    cContext.tStatInfo.tGameEndData.nNewLevel,
                    cContext.tStatInfo.tGameEndData.nAddEP);
            }
            
            // DB GS_SCORE

            SendMyGameResultData(cContext, ref ptUserStat);

            if (ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_AIMOD &&
                ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_AIMOD2 &&
                ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_AIMOD3 &&
                ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_NANO &&
                ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_NANO3 &&
                ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_NANO4 &&
                ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_NANO5 &&
                ptUserStat.eRoundType != ROUNDTYPE.ROUNDTYPE_NANO6 &&
                cContext.cInven.HasVVIPKillDeathRollbackWeapon())
            {
                VVIPKillDeathRollBack(cContext, ptUserStat.iKill, ptUserStat.iDeath, 
                    tFinishedGameHead.szGameLogSerial, ptUserStat.eRoundType);
            }
        }
        
        private static void UpdateGameResultAndUserPenalty(CMMUserContext cContext, 
            CRoomInfo cRoomInfo,
            ref PROTO_FINISHED_GAME_HEAD tFinishedGameHead, ref PROTO_USER_STAT ptUserStat)
        {
            if (cContext.tStatInfo.nUserID < 0) return;

            var lstParams = new List<object>();
            lstParams.Add(cContext.tStatInfo.nUserID); // p_usn
            lstParams.Add(cContext.tStatInfo.nTodayExp);
            lstParams.Add(cContext.tStatInfo.nTodayGamePoint);
            lstParams.Add(cContext.tStatInfo.nTodayPlay);
            lstParams.Add(cContext.tStatInfo.nTodayKill);
            lstParams.Add(cContext.tStatInfo.nTodayDeath);
            lstParams.Add(cContext.tStatInfo.nTodayHeadshot);
            lstParams.Add(cContext.tStatInfo.nTodayWin);
            lstParams.Add(cContext.tStatInfo.nTodayLose);
            lstParams.Add(cContext.tStatInfo.nTodayDraw);
            lstParams.Add(0); // mvpcount, always 0
            lstParams.Add(cContext.tStatInfo.tGameEndData.nAddGP);
            lstParams.Add(cContext.tStatInfo.tGameEndData.nNewLevel - cContext.tStatInfo.tGameEndData.nOldLevel);
            lstParams.Add(cContext.tStatInfo.tGameEndData.nAddEP);
            lstParams.Add(cContext.tStatInfo.tGameEndData.nAddEP); // RP
            lstParams.Add(1); // play_cnt
            lstParams.Add(ptUserStat.iAliveRounds); // round_cnt
            lstParams.Add(tFinishedGameHead.tTeamStat.tWinTeamIndex == ptUserStat.tTeamIndex ? 1 : 0); // p_mission_success_cnt
            lstParams.Add(ptUserStat.iWinRounds);
            lstParams.Add(ptUserStat.iLoseRounds);
            lstParams.Add(ptUserStat.iDrawRounds);
            lstParams.Add(ptUserStat.iKill);
            lstParams.Add(ptUserStat.iTeamKillCount);
            lstParams.Add(cContext.tStatInfo.tGameEndData.nHeadshots);
            lstParams.Add(ptUserStat.iDeath);
            lstParams.Add(ptUserStat.cEscapeCount);
            lstParams.Add(ptUserStat.iNumC4Plant);
            lstParams.Add(ptUserStat.iNumC4Explode);
            lstParams.Add(ptUserStat.iNumC4Defuse);
            lstParams.Add(ptUserStat.iWeaponTypeHeadshotCount[(int)WEAPONCATEGORY.RIFLE]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.RIFLE]);
            lstParams.Add(ptUserStat.iWeaponTypeHeadshotCount[(int)WEAPONCATEGORY.SNIPER_RIFLE]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.SNIPER_RIFLE]);
            lstParams.Add(ptUserStat.iWeaponTypeHeadshotCount[(int)WEAPONCATEGORY.SMG]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.SMG]);
            lstParams.Add(ptUserStat.iWeaponTypeHeadshotCount[(int)WEAPONCATEGORY.SHOTGUN]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.SHOTGUN]);
            lstParams.Add(ptUserStat.iWeaponTypeHeadshotCount[(int)WEAPONCATEGORY.HEAVY]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.HEAVY]);
            lstParams.Add(ptUserStat.iWeaponTypeHeadshotCount[(int)WEAPONCATEGORY.PISTOL]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.PISTOL]);
            lstParams.Add(ptUserStat.iWeaponTypeHeadshotCount[(int)WEAPONCATEGORY.KNIFE]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.KNIFE]);
            lstParams.Add(ptUserStat.iWeaponTypeKillCount[(int)WEAPONCATEGORY.DRAW]);
            lstParams.Add((int)ptUserStat.eRoundType);
            lstParams.Add(1); // p_mod_play
            lstParams.Add(ptUserStat.iWinRounds); // p_mod_win
            lstParams.Add(ptUserStat.iLoseRounds); // p_mod_lose
            lstParams.Add(ptUserStat.iDrawRounds); // p_mod_draw
            lstParams.Add(ptUserStat.iKill); // p_mod_kill
            lstParams.Add(ptUserStat.iDeath); // p_mod_death
            lstParams.Add(cContext.tStatInfo.nLevel);
            lstParams.Add(cContext.tStatInfo.tGameEndData.nAddGP);
            lstParams.Add(cContext.tStatInfo.nGamePoint - cContext.tStatInfo.tGameEndData.nAddGP);
            lstParams.Add(""); // mission_date
            lstParams.Add("N"); // p_mission_success_flag
            lstParams.Add(0); // p_daily_mission_1
            lstParams.Add(0); // p_daily_mission_2
            lstParams.Add(0); // p_daily_mission_3
            lstParams.Add(0); // p_month_success_cnt
            lstParams.Add(0); // p_mission_success_type
            lstParams.Add(0); // p_success_mission_no
            lstParams.Add(""); // p_card_puzzle
            
            lstParams.Add(cRoomInfo.nRealMapType); // p_map_id
            lstParams.Add(cRoomInfo.eWeaponType); // p_map_kind
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind); // p_medal_kind
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel); // p_medal_lev
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nBadgeLevel[0]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[0, 0]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[0, 1]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[0, 2]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nBadgeLevel[1]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[1, 0]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[1, 1]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[1, 2]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nBadgeLevel[2]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[2, 1]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[2, 2]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nBadgeLevel[3]); // elite lev
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nBadgeLevel[4]); // special lev
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[4, 1]);
            lstParams.Add(cContext.tStatInfo.tBadgeInfo.nAchieveValue[4, 2]);
            lstParams.Add(0); // p_ai_resurrect_cnt
            lstParams.Add("N");
            lstParams.Add(0); // p_mission_card_cnt
            
            CServerLog.GetLogger().info("===BadgeResult : {0},{1},{2}", 
                cContext.tStatInfo.nUserID,
                cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind,
                cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel);
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_GS_SCORE, out var cParser,
                lstParams.ToArray());

            if (!bSuccess)
            {
                CServerLog.GetLogger().error("[ExecuteQuery Failed][CBaseGameNetworkHandler::UpdateGameResultAndUserPenalty]");
                return;
            }

            if (cParser.Result != 1)
            {
                CServerLog.GetLogger().error("유저 정보 CF_USER 업데이트 {0} 실패", cParser.Result);
                CServerLog.GetLogger().error("STORE_GS_SCORE 쿼리 실패");
                return;
            }
        }

        protected static void SetForceFinishedGame(short nChannelNumber, short nRoomNumber)
        {
            var tHostShiftingFinished = new PROTO_HOST_SHIFTING_FINISHED();
            CMainServer.GetNetworkManager().BCastRoomLobbySend(-1,
                nChannelNumber, nRoomNumber,
                PROTOCOL_MATCHMAKING, PROTOCOL_HOST_SHIFTING_FINISHED, 0,
                tHostShiftingFinished);
            
            CServerLog.GetLogger().info(
                "[SetForceFinishedGame] CHANNEL ID : {0}, ROOM ID : {1} / FAIL And FAIL Seleting New Host",
                nChannelNumber, nRoomNumber);
            
            SendRoomBossChange(nChannelNumber, nRoomNumber);

            var tGameFinishedNty = new PROTO_NOTIFY_GAMEFINISHED();
            var iNewHostKey = g_pChannelMgmt.SetFinishedGame(nChannelNumber, nRoomNumber, false);

            if (iNewHostKey != 0)
            {
                if (iNewHostKey == -1 || iNewHostKey == -2)
                {
                    tGameFinishedNty.nMapType = g_pChannelMgmt.GetRealMapType(nChannelNumber, nRoomNumber);
                    SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_REMOVE, -1, nChannelNumber, nRoomNumber, -1);
                    CServerLog.GetLogger().info(
                        "[SetForceFinishedGame] CHANNEL ID : {0}, ROOM ID : {1} / FAIL And FAIL Seleting New Host And Removed Room",
                        nChannelNumber, nRoomNumber);
                    return;
                }
            }

            g_pChannelMgmt.RecoveryMapType(nChannelNumber, nRoomNumber);
            
            tGameFinishedNty.nMapType = g_pChannelMgmt.GetMapType(nChannelNumber, nRoomNumber);
            tGameFinishedNty.bAbnormal = true;
            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelNumber, nRoomNumber, -1);
            CMainServer.GetNetworkManager().BCastRoomLobbySend(-1, nChannelNumber, nRoomNumber,
                PROTOCOL_MATCHMAKING, PROTOCOL_NOTIFY_GAMEFINISHED, 0, tGameFinishedNty);
            
            if (CheckAIModeHostMove(nChannelNumber, nRoomNumber, out var nMoveClientKey))
                SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_MOVE, nMoveClientKey);
        }
        
        public static void ProcessGameEnded(
            short nChannelNumber, short nRoomNumber,
            ref PROTO_FINISHED_GAME_HEAD tFinishedGameHead, ref PROTO_USER_STAT[] aUserStat,
            int iHostClientKey)
        {
            CServerLog.GetLogger().info(
                "{0}, AIClearInfo {1}",
                "CBaseGameNetworkHandler::ProcessGameEnded",
                tFinishedGameHead.AIMoreInfo.nTotalUser);

            var pRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelNumber, nRoomNumber);
            
            var tGameEndedResult = new PROTO_GAME_ENDED_RESULT();

            var cPacket = new CPacket();

            CMMUserContext pHostSocketContext = null;
            if (iHostClientKey >= 0)
            {
                pHostSocketContext = CMainServer.GetNetworkManager().GetSocketContext(iHostClientKey);
                if (pHostSocketContext == null) return;
            }

            if (NativeUtil.strcmp(tFinishedGameHead.szGameLogSerial, "GS Terminated") == 0)
            {
                CServerLog.GetLogger().info("[PROTOCOL_GAME_ENDED] GS Terminated");
                
                CServerLog.PrintGMGMTDestroyInfo(
                    "[GMGMT_DETROY_ROOM][PushForceFinishedGame][GS Terminated] CHANNEL : {0}, ROOM : {1}, GameLogSrl : {2}",
                    pRoomInfo.pcUserStatInfo.aStatInfo[0].nChannelID,
                    pRoomInfo.pcUserStatInfo.aStatInfo[0].nRoomID, pRoomInfo.szGameLogSerial);
                SetForceFinishedGame(nChannelNumber, nRoomNumber); // todo -> async push
                //PushForceFinishedGame(channel, room)
                return;
            }

            if (!pRoomInfo.m_bCSModeFlag)
            {
                if (!tFinishedGameHead.sProtoHashData.CheckHashData(null, pRoomInfo.szGameLogSerial))
                {
                    AutoLog.LogError("[ CheckHashData : pHostSocketContext ({0}) ]", pHostSocketContext.nClientKey);
                    AutoLog.LogError("[ CheckHashData2 : pHostSocketContext ({0}) ]", pHostSocketContext.nClientKey);

                    return;   
                }
            }

            if (tFinishedGameHead.nRoomNumber == -2 ||
                NativeUtil.strlen(tFinishedGameHead.szGameLogSerial) != P_SZ.GAME_SERIAL_LENGTH)
            {
                if (pHostSocketContext != null)
                {
                    CServerLog.GetLogger().error(
                        "[ Non-host Client({0}) Sends This Protocol : pHostSocketContext({1})",
                        pHostSocketContext.tStatInfo.szCallName,
                        pHostSocketContext.nClientKey);
                }
                
                return;
            }

            if (pRoomInfo.m_bCSModeFlag)
            {
                tGameEndedResult.eResult = GAMEENDED_RESULT.GAMEENDED_SUCCESS;
            }
            else if (iHostClientKey >= 0)
            {
                tGameEndedResult.eResult = GAMEENDED_RESULT.GAMEENDED_SUCCESS;
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_GAME_ENDED_RESULT);
                cPacket.CopyToUserDataArea(tGameEndedResult);
                CServer.SendMessage(pHostSocketContext, cPacket);
            }

            if (tGameEndedResult.eResult != GAMEENDED_RESULT.GAMEENDED_SUCCESS)
            {
                return;
            }

            var iTotalTickTimeStart = NativeUtil.GetTickCount();
            
            // Process User Stat
            var iUserStatTickTimeStart = NativeUtil.GetTickCount();

            var tGameResultNty = new PROTO_NOTIFY_GAMERESULT();
            tGameResultNty.eRoundType = pRoomInfo.eGameRule;
            tGameResultNty.eClanGameType = CLANGAMETYPE.CLANGAME_NONE;
            tGameResultNty.bIsDeathZeroGame = CAutoEvent.GetInstance().m_bDeathReset ? (byte)1: (byte)0;
            tGameResultNty.tWinTeamIndex = tFinishedGameHead.tTeamStat.tWinTeamIndex;
            tGameResultNty.nWinTeamResult = (ushort) tFinishedGameHead.tTeamStat.iWinTeamScore;
            tGameResultNty.nLoseTeamResult = (ushort) tFinishedGameHead.tTeamStat.iLoseTeamScore;
            tGameResultNty.lMVPUsn = tFinishedGameHead.iMVPUserID;
            tGameResultNty.iFirstKillUSN = tFinishedGameHead.iFirstKillUserID;
            tGameResultNty.lLastKillUsn = tFinishedGameHead.iLastKillUserID;
            tGameResultNty.lAceUsn = tFinishedGameHead.iAceUserID;
            tGameResultNty.lTopEscapeUsn = tFinishedGameHead.lTopEscapeUserID;
            
            tGameResultNty.tProtoGameResultUser = new PROTO_GAMERESULT_USER[P_SZ.SF_MAX_USER_IN_ROOM];
            
            for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
            {
                var nClientKeyInRoom = g_pChannelMgmt.GetClientKeyInRoom(nChannelNumber, nRoomNumber, i);
                
                if (nClientKeyInRoom < 0 ||
                    nClientKeyInRoom == 10000)
                {
                    tGameResultNty.tProtoGameResultUser[i].lUsn = -1;
                    tGameResultNty.tProtoGameResultUser[i].ePCBGrade = PCBGRADE.MAX_PCBGRADE;
                    tGameResultNty.tProtoGameResultUser[i].nNameCardIndex1 = -1;
                    tGameResultNty.tProtoGameResultUser[i].nNameCardIndex2 = -1;
                    continue;
                }

                var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                
                if (cContext == null || cContext.tStatInfo.nUserID == -1)
                {
                    tGameResultNty.tProtoGameResultUser[i].lUsn = -1;
                    tGameResultNty.tProtoGameResultUser[i].ePCBGrade = PCBGRADE.MAX_PCBGRADE;
                    tGameResultNty.tProtoGameResultUser[i].nNameCardIndex1 = -1;
                    tGameResultNty.tProtoGameResultUser[i].nNameCardIndex2 = -1;
                    continue;
                }
                
                ref var tSlotInfo = ref g_pChannelMgmt.GetUserInfoInRoom(nChannelNumber, nRoomNumber, nClientKeyInRoom);
                if (!tSlotInfo.bPlay && !tSlotInfo.bIsBoss) continue;
                if (tSlotInfo.bIsObserver || tSlotInfo.bIsBots) continue;
                
                //CBadgeSystem.GetInstance().ProcessBadgeResult(pRoomInfo.m_gPlayers[i], out var ptUserBadgeResult);
                //SendUserBadgeResult(
                //    pRoomInfo.m_gPlayers[i], ref ptUserBadgeResult,
                //    nChannelNumber, nRoomNumber, out _);

                UpdateCharacterStat_Calc(cContext, ref aUserStat[i]);
                UpdateCharacterStat_BindData(cContext, ref tFinishedGameHead, ref aUserStat[i]);
                UpdateGameResultAndUserPenalty(cContext, pRoomInfo, ref tFinishedGameHead, ref aUserStat[i]);

                tGameResultNty.tProtoGameResultUser[i].lUsn = cContext.tStatInfo.nUserID;
                tGameResultNty.tProtoGameResultUser[i].nOldLevel = cContext.tStatInfo.tGameEndData.nOldLevel;
                tGameResultNty.tProtoGameResultUser[i].nSteppedLevel = (short)
                    (cContext.tStatInfo.tGameEndData.nNewLevel - cContext.tStatInfo.tGameEndData.nOldLevel);
                tGameResultNty.tProtoGameResultUser[i].nNewLevel = cContext.tStatInfo.tGameEndData.nNewLevel;
                tGameResultNty.tProtoGameResultUser[i].nGetEP = cContext.tStatInfo.tGameEndData.nAddEP;
                tGameResultNty.tProtoGameResultUser[i].nPlusEP = cContext.tStatInfo.tGameEndData.nPlusEP;
                tGameResultNty.tProtoGameResultUser[i].nAchievePlusEp = cContext.tStatInfo.tGameEndData.nAchieveAddEP;
                tGameResultNty.tProtoGameResultUser[i].nAchievePlusGp = cContext.tStatInfo.tGameEndData.nAchieveAddGP;
                tGameResultNty.tProtoGameResultUser[i].ePCBGrade = PCBGRADE.MAX_PCBGRADE;
                tGameResultNty.tProtoGameResultUser[i].nCallNameColorIndex = (byte)cContext.tStatInfo.m_eNameColor;
                tGameResultNty.tProtoGameResultUser[i].bSpecialUser = cContext.tStatInfo.bSpecialUser;
                tGameResultNty.tProtoGameResultUser[i].bySpecialUserLevel = cContext.tStatInfo.byVIPLevel;
                tGameResultNty.tProtoGameResultUser[i].bGreenCommunityUser = cContext.tStatInfo.bGreenCommunityUser;
                tGameResultNty.tProtoGameResultUser[i].stMainBadgeInfo = cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo;
                tGameResultNty.tProtoGameResultUser[i].achieveDisplayInfo =
                    cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
                tGameResultNty.tProtoGameResultUser[i].bUserHaveGPUpItem = 0;
                tGameResultNty.tProtoGameResultUser[i].bUserHaveEPUpItem = 1;
                tGameResultNty.tProtoGameResultUser[i].bIsFriendSameRoom = 0;
                tGameResultNty.tProtoGameResultUser[i].is_global_room_enter_ = 0;
                tGameResultNty.tProtoGameResultUser[i].dwVVIPItemCount = cContext.cInven.GetVVIPItemCount();

                if (cContext.tStatInfo.m_nNameCardIndex2 > 0)
                    tGameResultNty.tProtoGameResultUser[i].nNameCardIndex1 = 0;
                else
                    tGameResultNty.tProtoGameResultUser[i].nNameCardIndex1 = -1;
                tGameResultNty.tProtoGameResultUser[i].nNameCardIndex2 = cContext.tStatInfo.m_nNameCardIndex2;
            }
            
            var iUserStatTickTimeEnd = NativeUtil.GetTickCount();

            //REQ_USER_BADGE_INFO.SendResultPacket(pCorrectUserToken);

            g_pChannelMgmt.SetFinishedGame(nChannelNumber, nRoomNumber, false);

            var tGameFinishedNty = new PROTO_NOTIFY_GAMEFINISHED();
            tGameFinishedNty.nMapType = g_pChannelMgmt.GetRealMapType(nChannelNumber, nRoomNumber);
            tGameFinishedNty.bAbnormal = false;

            g_pChannelMgmt.RecoveryMapType(nChannelNumber, nRoomNumber);

            CMainServer.GetNetworkManager().BCastRoomLobbySend(-1, nChannelNumber, nRoomNumber,
                PROTOCOL_MATCHMAKING, PROTOCOL_NOTIFY_GAMEFINISHED, 0, tGameFinishedNty);
            
            CMainServer.GetNetworkManager().BCastRoomLobbySend(-1, nChannelNumber, nRoomNumber,
                PROTOCOL_MATCHMAKING, PROTOCOL_NOTIFY_GAMERESULT, 0, tGameResultNty);
            
            SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelNumber, nRoomNumber, -1);
            
            if (CheckAIModeHostMove(nChannelNumber, nRoomNumber, out var nMoveClientKey))
                SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_MOVE, nMoveClientKey);
            
            var iTotalTickTimeEnd = NativeUtil.GetTickCount();
            
            CServerLog.PrintTimeInfo(
                "[PROTOCOL_GAME_ENDED] TIME : (TOTAL) {0} ms, (STAT) {1} ms",
                iTotalTickTimeEnd - iTotalTickTimeStart, 
                iUserStatTickTimeEnd - iUserStatTickTimeStart);
        }
    }
}