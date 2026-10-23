using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x1e)]
    public class AL_MYLEAGUEINFO_REQ : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }

        public void ProcessPacket(byte[] buff, CMMUserContext token)
        {
            //if (buff.Length != ?) { SetLastResult(EPacketError.INCORRECT_PACKET_LENGTH); return; }
            if (token.tStatInfo.nUserID == -1)
            {
                return;
            }

            try
            {
                __DoInternalProcessPacket(new CBufferReader(buff), token);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SERVER_ERROR, token);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            //SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SERVER_NOT_CONNECTED, token);
            SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE eResult, CMMUserContext token)
        {
            try
            {
                // PROTO_AUTOLEAGUE_MYLEAGUEINFO_RES
                var tMyLeagueInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_MYLEAGUEINFO_RES();
                tMyLeagueInfoRet.eResult = eResult;
                tMyLeagueInfoRet.dwJoinedLeagueCount = 1;
                tMyLeagueInfoRet.JoinTeamInfo = new P_ATNM.TeamList[10];

                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_dwLeagueIndex = 122;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_dwTeamIndex = 1;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_TeamMasterUsn = token.tStatInfo.nUserID;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_szTeamName = "GameMaster Team";
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_szTeamPW = "ipgra";
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_dwStatus = 0;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_dwRecord = 0;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_dwTeamUserCount = 1;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_stTeamInfo.m_dwWaitingNo = 0;
                
                tMyLeagueInfoRet.JoinTeamInfo[0].m_StartDate = new SYSTEMTIME()
                {
                    wYear = (ushort) DateTime.Now.Year,
                    wMonth = (ushort) (DateTime.Now.Month + 1),
                    wDayOfWeek = (ushort) DateTime.Now.DayOfWeek,
                    wDay = (ushort) DateTime.Now.Day,
                    wHour = (ushort) DateTime.Now.Hour,
                    wMinute = (ushort) DateTime.Now.Minute,
                    wSecond = (ushort) DateTime.Now.Second,
                    wMilliseconds = (ushort) DateTime.Now.Millisecond
                };
                tMyLeagueInfoRet.JoinTeamInfo[0].m_szLeagueName = "IPGra CF - Official League";
                tMyLeagueInfoRet.JoinTeamInfo[0].m_eMatchType = P_ATNM.MatchType.MATCH_8_TYPE;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_eScheduleType = P_ATNM.ScheduleType.DAY_SCHEDULE_TYPE;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_dwServerNo = 5;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_nChannelNo = 3;
                tMyLeagueInfoRet.JoinTeamInfo[0].m_nRoomNo = 4;
                
                tMyLeagueInfoRet.dwCreatedLeagueCount = 1;
                tMyLeagueInfoRet.CreateLeagueInfo = new P_ATNM.League_Info[10];
                
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_dwLeagueIndex = 122;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_MasterUsn = token.tStatInfo.nUserID;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_szMasterNickName = token.tStatInfo.szCallName;
                // 0 Continous, 1 Daily
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_dwLeagueScheduleType = 0;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_dwLeagueMatchType = P_ATNM.MatchType.MATCH_16_TYPE;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_dwMap = 0;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_dwMode = ROUNDTYPE.ROUNDTYPE_TEAMDEATHMATCH;
                
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime = new SYSTEMTIME();
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wYear = 2020;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wMonth = 4;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wDayOfWeek = 6;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wDay = 7;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wHour = 12;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wMinute = 9;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wSecond = 44;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_tStartTime.wMilliseconds = 101;
                
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_bVisit = 1;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_szLeagueName = "IPGra CF - Official League";
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_szLeaguePW = "";
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_szLeagueDesc =
                    "Join our reward-attracting official league right now!";
                // 0 Recruiting, 1 Running, 2 Running (Greyed out), 3 End
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_dwLeagueStatus = 0;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_bEnableCancel = 0;
                tMyLeagueInfoRet.CreateLeagueInfo[0].m_szLeagueItemID = "9000030301";

                tMyLeagueInfoRet.m_tCurrentTime = new SYSTEMTIME()
                {
                    wYear = (ushort) DateTime.Now.Year,
                    wMonth = (ushort) DateTime.Now.Month,
                    wDayOfWeek = (ushort) DateTime.Now.DayOfWeek,
                    wDay = (ushort) DateTime.Now.Day,
                    wHour = (ushort) DateTime.Now.Hour,
                    wMinute = (ushort) DateTime.Now.Minute,
                    wSecond = (ushort) DateTime.Now.Second,
                    wMilliseconds = (ushort) DateTime.Now.Millisecond
                };

                var packet = new CPacketWriter(0x0a, 0x11, 0x1F);
                packet.CopyToUserDataArea(tMyLeagueInfoRet);
                CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}