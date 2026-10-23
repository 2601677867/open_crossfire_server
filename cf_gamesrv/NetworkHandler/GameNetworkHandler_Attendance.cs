using System;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Network.Packet;
using Network.ProtocolStruct;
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

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        public static void SendAttendanceRewardResult(CMMUserContext cContext,
            CAttendanceSystem.ATTENDANCE_REWARD tReward, bool bWeekend)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ATTENDANCE);
            cPacket.SetThirdClass(PROTOCOL_ATTENDANCE_REWARD_REP);

            var tAttRewardRet = new PROTO_ATTENDANCE_REWARD_REP();
            tAttRewardRet.eResult = PROTO_ATTENDANCE_REWARD_REP.RESULT.SUCCESS;
            tAttRewardRet.bMPUpdated = tReward.eRewardType == ATT_REWARDTYPE.REWARD_MP;
            tAttRewardRet.byUserType = bWeekend ? (byte) 3 : (byte) 0; // special = 3
            tAttRewardRet.eRewardType = tReward.eRewardType;
            tAttRewardRet.iRewardCount = 1;
            tAttRewardRet.tReward = new ST_REWARD_ITEM_INFO[tAttRewardRet.iRewardCount];

            if (tAttRewardRet.eRewardType == ATT_REWARDTYPE.REWARD_MP)
            {
                CMileageSystem.GetInstance().AddMileagePoint(cContext, tReward.iRewardValue);
                tAttRewardRet.tReward[0].eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_MP;
            }
            else if (tAttRewardRet.eRewardType == ATT_REWARDTYPE.REWARD_GP)
            {
                CServerDataManager.AddUserGamePoint(cContext, tReward.iRewardValue);
                tAttRewardRet.tReward[0].eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_GP;
            }
            else if (tAttRewardRet.eRewardType == ATT_REWARDTYPE.REWARD_FEVER)
            {
                CFeverSystem.GetInstance().AddFeverGauge(cContext, tReward.iRewardValue);
                tAttRewardRet.tReward[0].eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_FEVER;
            }
            
            tAttRewardRet.tReward[0].nItemCnt = tReward.iRewardValue;

            cPacket.CopyToUserDataArea(tAttRewardRet);
            CServer.SendMessage(cContext, cPacket);
        }

        public static void ProcessAttendanceReward(CMMUserContext cContext)
        {
            var bRewarded = false;

            if (!cContext.tStatInfo.bAttendanceRewarded)
            {
                var tReward = CAttendanceSystem.GetInstance().GetReward(cContext.tStatInfo.iAttendanceDay);
                SendAttendanceRewardResult(cContext, tReward, false);

                cContext.tStatInfo.bAttendanceRewarded = true;
                bRewarded = true;
            }

            if (CAttendanceSystem.GetInstance().IsWeekend() && !cContext.tStatInfo.bAttendanceWeekendRewarded)
            {
                var tWeekendReward = CAttendanceSystem.GetInstance().GetWeekendReward();
                SendAttendanceRewardResult(cContext, tWeekendReward, true);

                cContext.tStatInfo.bAttendanceWeekendRewarded = true;
                bRewarded = true;
            }

            if (bRewarded)
            {
                CServerDataManager.UpdateUserAttendanceInfo(cContext);
            }
        }

        public static void SendAttendanceInfo(CMMUserContext cContext)
        {
            var tAttendance = new PROTO_ATTENDANCE_INFO_REP();
            tAttendance.eResult = PROTO_ATTENDANCE_INFO_REP.RESULT.SUCCESS;
            CSharedMethod.CopyToSystemTime(DateTime.Now, ref tAttendance.tSystemTime);
            tAttendance.byDummy = 0;
            tAttendance.iNoOfDay = cContext.tStatInfo.iAttendanceDay + 1;
            tAttendance.byShowPopup = cContext.tStatInfo.bAttendanceRewarded ? (byte) 0 : (byte) 1;
            if (CAttendanceSystem.GetInstance().IsWeekend())
                tAttendance.eWeekendFlag = cContext.tStatInfo.bAttendanceWeekendRewarded
                    ? PROTO_ATTENDANCE_INFO_REP.WEEKENDREWARD.WEEKEND_REWARDED
                    : PROTO_ATTENDANCE_INFO_REP.WEEKENDREWARD.WEEKEND_REWARD_AVAILABLE;
            else
                tAttendance.eWeekendFlag = PROTO_ATTENDANCE_INFO_REP.WEEKENDREWARD.NOT_WEEKEND;

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ATTENDANCE);
            cPacket.SetThirdClass(PROTOCOL_ATTENDANCE_INFO_REP);
            cPacket.CopyToUserDataArea(tAttendance);

            CServer.SendMessage(cContext, cPacket);
        }
    }
}