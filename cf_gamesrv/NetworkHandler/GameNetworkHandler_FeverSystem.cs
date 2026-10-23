using System.Collections.Generic;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.Server;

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

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static int GetCurrentFeverStep(CMMUserContext cContext)
        {
            switch (cContext.tStatInfo.byFeverLevel)
            {
                case 0:
                case 1: 
                case 2:
                    var tFeverInfo = CFeverSystem.GetInstance().TryGetFeverInfo(0);
                    if (tFeverInfo != null)
                    {
                        if (cContext.tStatInfo.iFeverTime < tFeverInfo.Value.iRewardGauge2)
                        {
                            if (cContext.tStatInfo.iFeverTime >= tFeverInfo.Value.iRewardGauge1)
                                return 2 * cContext.tStatInfo.byFeverLevel + 1;
                        }
                        else
                        {
                            return 2 * cContext.tStatInfo.byFeverLevel + 2;
                        }
                    }
                    else
                    {
                        CServerLog.PrintFeverSystemLog(
                            " error1 -- usn : {0} , feverlevel: {1} fevertime: {2}  endfevertime : {3}  ",
                            cContext.tStatInfo.nUserID, cContext.tStatInfo.byFeverLevel,
                            cContext.tStatInfo.iFeverTime, cContext.tStatInfo.iEndFeverTime);
                    }
                    
                    return 0;
                case 3:
                    return 2;
                case 4:
                    return 4;
                case 5:
                    return 6;
            }

            return 0;
        }

        private static CFeverSystem.FeverRewardInfo? GetRandomFeverReward(List<CFeverSystem.FeverRewardInfo> lstFeverRewards)
        {
            if (lstFeverRewards == null) return null;
            
            var iRandomValue = CRandomUtil.GetRandomNumber() % 100 + 1;
            var iSumPercentage = 0;
            
            foreach (var reward in lstFeverRewards)
            {
                iSumPercentage += reward.iRewardPercent;
                if (iSumPercentage > iRandomValue)
                    return reward;
            }

            return null;
        }

        public static bool GiveFeverReward(CMMUserContext cContext, byte byRelativeFeverLevel, byte byFeverStep)
        {
            byte byRewardStep;
            if (byFeverStep == 3)
                byRewardStep = (byte) (byRelativeFeverLevel + 7);
            else
                byRewardStep = cContext.tStatInfo.byFeverStep;

            var lstFeverRewards = CFeverSystem.GetInstance().GetFeverRewardInfoList(byRelativeFeverLevel, byFeverStep - 1);
            var tFeverRewardNullable = GetRandomFeverReward(lstFeverRewards);
            if (tFeverRewardNullable == null)
            {
                CServerLog.PrintFeverSystemLog(
                    "GiveFeverReward cannot get random fever reward! USN {0} - feverlevel {1} feverstep {2} rewardstep {3}",
                    cContext.tStatInfo.nUserID, byRelativeFeverLevel, byFeverStep, byRewardStep);
                return false;
            }

            var tFeverReward = tFeverRewardNullable.Value;
            
#if DEBUG
            CServerLog.PrintFeverSystemLog(
                "Random fever reward USN {0} - feverlevel {1} feverstep {2} rewardstep {3} - percent {4} type {5} value {6}",
                cContext.tStatInfo.nUserID, byRelativeFeverLevel, byFeverStep, byRewardStep,
                tFeverReward.iRewardPercent, tFeverReward.eRewardType, tFeverReward.szRewardValue);
#endif
            
            var tReward = new PROTO_REQUEST_FEVER_REWARD_RESULT();
            tReward.eType = tFeverReward.eRewardType;

            var eRewardType = tFeverReward.eRewardType;
            if (eRewardType == FEVERREWARDTYPE.REWARD_ITEM)
            {
                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tFeverReward.szRewardValue);
                if (cItemInfo == null)
                {
                    CServerLog.PrintFeverSystemLog(
                        "GiveFeverReward cannot give fever reward! (cItemInfo == NULL) " +
                        "USN {0} - szRewardValue {1} feverlevel {2} feverstep {3} rewardstep {4}",
                        tFeverReward.szRewardValue, cContext.tStatInfo.nUserID, 
                        byRelativeFeverLevel, byFeverStep, byRewardStep);
                    return false;
                }

                var cSaleInfo = cItemInfo.GetSaleInfo(tFeverReward.szRewardValue);
                if (cSaleInfo == null)
                {
                    CServerLog.PrintFeverSystemLog(
                        "GiveFeverReward cannot give fever reward! (cSaleInfo == NULL) " +
                        "USN {0} - szRewardValue {1} feverlevel {2} feverstep {3} rewardstep {4}",
                        tFeverReward.szRewardValue, cContext.tStatInfo.nUserID, 
                        byRelativeFeverLevel, byFeverStep, byRewardStep);
                    return false;
                }

                var chItemType = cItemInfo.GetItemTypeString();

                if (!CheckUserInventoryFull(cContext, tFeverReward.szRewardValue, out var bUnknownItem) &&
                    !bUnknownItem)
                {
                    CGDBGWParser cParser;
                    bool bSuccess;

                    if (cSaleInfo.bCashItem)
                    {
                        bSuccess = CServerDataManager.ExecuteGameSP(
                            STORE_GIVE_CASH_ITEM, out cParser,
                            cContext.tStatInfo.nUserID, "61", tFeverReward.szRewardValue);
                    }
                    else if (cSaleInfo.bFriendPointItem)
                    {
                        bSuccess = CServerDataManager.ExecuteGameSP(
                            STORE_GIVE_FP_ITEM, out cParser,
                            cContext.tStatInfo.nUserID, tFeverReward.szRewardValue, "61");
                    }
                    else if (cSaleInfo.bMileagePointItem)
                    {
                        bSuccess = CServerDataManager.ExecuteGameSP(
                            STORE_GIVE_MP_ITEM, out cParser,
                            cContext.tStatInfo.nUserID, "61", tFeverReward.szRewardValue);
                    }
                    else
                    {
                        bSuccess = CServerDataManager.ExecuteGameSP(
                            STORE_GIVE_GP_ITEM, out cParser,
                            cContext.tStatInfo.nUserID, "61", tFeverReward.szRewardValue, chItemType);
                    }

                    if (!bSuccess || cParser.IsResultError())
                    {
                        CServerLog.GetLogger().error("GiveFeverReward ExecuteQuery Failed - ItemType {0} Result : {1}", 
                            cItemInfo.eType, cParser.Result);
                        return false;
                    }
                    
                    tReward.lItemSrl = cParser.Result;
                    tReward.iItemIndex = cItemInfo.nIndex;
                    tReward.szItemId = tFeverReward.szRewardValue;
                    tReward.iRewardValue = 0;

                    cContext.cInven.BuyItem(tFeverReward.szRewardValue, cParser.Result, null, null,
                        cItemInfo.nIndex, 0, false);
                    //PROTO_BUY_ITEM.AddAnyTypeItemToServer(cContext, tItem.ITEM_TYPE, tSPResult.Result,
                    //    tItem.ITEM_TYPE, tItem.USE_TYPE1, tItem.USE_EFFECT3);

                    for (var i = 0; i < cItemInfo.byPeriodCount; i++)
                    {
                        if (cItemInfo.aPeriodItem[i].szItemId == tFeverReward.szRewardValue &&
                            cItemInfo.aPeriodItem[i].wMinutePeriod > 0)
                        {
                            tReward.iItemIndex = cItemInfo.nIndex;
                            tReward.wExpireTime = cItemInfo.aPeriodItem[i].wMinutePeriod;
                            break;
                        }
                    }
                }
                else
                {
                    tReward.bNoEnoughSpace = true;
                    CServerDataManager.SetItemStorageMovement(cContext, tFeverReward.szRewardValue,
                        cItemInfo.szItemCode, 61, out _);
                }
                
                CServerDataManager.InsertFeverRewardLog(cContext.tStatInfo.nUserID, 
                    byRewardStep, (byte)tFeverReward.eRewardType, tFeverReward.lRewardValue);
            }
            else if (eRewardType == FEVERREWARDTYPE.REWARD_GAUGE)
            {
                tReward.iRewardValue = (int)tFeverReward.lRewardValue;
                CFeverSystem.GetInstance().AddFeverGauge(cContext, (int)tFeverReward.lRewardValue);
                CServerDataManager.InsertFeverRewardLog(cContext.tStatInfo.nUserID, 
                    byRewardStep, (byte)tFeverReward.eRewardType, tFeverReward.lRewardValue);
            }
            else if (eRewardType == FEVERREWARDTYPE.REWARD_FP)
            {
                tReward.iRewardValue = (int)tFeverReward.lRewardValue;
                // CSuggestFriend::UpdateFriendPoint <- removed
                CServerDataManager.InsertFeverRewardLog(cContext.tStatInfo.nUserID, 
                    byRewardStep, (byte)tFeverReward.eRewardType, tFeverReward.lRewardValue);
            }
            else if (eRewardType == FEVERREWARDTYPE.REWARD_MP)
            {
                tReward.iRewardValue = (int)tFeverReward.lRewardValue;
                tReward.iMPPlusCount = 0;
                
                // CMileageShop::UpdateMileagePoint
                var iRewardCount = (int) tFeverReward.lRewardValue + tReward.iMPPlusCount;
                CMileageSystem.GetInstance().AddMileagePoint(cContext, iRewardCount);

                CServerDataManager.InsertFeverRewardLog(cContext.tStatInfo.nUserID, 
                    byRewardStep, (byte)tFeverReward.eRewardType, iRewardCount);
            }
            
            CServerDataManager.UpdateDBFeverSystemInfo(cContext, false);
            
            tReward.eResult = PROTO_REQUEST_FEVER_REWARD_RESULT.RESULT.SUCCESS;
            tReward.byFeverStep = byRewardStep;
            tReward.byFeverLevel = cContext.tStatInfo.byFeverLevel;
            tReward.iFeverTime = cContext.tStatInfo.iFeverTime;
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_FEVER);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_FEVER_REWARD_RESULT);
            cPacket.CopyToUserDataArea(tReward);
            CServer.SendMessage(cContext, cPacket);
            
            return true;
        }
        
        public static bool SendFeverReward(CMMUserContext cContext)
        {
            var iCurrentFeverStep = GetCurrentFeverStep(cContext);
#if DEBUG
            CServerLog.PrintFeverSystemLog("iCurrentFeverStep {0}", iCurrentFeverStep);
#endif
            if (cContext.tStatInfo.byFeverStep >= 6 || cContext.tStatInfo.byFeverStep == iCurrentFeverStep)
            {
                var tReward = new PROTO_REQUEST_FEVER_REWARD_RESULT();
                tReward.eResult = PROTO_REQUEST_FEVER_REWARD_RESULT.RESULT.FAIL;
                tReward.eType = FEVERREWARDTYPE.REWARD_NONE;
                tReward.byFeverStep = cContext.tStatInfo.byFeverStep;
                tReward.byFeverLevel = cContext.tStatInfo.byFeverLevel;
                tReward.iFeverTime = cContext.tStatInfo.iFeverTime;
                
                var cPacket = new CPacket();
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_FEVER);
                cPacket.SetThirdClass(PROTOCOL_REQUEST_FEVER_REWARD_RESULT);
                cPacket.CopyToUserDataArea(tReward);
                
                CServer.SendMessage(cContext, cPacket);
                return false;
            }

            var bGiven = false;
            while (cContext.tStatInfo.byFeverStep < iCurrentFeverStep)
            {
                cContext.tStatInfo.byFeverStep++;
                switch (cContext.tStatInfo.byFeverStep)
                {
                    case 1: case 2:
                        if (GiveFeverReward(cContext, 0, cContext.tStatInfo.byFeverStep)) bGiven = true;
                        break;
                    case 3: case 4:
                        if (GiveFeverReward(cContext, 1, (byte)(cContext.tStatInfo.byFeverStep - 2))) bGiven = true;
                        break;
                    case 5: case 6:
                        if (GiveFeverReward(cContext, 2, (byte)(cContext.tStatInfo.byFeverStep - 4))) bGiven = true;
                        break;
                }
            }
            
            return bGiven;
        }
        
        public static void SendFeverInfo(CMMUserContext cContext)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_FEVER);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_FEVER_INFO_RESULT);
            
            var tFeverInfo = new PROTO_REQUEST_FEVER_INFO_RESULT();
            tFeverInfo.byFeverLevel = cContext.tStatInfo.byFeverLevel;
            tFeverInfo.iFeverTime = cContext.tStatInfo.iFeverTime;
            if (cContext.tStatInfo.byFeverLevel != 3 && cContext.tStatInfo.byFeverLevel != 4)
            {
                if (cContext.tStatInfo.byFeverLevel == 5) tFeverInfo.iFeverTime = 0;
            }
            else
            {
                tFeverInfo.iFeverTime = cContext.tStatInfo.iEndFeverTime;
            }

            tFeverInfo.byFeverStep = cContext.tStatInfo.byFeverStep;
            
            var wBoost = cContext.cInven.GetVVIPFunctionEffectValue(0, 10, true);
            if (wBoost != 0)
                tFeverInfo.byFeverBoost =
                    (byte) (wBoost / cContext.cInven.GetVVIPFunctionEffectValue(0, 10));
            else
                tFeverInfo.byFeverBoost = 0;
            
            tFeverInfo.wVVIPBoostValue = (short) (wBoost + 100);
            
            cPacket.CopyToUserDataArea(tFeverInfo);
            CServer.SendMessage(cContext, cPacket);
        }
        
        public static void SendFeverTable(CMMUserContext cContext)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_FEVER);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_FEVER_TABLE_RESULT);

            var tFeverTable = new PROTO_FEVER_TABLE
            {
                aNormalFeverValueTable = new FEVERVALUE_TABLE[P_SZ.MAX_FEVER_LEVEL],
                aWeekendFeverValueTable = new FEVERVALUE_TABLE[P_SZ.MAX_FEVER_LEVEL]
            };

            for (var i = 0; i < P_SZ.MAX_FEVER_LEVEL; i++)
            {
                tFeverTable.aNormalFeverValueTable[i].iFeverLevel = i;
                tFeverTable.aNormalFeverValueTable[i].iPointGauge = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iPointGauge;
                tFeverTable.aNormalFeverValueTable[i].iFeverMinute = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iFeverMinute;
                tFeverTable.aNormalFeverValueTable[i].iRewardGauge1 = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iRewardGauge1;
                tFeverTable.aNormalFeverValueTable[i].iRewardGauge2 = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iRewardGauge2;
                tFeverTable.aNormalFeverValueTable[i].iBonusGPPercent = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iBonusGPPercent;
                tFeverTable.aNormalFeverValueTable[i].iBonusEPPercent = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iBonusEPPercent;
                tFeverTable.aNormalFeverValueTable[i].iBonusAPPercent = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iBonusAPPercent;
                tFeverTable.aNormalFeverValueTable[i].iRewardMPCount = CFeverSystem.GetInstance().GetFeverInfo(i, 1).iRewardMPCount;
            }
            
            for (var i = 0; i < P_SZ.MAX_FEVER_LEVEL; i++)
            {
                tFeverTable.aWeekendFeverValueTable[i].iFeverLevel = i;
                tFeverTable.aWeekendFeverValueTable[i].iPointGauge = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iPointGauge;
                tFeverTable.aWeekendFeverValueTable[i].iFeverMinute = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iFeverMinute;
                tFeverTable.aWeekendFeverValueTable[i].iRewardGauge1 = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iRewardGauge1;
                tFeverTable.aWeekendFeverValueTable[i].iRewardGauge2 = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iRewardGauge2;
                tFeverTable.aWeekendFeverValueTable[i].iBonusGPPercent = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iBonusGPPercent;
                tFeverTable.aWeekendFeverValueTable[i].iBonusEPPercent = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iBonusEPPercent;
                tFeverTable.aWeekendFeverValueTable[i].iBonusAPPercent = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iBonusAPPercent;
                tFeverTable.aWeekendFeverValueTable[i].iRewardMPCount = CFeverSystem.GetInstance().GetFeverInfo(i, 5).iRewardMPCount;
            }

            var wDayOfWeek = CFeverSystem.GetInstance().GetDayOfWeek();
            tFeverTable.wIsWeekend = wDayOfWeek == 0 || wDayOfWeek == 5 || wDayOfWeek == 6 ? (short) 1 : (short) 0;
            
            cPacket.CopyToUserDataArea(tFeverTable);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnRequestFeverLevel(CMMUserContext cContext, CPacket cPacket)
        {
            CFeverSystem.GetInstance().ProcessFeverTimestamp(cContext);          
            if (cContext.tStatInfo.byFeverLevel >= 3
                && cContext.tStatInfo.byFeverLevel < 5
                && cContext.tStatInfo.iEndFeverTime <= 0)
            {
                cContext.tStatInfo.byFeverLevel -= 2;
            }
            
            SendFeverInfo(cContext);
        }

        private static void OnRequestFeverReward(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REQUEST_FEVER_REWARD tReward = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReward) );
            
            var bSent = SendFeverReward(cContext);
            if (!bSent)
                CServerLog.PrintFeverSystemLog(
                    "불필요 패킷 Fever Reward 요청 -- usn : {0} , feverlevel: {1} fevertime: {2}  endfevertime : {3}  step: {4} ",
                    cContext.tStatInfo.nUserID,
                    cContext.tStatInfo.byFeverLevel,
                    cContext.tStatInfo.iFeverTime,
                    cContext.tStatInfo.iEndFeverTime,
                    cContext.tStatInfo.byFeverStep);
        }
        
        private static string OnFeverSystemPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_REQUEST_FEVER_INFO:
                    OnRequestFeverLevel(cContext, cPacket);
                    return "REQUEST_FEVER_LEVEL";
                case PROTOCOL_REQUEST_FEVER_REWARD:
                    OnRequestFeverReward(cContext, cPacket);
                    return "REQUEST_FEVER_REWARD";
                case PROTOCOL_REQUEST_FEVER_TABLE:
                    SendFeverTable(cContext);
                    return "REQUEST_FEVER_TABLE";
                default:
                    CServerLog.PrintFeverSystemLog(
                        "클라에서 패킷 잘못 보냄-- usn : {0} , feverlevel: {1} fevertime: {2}  endfevertime : {3}  ",
                        cContext.tStatInfo.nUserID,
                        cContext.tStatInfo.byFeverLevel,
                        cContext.tStatInfo.iFeverTime,
                        cContext.tStatInfo.iEndFeverTime);
                    return "";
            }
        }
    }
}