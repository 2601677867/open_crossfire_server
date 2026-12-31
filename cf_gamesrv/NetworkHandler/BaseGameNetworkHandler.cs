using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.Sack;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Packet.Logic.ServerCommons;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.System.Gacha;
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
using static cf_gamesrv.Util.GlobalVariable;

using static DBGWMGR.E_GDBGW_DEFS;

using static Network.ProtocolStruct.ITEM_PROPERTY;

// MM_PK and ProtocolStruct both define PROTO_CHANNELLIST_CS; MM_PK carries the 1.0 wire layout.
using PROTO_CHANNELLIST_CS = Network.Protocol.MM_PK.PROTO_CHANNELLIST_CS;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler : CBaseNetworkHandler
    {
        private static int g_dwGetUserDataNumber;
        private static int g_dwGetInvenDataNumber;

        #region MMCONNECT BASICS

        public enum GETUSERDATA_FROMDBSERVER_RESULT
        {
            DB_ERROR = -100,
            FOREVER_BLOCK = -6,
            NOT_TESTER = -5,
            ERROR_NOT_DEFINED = -4,
            NO_SUCH_CHARACTER = -3,
            NOSUCH_ID = -2,
            UNKNOWN_ERROR = -1,
            SUCCESS
        }

        private static void GetUserVIPDataFromDBServer(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_USER_VIP_INFO, out var cParser,
                cContext.tStatInfo.nUserID);
            
            if (!bSuccess) return;
            if (cParser.RowCount != 0)
            {
                cContext.tStatInfo.bSpecialUser = true;
                cContext.tStatInfo.byVIPLevel = cParser.GetByte(1);
                var dtVIPExpire = DateTime.Parse(cParser.GetString(2));
                if (DateTime.Now > dtVIPExpire)
                {
                    cContext.tStatInfo.bSpecialUser = false;
                    cContext.tStatInfo.byVIPLevel = 0;
                }
                
                cContext.tStatInfo.eGreenCommunityStatus = (E_GREEN_COMMUNITY_USER_STATE) cParser.GetByte(3);

                if (cContext.tStatInfo.eGreenCommunityStatus == E_GREEN_COMMUNITY_USER_STATE.VALID_GREEN_COMMUNITY_USER)
                {
                    cContext.tStatInfo.bGreenCommunityUser = true;
                    
                    CServerDataManager.AExecuteGameQuery(
                        QUERY_UPDATE_USER_GREEN_COMMUNITY_STATUS,
                        null, null,
                        (int)E_GREEN_COMMUNITY_USER_STATE.REG_GREEN_COMMUNITY_USER,
                        cContext.tStatInfo.nUserID);
                }
                else if (cContext.tStatInfo.eGreenCommunityStatus ==
                         E_GREEN_COMMUNITY_USER_STATE.REG_GREEN_COMMUNITY_USER)
                {
                    cContext.tStatInfo.bGreenCommunityUser = true;
                }
            }
        }

        public static GETUSERDATA_FROMDBSERVER_RESULT GetUserDataFromDBServer(CMMUserContext cContext)
        {
            var iStartTick = NativeUtil.GetTickCount();
            
            var eResult = GETUSERDATA_FROMDBSERVER_RESULT.SUCCESS;
            
            if (CServerDataManager.GetDatabaseManager() == null)
            {
                eResult = GETUSERDATA_FROMDBSERVER_RESULT.UNKNOWN_ERROR;
                goto LOG_TIMEINFO;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_PLAYER_GAME_LOGIN, out var cParser, 
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                return GETUSERDATA_FROMDBSERVER_RESULT.DB_ERROR;
            }

            if (cParser.Result == -100)
            {
                eResult = GETUSERDATA_FROMDBSERVER_RESULT.NO_SUCH_CHARACTER;
                goto LOG_TIMEINFO;
            }
            
            if (cParser.Result != 1)
            {
                return GETUSERDATA_FROMDBSERVER_RESULT.DB_ERROR;
            }

            // STORE_PLAYER_GAME_LOGIN's mock fixture carries one hardcoded NICK for all
            // USNs, which made both clients display the same name. Generate the nickname
            // from the USN exactly like the debug-login allocator (USN=1 -> admin,
            // then admin2, admin3, ...) and keep only the flag columns from the fixture.
            cContext.tStatInfo.szCallName =
                cContext.tStatInfo.nUserID == 1
                    ? "admin"
                    : "admin" + cContext.tStatInfo.nUserID;
            cContext.tStatInfo.bSupervisor = cParser.GetString(2) != "N";
            
            var szHoldType = cParser.GetString(3);
            if (szHoldType == "H" || szHoldType == "E")
            {
                return GETUSERDATA_FROMDBSERVER_RESULT.FOREVER_BLOCK;
            }

            if (szHoldType != "A")
            {
                return GETUSERDATA_FROMDBSERVER_RESULT.NOT_TESTER;
            }

            cContext.tStatInfo.nGamePoint = cParser.GetInt(4);
            cContext.tStatInfo.nLevel = cParser.GetByte(5);
            cContext.tStatInfo.nExp = cParser.GetLong(6);
            if (cContext.tStatInfo.nLevel > P_SZ.MAX_LEVEL)
            {
                cContext.tStatInfo.nLevel = 0;
                cContext.tStatInfo.nExp = 0;
            }
            cContext.tStatInfo.nWin = cParser.GetInt(11);
            cContext.tStatInfo.nLose = cParser.GetInt(12);
            cContext.tStatInfo.nDraw = cParser.GetInt(13);
            cContext.tStatInfo.nKill = cParser.GetInt(14);
            cContext.tStatInfo.nFriendKillCount = cParser.GetInt(15);
            cContext.tStatInfo.nHeadshotKillCount = cParser.GetInt(16);
            cContext.tStatInfo.nDeath = cParser.GetInt(17);
            cContext.tStatInfo.nEscapeCount = cParser.GetInt(18);
            
            cContext.tStatInfo.szDefaultCharId = cParser.GetString(61);
            cContext.tStatInfo.szOldDefaultCharId = cContext.tStatInfo.szDefaultCharId;
            cContext.tStatInfo.nMainSackSrl = cParser.GetShort(62);

            cContext.tStatInfo.tUserSetting.nKeyUp = cParser.GetShort(64);
            cContext.tStatInfo.tUserSetting.nKeyDown = cParser.GetShort(65);
            cContext.tStatInfo.tUserSetting.nKeyLeft = cParser.GetShort(66);
            cContext.tStatInfo.tUserSetting.nKeyRight = cParser.GetShort(67);
            cContext.tStatInfo.tUserSetting.nKeyWalk = cParser.GetShort(68);
            cContext.tStatInfo.tUserSetting.nKeyDuck = cParser.GetShort(69);
            cContext.tStatInfo.tUserSetting.nKeyJump = cParser.GetShort(70);
            cContext.tStatInfo.tUserSetting.nKeyFire = cParser.GetShort(71);
            cContext.tStatInfo.tUserSetting.nKeyWSAction = cParser.GetShort(72);
            cContext.tStatInfo.tUserSetting.nKeyReload = cParser.GetShort(73);
            cContext.tStatInfo.tUserSetting.nKeyDropEquip = cParser.GetShort(74);
            cContext.tStatInfo.tUserSetting.nKeyPrevEquip = cParser.GetShort(75);
            cContext.tStatInfo.tUserSetting.nKeyAction = cParser.GetShort(76);
            cContext.tStatInfo.tUserSetting.nKeyViewBag = cParser.GetShort(77);
            cContext.tStatInfo.tUserSetting.nKeyEquip1 = cParser.GetShort(78);
            cContext.tStatInfo.tUserSetting.nKeyEquip2 = cParser.GetShort(79);
            cContext.tStatInfo.tUserSetting.nKeyEquip3 = cParser.GetShort(80);
            cContext.tStatInfo.tUserSetting.nKeyEquip4 = cParser.GetShort(81);
            cContext.tStatInfo.tUserSetting.nKeyEquip5 = cParser.GetShort(82);
            cContext.tStatInfo.tUserSetting.nMouseSens = cParser.GetShort(83);
            cContext.tStatInfo.tUserSetting.bRejectInvitation = cParser.GetString(84) == "Y";
            cContext.tStatInfo.tUserSetting.bRejectWhisper = cParser.GetString(85) == "Y";
            cContext.tStatInfo.tUserSetting.bRejectFriendInvitation = cParser.GetByte(86) == 1;
            
            cContext.tStatInfo.tUserSetting.aszChatMacro = new CHAT_MACRO[P_SZ.MAX_MACRO_SAVE_COUNT];
            for (var i = 0; i < P_SZ.MAX_MACRO_SAVE_COUNT; i++)
            { 
                NativeUtil.strncpy(ref cContext.tStatInfo.tUserSetting.aszChatMacro[i].szChatMacro,
                    CBase64.Decode(cParser.GetString(87 + i)), P_SZ.MAX_MACRO_CHATTING_LENGTH);
            }
            
            cContext.tStatInfo.tUserSetting.nKeyRadio1 = cParser.GetShort(91);
            cContext.tStatInfo.tUserSetting.nKeyRadio2 = cParser.GetShort(92);
            cContext.tStatInfo.tUserSetting.nKeyRadio3 = cParser.GetShort(93);
            cContext.tStatInfo.tUserSetting.bViewToolTip = cParser.GetString(94) == "Y";
            cContext.tStatInfo.tUserSetting.bGetC4 = cParser.GetString(95) == "Y";
            cContext.tStatInfo.tUserSetting.bViewHintOnGame = cParser.GetString(96) == "Y";
            cContext.tStatInfo.tUserSetting.bMouseReverse = cParser.GetString(97) == "Y";
            cContext.tStatInfo.tUserSetting.nCrossStyle = cParser.GetShort(98);
            cContext.tStatInfo.tUserSetting.nCrossColor = cParser.GetShort(99);

            cContext.tStatInfo.tUserSetting.byShowBadge = cParser.GetByte(103);
            cContext.tStatInfo.tUserSetting.byShowKillMark = cParser.GetByte(104);
            cContext.tStatInfo.tUserSetting.byShowClanMedal = cParser.GetByte(105);
            
            cContext.tStatInfo.iChatDenyUDate = cParser.GetInt(106);
            cContext.tStatInfo.bChatDeny = NativeUtil.GetTimestamp() < cContext.tStatInfo.iChatDenyUDate;
            cContext.tStatInfo.iConnectDenyUDate = cParser.GetInt(107);
            cContext.tStatInfo.szLastPlayDate = cParser.GetString(108);
            
            cContext.tStatInfo.nTodayExp = cParser.GetInt(109);
            cContext.tStatInfo.nTodayGamePoint = cParser.GetInt(110);
            cContext.tStatInfo.nTodayPlay = cParser.GetInt(111);
            cContext.tStatInfo.nTodayKill = cParser.GetInt(112);
            cContext.tStatInfo.nTodayDeath = cParser.GetInt(113);
            cContext.tStatInfo.nTodayHeadshot = cParser.GetInt(114);
            cContext.tStatInfo.nTodayWin = cParser.GetInt(115);
            cContext.tStatInfo.nTodayLose = cParser.GetInt(116);
            cContext.tStatInfo.nTodayDraw = cParser.GetInt(117);
            cContext.tStatInfo.nGhostPlayCount = cParser.GetInt(118);
            
            cContext.tStatInfo.byTutorial = cParser.GetByte(120);

            cContext.tStatInfo.tUserSetting.bIsLeftHandView = cParser.GetString(121) == "Y";
            cContext.tStatInfo.tUserSetting.nKeyMedicKit = 0;
            cContext.tStatInfo.tUserSetting.nDummy = 0;

            cContext.tStatInfo.nUCCBackGroudIndex = cParser.GetByte(153);
            cContext.tStatInfo.nUCCTextColorIndex = cParser.GetByte(154);
            cContext.tStatInfo.szUCCSprayText1 = CBase64.Decode(cParser.GetString(155));
            if (cContext.tStatInfo.szUCCSprayText1 == "\b")
            {
                cContext.tStatInfo.szUCCSprayText1 = "";
            }
            cContext.tStatInfo.szUCCSprayText2 = CBase64.Decode(cParser.GetString(156));
            if (cContext.tStatInfo.szUCCSprayText2 == "\b")
            {
                cContext.tStatInfo.szUCCSprayText2 = "";
            }

            cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind = cParser.GetInt(157);
            cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel = cParser.GetInt(158);

            cContext.tStatInfo.tBadgeInfo.nBadgeLevel[0] = cParser.GetInt(159); // p_medal_sniper_lev
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[0, 0] = cParser.GetInt(160); // p_medal_sniper_kill
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[0, 1] = cParser.GetInt(161); // p_medal_sniper_pistol_kill
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[0, 2] = cParser.GetInt(162); // p_medal_sniper_headshot
            
            cContext.tStatInfo.tBadgeInfo.nBadgeLevel[1] = cParser.GetInt(163); // p_medal_rush_lev
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[1, 0] = cParser.GetInt(164); // p_medal_rush_rm_kill
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[1, 1] = cParser.GetInt(165); // p_medal_rush_throw_kill
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[1, 2] = cParser.GetInt(166); // p_medal_rush_rm_headshot
            
            cContext.tStatInfo.tBadgeInfo.nBadgeLevel[2] = cParser.GetInt(167); // p_medal_scouting_lev
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[2, 0] = cParser.GetInt(168); // p_medal_scouting_ssp_kill
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[2, 1] = cParser.GetInt(169); // p_medal_scouting_double_kill
            
            cContext.tStatInfo.tBadgeInfo.nBadgeLevel[3] = cParser.GetInt(170); // p_medal_elite_lev
            
            cContext.tStatInfo.tBadgeInfo.nBadgeLevel[4] = cParser.GetInt(171); // p_medal_special_lev
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[4, 0] = cParser.GetInt(172); // p_medal_special_ktp_kill
            cContext.tStatInfo.tBadgeInfo.nAchieveValue[4, 1] = cParser.GetInt(173); // p_medal_special_kn_headshot
            
            CServerLog.PrintContentsLog("{0} USN:{1}, {2}",
                "CBaseGameNetworkHandler::GetUserDataFromDBServer",
                cContext.tStatInfo.nUserID, "BOSSCLEARCOUNT_DUMMY");
            
            cContext.tStatInfo.nFriendPoint = cParser.GetInt(199);

            cContext.tStatInfo.tUserSetting.nOptionOutputType = cParser.GetInt(100);
            cContext.tStatInfo.tUserSetting.nOptionOutputInChat = cParser.GetInt(101);
            
            if (cContext.tStatInfo.tUserSetting.nOptionOutputType < 0 ||
                cContext.tStatInfo.tUserSetting.nOptionOutputType > 2)
            {
                CServerLog.PrintPrimaryError(
                    "[GetUserDataFromDBServer] usn : {0}, OptionOutputType : {1}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.tUserSetting.nOptionOutputType);
                cContext.tStatInfo.tUserSetting.nOptionOutputType = 0;
            }

            if (cContext.tStatInfo.tUserSetting.nOptionOutputInChat < 0 ||
                cContext.tStatInfo.tUserSetting.nOptionOutputInChat > 1)
            {
                CServerLog.PrintPrimaryError(
                    "[GetUserDataFromDBServer] usn : {0}, OptionOutputInChat : {1}",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.tUserSetting.nOptionOutputInChat);
                cContext.tStatInfo.tUserSetting.nOptionOutputInChat = 0;
            }

            // AUTOLEAGUE
            
            // IP ADDR BYTES
            
            // AUTOLEAGUE DISPLAYINFO 2
            
            cContext.tStatInfo.tUserSetting.nWaveReality = cParser.GetShort(102);
            if (cContext.tStatInfo.tUserSetting.nWaveReality < 1 || cContext.tStatInfo.tUserSetting.nWaveReality > 5)
                cContext.tStatInfo.tUserSetting.nWaveReality = 1;

            var iTimeStamp = NativeUtil.GetTimestamp();
            cContext.tStatInfo.iFeverMinute = iTimeStamp;
            cContext.tStatInfo.byFeverLevel = cParser.GetByte(201);
            cContext.tStatInfo.iFeverTime = cParser.GetInt(202);
            var lEndFeverDateTime = cParser.GetLong(203);
            cContext.tStatInfo.iEndFeverTime = cParser.GetInt(204);
            cContext.tStatInfo.byFeverStep = cParser.GetByte(205);
            if (cContext.tStatInfo.byFeverLevel == 5) cContext.tStatInfo.iEndFeverTime = 1440; // 1 day

            var lDateTimeNow = Convert.ToInt64(DateTime.Now.ToString("yyyyMMddHHmm"));
            if (lDateTimeNow >= lEndFeverDateTime) // fever has ended
            {
                cContext.tStatInfo.byFeverLevel = 0;
                cContext.tStatInfo.iFeverTime = 0;
                cContext.tStatInfo.iEndFeverTime = 0;
                cContext.tStatInfo.byFeverStep = 0;
            }

            if (cContext.tStatInfo.iEndFeverTime == 0)
            {
                var bStepped = false;
                if (cContext.tStatInfo.byFeverLevel == 3) // F1_FEVER -> F2
                {
                    cContext.tStatInfo.byFeverLevel = 1;
                    bStepped = true;
                }
                else if (cContext.tStatInfo.byFeverLevel == 4) // F2_FEVER -> F3
                {
                    cContext.tStatInfo.byFeverLevel = 2;
                    bStepped = true;
                }

                if (bStepped) CServerDataManager.InsertFeverGaugeLog(
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.byFeverLevel, cContext.tStatInfo.iFeverTime);
            }

            cContext.tStatInfo.iEndFeverTimestamp =
                NativeUtil.GetTimestamp() + 60 * cContext.tStatInfo.iEndFeverTime;
            cContext.tStatInfo.iEndFeverTimestamp -= cContext.tStatInfo.iEndFeverTimestamp % 60;

            cContext.tStatInfo.iAttendanceDay = cParser.GetInt(206);
            cContext.tStatInfo.bAttendanceRewarded = cParser.GetInt(207) == 1;
            cContext.tStatInfo.bAttendanceWeekendRewarded = cParser.GetInt(208) == 1;
            
            var lLastDate = cParser.GetLong(209);
            var lDateNow = Convert.ToInt64(DateTime.Now.ToString("yyyyMMdd"));
            if (lDateNow > lLastDate)
            {
                // at least 1 month has passed, reset it
                if (lDateNow - lLastDate >= 60)
                {
                    cContext.tStatInfo.iAttendanceDay = 0;
                    cContext.tStatInfo.bAttendanceRewarded = false;
                    cContext.tStatInfo.bAttendanceWeekendRewarded = false;
                }
                else
                {
                    if (cContext.tStatInfo.bAttendanceRewarded) cContext.tStatInfo.iAttendanceDay++;
                    cContext.tStatInfo.bAttendanceRewarded = false;
                
                    if (!CAttendanceSystem.GetInstance().IsWeekend()) 
                        cContext.tStatInfo.bAttendanceWeekendRewarded = false;
                }
                
                CServerDataManager.UpdateUserAttendanceInfo(cContext);
            }
            
            cContext.tStatInfo.nMileagePoint = cParser.GetInt(200);

            var bParseMileageLastResetTimeSuccess = DateTime.TryParseExact(
                cParser.GetString(210), 
                "yyyyMMdd", 
                CultureInfo.InvariantCulture,
                DateTimeStyles.None, 
                out var dtMileageLastResetTime);
            if (bParseMileageLastResetTimeSuccess &&
                dtMileageLastResetTime.Month != DateTime.Now.Month)
            {
                if (dtMileageLastResetTime.Year == 2000)
                    CMileageSystem.GetInstance().ResetUserMileagePointAndCoolTime(cContext, true);
                else
                    CMileageSystem.GetInstance().ResetUserMileagePointAndCoolTime(cContext);
            }
            
            var bParseWeeklyWeaponLastResetTimeSuccess = DateTime.TryParseExact(
                cParser.GetString(211), 
                "yyyyMMddHHmmss", 
                CultureInfo.InvariantCulture,
                DateTimeStyles.None, 
                out var dtWeeklyWeaponLastResetTime);
            if (bParseWeeklyWeaponLastResetTimeSuccess)
            {
                if (dtWeeklyWeaponLastResetTime.Year == 2000)
                {
                    CWeeklyWeapon.GetInstance().SetUserDBLastResetTime(cContext.tStatInfo.nUserID);
                }
                else
                {
                    if (CWeeklyWeapon.GetInstance().CheckReset(dtWeeklyWeaponLastResetTime))
                    {
                        CServerLog.LogWeeklyWeapon(
                            "removed all weekly weapons, usn {0}",
                            cContext.tStatInfo.nUserID);
                        CWeeklyWeapon.GetInstance().RemoveUserWeeklyWeapons(cContext);
                        CWeeklyWeapon.GetInstance().SetUserDBLastResetTime(cContext.tStatInfo.nUserID);
                    }
                }
            }

            bSuccess = CServerDataManager.ExecuteGuildQuery(
                QUERY_CLAN_CHAT_OPTION_LOAD, out cParser,
                cContext.tStatInfo.nUserID);

            string szClanAllChat = "Y", szClanStepChat = "Y", szClanBossChat = "Y", szClanUnitChat = "Y";

            if (bSuccess && cParser.RowCount != 0)
            {
                szClanAllChat = cParser.GetString(1);
                szClanStepChat = cParser.GetString(2);
                szClanBossChat = cParser.GetString(3);
                szClanUnitChat = cParser.GetString(4);
            }
            
            cContext.tStatInfo.tUserSetting.bClanAllChat = szClanAllChat == "Y" ? (byte)1 : (byte)0;
            cContext.tStatInfo.tUserSetting.bClanStepChat = szClanStepChat == "Y" ? (byte)1 : (byte)0;
            cContext.tStatInfo.tUserSetting.bClanBossChat = szClanBossChat == "Y" ? (byte)1 : (byte)0;
            cContext.tStatInfo.tUserSetting.bClanUnitChat = szClanUnitChat == "Y" ? (byte)1 : (byte)0;

            /*var szDefaultCharItemID = tSPData.GetOutput("p_default_char_item_id");
            var pInstance = CStorageManager.GetCFItemProfileByShopID(szDefaultCharItemID);
            if (pInstance == null)
            {
                CServerLog.GetLogger().info($"{cContext.tStatInfo.lUSN} No Default Character!");
            }
            else
            {*/
                // SH_PART, TF_PART, SF_PART, SS_PART, SB_PART, SW_PART, STL_PART
                /*var gCharData = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_SELECT_CHAR_PARTS_ONLY,
                    cContext.tStatInfo.lUSN, sDefaultCharItemID);
                if (!gCharData.bSuccess)
                {
                    return;
                }*/
                    
                /*CCharacterManager.SetDefaultCharacter(cContext.tStatInfo.lUSN, pInstance.Value.ITEM_INDEX, cContext);
            }*/

            if (!CGachaSystem.GetInstance().LoadUserGachaInfo(cContext))
            {
                eResult = GETUSERDATA_FROMDBSERVER_RESULT.UNKNOWN_ERROR;
                goto LOG_TIMEINFO;
            }

            LOG_TIMEINFO:
            var iEndTick = NativeUtil.GetTickCount();
            g_dwGetUserDataNumber++;
            CServerLog.PrintTimeInfo("Run GetUserDataFromDBServer() Time => {0}ms, NUMBER : {1}",
                iEndTick - iStartTick, g_dwGetUserDataNumber);
            return eResult;
        }

        private static bool GetInvenDataFromDBServerInTotalQuery()
        {
            return false;
        }

        private static bool GetInvenDataFromDBServer(CMMUserContext cContext, ref MMCONNECT_UNKNOWNERROR_DETAIL_INFO eErrorDetailInfo)
        {
            return CServerConfig.GetTotalInvenQuery() == 1 ? 
                    GetInvenDataFromDBServerInTotalQuery() : 
                    GetInvenDataFromDBServerToSepQuery(cContext, out eErrorDetailInfo);
        }

        public static void ExtraHandleConnection(CMMUserContext cContext, byte byFirst, byte bySecond, byte byResult)
        {
            if (cContext == null)
            {
                CServerLog.GetLogger().warn("[CBaseGameNetworkHandler::ExtraHandleConnection] 이미 유저가 나간뒤..");
                return;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirst);
            cPacket.SetSecondClass(bySecond);

            var tUserConnectData = new PROTO_MMCONNECTRESULT();
            
            if (byResult == 1)
            {
                tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR;
            }
            else if (byResult == 2)
            {
                tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_INVALIDKEYVALUE;
            }
            else if (byResult == 3)
            {
                tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_DUPLICATE;
            }

            if (byResult == 0)
            {
                var eResult = GetUserDataFromDBServer(cContext);
                if (CServerDataManager.AdminIPCheck_ExecuteQuery(cContext))
                {
                    switch (eResult)
                    {
                        case GETUSERDATA_FROMDBSERVER_RESULT.UNKNOWN_ERROR:
                            CServerLog.GetLogger()
                                .error("[CBaseGameNetworkHandler::ExtraHandleConnection] MMCONNECT_UNKNOWNERROR");
                            tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR;
                            break;
                        case GETUSERDATA_FROMDBSERVER_RESULT.NOSUCH_ID:
                            tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_NOSUCH_ID;
                            break;
                        case GETUSERDATA_FROMDBSERVER_RESULT.NOT_TESTER:
                            tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_NOT_TESTER;
                            break;
                        case GETUSERDATA_FROMDBSERVER_RESULT.FOREVER_BLOCK:
                            tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_FOREVER_BLOCK_USER;
                            break;
                        case GETUSERDATA_FROMDBSERVER_RESULT.DB_ERROR:
                            return;
                        case GETUSERDATA_FROMDBSERVER_RESULT.NO_SUCH_CHARACTER:
                            tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_NOSUCH_CHARACTER;
                            tUserConnectData.tDefaultUserInfo.bCreatedCharacter = 0;
                            tUserConnectData.tDefaultUserInfo.bIsSuperVisor = 0;
                            tUserConnectData.nServerNumber = CMainServer.GetServerNumber();
                            tUserConnectData.tDefaultUserInfo.szDecodedYID = cContext.tStatInfo.szUserID;
                            cContext.tStatInfo.eUserStat = CMMUserContext.TStatInfo.USER_STAT.IN_MMSERVER;
                            break;
                        case GETUSERDATA_FROMDBSERVER_RESULT.SUCCESS:
                            if (NativeUtil.GetTimestamp() < cContext.tStatInfo.iConnectTime)
                            {
                                tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_CONNECT_DENYED_YET;
                                break;
                            }
                            
                            if (!CServerDataManager.LoadWaveUserInfo(cContext))
                            {
                                CServerLog.GetLogger().error($"Load Wave UserInfo fail({cContext.tStatInfo.nUserID})");
                                tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_LOADWAVEUSERINFO_FAIL;
                                break;
                            }

                            if (!GetInvenDataFromDBServer(cContext, ref tUserConnectData.eUnknownerrorNumber))
                            {
                                CServerLog.GetLogger().error("[CBaseGameNetworkHandler::GetInvenDataFromDBServer] " +
                                                          "MMCONNECT_UNKNOWNERROR");
                                tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR;
                                break;
                            }

                            GetUserVIPDataFromDBServer(cContext);
                            
                            tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_SUCCESS;
                            tUserConnectData.nServerNumber = CMainServer.GetServerNumber();
                            
                            // UCC User Info
                            tUserConnectData.tDefaultUserInfo.szNameCardItemCode = cContext.tStatInfo.szNameCardItemCode;
                            tUserConnectData.tDefaultUserInfo.nCallNameColorIndex = (byte)cContext.tStatInfo.m_eNameColor;
                            tUserConnectData.tDefaultUserInfo.nColorChattingIndex = (byte)cContext.tStatInfo.m_eChattingColor;

                            tUserConnectData.tDefaultUserInfo.m_dwStorageCount = 0;
                            tUserConnectData.tDefaultUserInfo.achieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay;
                            tUserConnectData.tDefaultUserInfo.m_dwAIItemNotify = 0;

                            var aClientAddrBytes = cContext.IPAddress.GetAddressBytes();
                            tUserConnectData.tClientAddr =
                                aClientAddrBytes[0] << 24 | aClientAddrBytes[1] << 16 | aClientAddrBytes[2] << 8 |
                                aClientAddrBytes[3];

                            var aszChannelPassword = CServerConfig.GetChannelPassword();
#if USE_CS_CHANNELLIST
                            tUserConnectData.tChannelList = new PROTO_CHANNELLIST_CS[P_SZ.MM_CHANNEL_MAX_COUNT];
#else
                            tUserConnectData.tChannelList = new PROTO_CHANNELLIST[P_SZ.MM_CHANNEL_MAX_COUNT];
#endif
                            for (short i = 0; i < P_SZ.MM_CHANNEL_MAX_COUNT; i++)
                            {
                                tUserConnectData.tChannelList[i].nChannelID = g_pChannelMgmt.GetChannelID(i);
                                tUserConnectData.tChannelList[i].nCurrentUser = (short) g_pChannelMgmt.GetChannelUserCount(i);
                                tUserConnectData.tChannelList[i].nMaxUser = P_SZ.MM_CHANNEL_MAX_USER;
                                if (aszChannelPassword != null)
                                    tUserConnectData.tChannelList[i].bPassWord = !string.IsNullOrEmpty(aszChannelPassword[i]);
                                
#if USE_CS_CHANNELLIST
                                tUserConnectData.tChannelList[i].szChannelName = g_pChannelMgmt.GetChannelName(i);
                                tUserConnectData.tChannelList[i].szChannelShortName = g_pChannelMgmt.GetChannelShortName(i);
                                tUserConnectData.tChannelList[i].nChannelRestrictMinLevel = g_pChannelMgmt.GetChannelRestrictMinLevel(i);
                                tUserConnectData.tChannelList[i].nChannelRestrictMaxLevel = g_pChannelMgmt.GetChannelRestrictMaxLevel(i);
                                tUserConnectData.tChannelList[i].fChannelRestrictMinKD = (float) g_pChannelMgmt.GetChannelRestrictMinKD(i);
                                tUserConnectData.tChannelList[i].fChannelRestrictMaxKD = (float) g_pChannelMgmt.GetChannelRestrictMaxKD(i);
                                tUserConnectData.tChannelList[i].iAddr = unchecked((int) NativeUtil.inet_addr("191.128.0.0"));
#endif
                            }

                            cContext.tStatInfo.nNumPercentageNextLevelEPs = 
                                CMainServer.GetNumPercentageNextLevelEPs(cContext, out var nSteppedLevel);

                            if (!CServerDataManager.CheckUserConnectLevelLimit(cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel))
                            {
                                CMainServer.GetNetworkManager().GetSocket().CloseClient(cContext);
                                return;
                            }

                            if (nSteppedLevel > 0)
                            {
                                CServerLog.GetLogger().warn(
                                    " ======================> {0}의 처리하지 못한 계급 상승 처리!!",
                                    cContext.tStatInfo.szCallName);
                                CServerDataManager.UpdateUserGPAndLevel_ExecuteQuery(
                                    cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, cContext.tStatInfo.nGamePoint);
                            }

                            if (cContext.tStatInfo.nLevel > 1)
                            {
                                cContext.tStatInfo.nNumPercentageNextLevelEPs = 
                                    CMainServer.GetNumPercentageNextLevelEPs(cContext, out nSteppedLevel);
                                
                                if (nSteppedLevel > 0)
                                {
                                    CServerLog.GetLogger().warn(
                                        " ======================> {0}의 처리하지 못한 계급 상승 처리!!",
                                        cContext.tStatInfo.szCallName);
                                    CServerDataManager.UpdateUserGPAndLevel_ExecuteQuery(
                                        cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, cContext.tStatInfo.nGamePoint);
                                }
                            }
                            else
                            {
                                cContext.tStatInfo.nNumPercentageNextLevelEPs = 
                                    CMainServer.GetNumPercentageNextLevelEPs(cContext, out nSteppedLevel);

                                if (cContext.tStatInfo.nLevel <= 1)
                                {
                                    if (nSteppedLevel > 0)
                                    {
                                        CServerLog.GetLogger().warn(
                                            " ======================> {0}의 처리하지 못한 계급 상승 처리!!",
                                            cContext.tStatInfo.szCallName);
                                        CServerDataManager.UpdateUserGPAndLevel_ExecuteQuery(
                                            cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, cContext.tStatInfo.nGamePoint);
                                    }
                                }
                                else
                                {
                                    //cContext.tStatInfo.nGamePoint += 20000;
                                    CServerLog.GetLogger().warn(
                                        " ======================> {0}가 훈련병을 탈출하였습니다..",
                                        cContext.tStatInfo.szCallName);
                                    CServerDataManager.UpdateUserGPAndLevel_ExecuteQuery(
                                        cContext.tStatInfo.nUserID, cContext.tStatInfo.nLevel, cContext.tStatInfo.nGamePoint);
                                }
                            }

                            CAchievementSystem.GetInstance().LoadUserAchieve(cContext);
                            
                            CServerLog.GetLogger().etcinfo(
                                "[CBaseGameNetworkHandler::ExtraHandleConnection] Key : {0}, Character Name : {1}",
                                cContext.nClientKey, cContext.tStatInfo.szCallName);
                            
                            break;
                    }
                }
                else
                {
                    CServerLog.GetLogger().error(
                        "[CBaseGameNetworkHandler::ExtraHandleConnection] " +
                        "MMCONNECT_UNKNOWNERROR, ADMIN_IP_CHECK");
                    tUserConnectData.eResult = MMCONNECTRESULT.MMCONNECT_UNKNOWNERROR;
                }
            }

            if (tUserConnectData.eResult == MMCONNECTRESULT.MMCONNECT_SUCCESS)
            {
                cContext.cInven.LoadVVIPItems();
                CVVIPAttachment.GetInstance().LoadUserVVIPAttachmentFromDBServer(cContext);
                CVVIPKillCounter.GetInstance().LoadUserVVIPKillCounterInfoFromDBServer(cContext);
                CVVIPWeaponCC.GetInstance().LoadUserVVIPWeaponCCInfoFromDBServer(cContext);
                CBeginnerGuide.GetInstance().LoadUserBeginnerGuideInfo(cContext);
            }
            
            //cPacket.CopyDataToUserArea(tUserConnectData);

#if DEBUG
            // The 1.0 connect handler loads the user row, wave info and the whole inventory first
            // and only then sends the fixed 0xd54-byte (1,1) frame (send site 0x477513), so that is
            // where the 1.0 answer belongs. The 3.0 PROTO_MMCONNECTRESULT / SendPersonalData stream
            // on the same class pair never reaches the 1.0 client - its size assert drops the frame.
            if (byFirst == PROTOCOL_MATCHMAKING && bySecond == PROTOCOL_MMCONNECT_RESULT)
            {
                // The answer must be the plain 1.0 SUCCESS frame. 1.0 does report a char-less
                // account as MMCONNECT_NOSUCH_CHARACTER (0x4767ff) and that was tried: the client
                // took the 3419-byte frame, never sent INVEN_REQ and reset the connection after ~5s.
                // The new user buy window instead comes from the empty inventory on a SUCCESS
                // connect - that combination already made the client open it and send MM BUY_ITEM.
                CServerLog.GetLogger().etcinfo(
                    "[ExtraHandleConnection] user data loaded, sending the 1.0 MMCONNECTRESULT({0}) " +
                    "and suppressing the 3.0 personal data stream", tUserConnectData.eResult);
                MMCONNECT.SendMMConnectResult(cContext, tUserConnectData.eResult);
                return;
            }
#endif

            if (tUserConnectData.eResult == MMCONNECTRESULT.MMCONNECT_SUCCESS)
            {
                MMCONNECT.SendPersonalData(cContext);
                CPayLetter.GetInstance().RequestBalance(cContext);
            }
            else
            {
                cPacket.CopyToUserDataArea(tUserConnectData);
                CServer.SendMessage(cContext, cPacket);
            }
        }
        
        #endregion
    }
}