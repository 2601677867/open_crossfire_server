using System;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.System
{
    public class CAttendanceSystem : CSingleton<CAttendanceSystem>
    {
        public const int MAX_ATTENDANCE_DAY = 7;
        
        public struct ATTENDANCE_REWARD
        {
            public ATT_REWARDTYPE eRewardType;
            public int iRewardValue;
        }
        
        private short m_wDayOfWeek;
        private CPacket m_cNtyPacket;
        
        private ATTENDANCE_REWARD[] m_aRewards;
        private ATTENDANCE_REWARD m_tWeekendReward;
        private ATTENDANCE_REWARD m_tFeverReward;

        public CAttendanceSystem()
        {
            m_aRewards = new ATTENDANCE_REWARD[MAX_ATTENDANCE_DAY];
            for (var i = 0; i < MAX_ATTENDANCE_DAY; i ++) m_aRewards[i] = new ATTENDANCE_REWARD();
            m_tWeekendReward = new ATTENDANCE_REWARD();

            m_tFeverReward = new ATTENDANCE_REWARD
            {
                eRewardType = ATT_REWARDTYPE.REWARD_FEVER,
                iRewardValue = CFeverSystem.GetInstance().GetFeverInfo(0).iPointGauge // 100% fever
            };
        }

        public ATTENDANCE_REWARD GetReward(int iAttendanceDay)
        {
            return iAttendanceDay >= MAX_ATTENDANCE_DAY ? m_tFeverReward : m_aRewards[iAttendanceDay];
        }

        public ATTENDANCE_REWARD GetWeekendReward()
        {
            return m_tWeekendReward;
        }
        
        public bool IsWeekend()
        {
            return m_wDayOfWeek == 6 || m_wDayOfWeek == 0;
        }

        public void SetDayOfWeek(short wDayOfWeek)
        {
            m_wDayOfWeek = wDayOfWeek;
            CServerLog.PrintAttendanceSystemLog("SetDayOfWeek() Changed DayOfWeek, m_nDayOfWeek => {0} ", wDayOfWeek);
        }
        
        public void OnNewDayStarts()
        {
            CServerLog.PrintAttendanceSystemLog("Start InitAttendanceSystemAllUser()");
            InitAttendanceSystemAllUser();
            CServerLog.PrintAttendanceSystemLog("success to initialize Attendance player info");
            //SetDayOfWeek(DateTime.Now.DayOfWeek.ToShort());
        }
        
        private void InitAttendanceSystemAllUser()
        {
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var cContext = (CMMUserContext) userTokenBase;
                if (cContext.tStatInfo.nUserID != -1)
                {
                    if (DateTime.Today.Day == 1) // it's a new month
                    {
                        cContext.tStatInfo.bAttendanceRewarded = false;
                        cContext.tStatInfo.iAttendanceDay = 0; // reset att day
                        cContext.tStatInfo.bAttendanceWeekendRewarded = false;
                    }
                    else
                    {
                        cContext.tStatInfo.bAttendanceRewarded = false;
                        cContext.tStatInfo.iAttendanceDay++;
                        if (!IsWeekend()) cContext.tStatInfo.bAttendanceWeekendRewarded = false;
                    }

                    CServerDataManager.UpdateUserAttendanceInfo(cContext);
                    
                    CServer.SendMessage(cContext, m_cNtyPacket);
                }
            }
        }
        
        public bool LoadAttendanceRewardInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_SELECT_ATTENDANCE_REWARD_INFO, out var cParser);
            if (!bSuccess || cParser.RowCount <= 0) return false;

            while (cParser.Peek())
            {
                var iDay = cParser.GetInt(1);
                var iRewardType = cParser.GetInt(2);
                var iRewardValue = cParser.GetInt(3);

                var eRewardType = iRewardType switch
                {
                    1 => ATT_REWARDTYPE.REWARD_GP,
                    2 => ATT_REWARDTYPE.REWARD_FEVER,
                    5 => ATT_REWARDTYPE.REWARD_MP,
                    _ => ATT_REWARDTYPE.REWARD_MP
                };

                if (iDay == -1) // weekend extra reward
                {
                    m_tWeekendReward.eRewardType = eRewardType;
                    m_tWeekendReward.iRewardValue = iRewardValue;
                }
                else
                {
                    if (iDay <= 0 || iDay > MAX_ATTENDANCE_DAY) return false;
                    m_aRewards[iDay - 1].eRewardType = eRewardType;
                    m_aRewards[iDay - 1].iRewardValue = iRewardValue;
                }

            }
            
            SetDayOfWeek(DateTime.Now.DayOfWeek.ToShort());
            
            m_cNtyPacket = new CPacket();
            m_cNtyPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            m_cNtyPacket.SetSecondClass(MM_PK.PROTOCOL_ATTENDANCE);
            m_cNtyPacket.SetThirdClass(MM_PK.PROTOCOL_ATTENDANCE_INITIALIZE);

            return true;
        }

        public string OnPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case MM_PK.PROTOCOL_ATTENDANCE_INFO_REQ:
                    CGameNetworkHandler.SendAttendanceInfo(cContext);
                    return "ATTENDANCE_INFO_REQ";
                case MM_PK.PROTOCOL_ATTENDANCE_REWARD_REQ:
                    CGameNetworkHandler.ProcessAttendanceReward(cContext);
                    return "ATTENDANCE_REWARD_REQ";
                default:
                    CServerLog.PrintAttendanceSystemLog(
                        "[CAttendanceSystem::OnPacket] invalid client packet, third class = {0}",
                        cPacket.GetThirdClass());
                    return "";
            }
        }
    }
}