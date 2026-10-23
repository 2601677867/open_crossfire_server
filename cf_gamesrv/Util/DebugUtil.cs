using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;

using static Network.Protocol.P_SZ;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.Util
{
    public static class DebugUtil
    {
        public static void DumpRoomInfo()
        {
            if (g_pChannelMgmt == null)
            {
                CServerLog.GetLogger().debug("DumpRoomInfo : g_pChannelMgmt == NULL!!!");
                return;
            }

            for (short nChannelID = 0; nChannelID < MM_CHANNEL_MAX_COUNT; nChannelID++)
            for (short nRoomID = 0; nRoomID < MM_CHANNEL_MAX_ROOM; nRoomID++)
            {
                var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
                if (cRoomInfo == null)
                {
                    CServerLog.GetLogger().debug(
                        "DumpRoomInfo : critical | ch {0} rm {1} roominfo == NULL!!!",
                        nChannelID, nRoomID);
                    continue;
                }

                if (cRoomInfo.nRoomID == -1)
                {
                    continue;
                }

                CServerLog.GetLogger().debug("[{0}][{1}]:", nChannelID, nRoomID);
                CServerLog.GetLogger().debug("\t       nRoomID : {0}", cRoomInfo.nRoomID);
                CServerLog.GetLogger().debug("\t       bIsOpen : {0}", cRoomInfo.bIsOpen);
                CServerLog.GetLogger().debug("\t  bRoomNoEnter : {0}", cRoomInfo.bRoomNoEnter);
                CServerLog.GetLogger().debug("\t    bIsLoading : {0}", cRoomInfo.bIsLoading);
                CServerLog.GetLogger().debug("\t      bStarted : {0}", cRoomInfo.bStarted);
                CServerLog.GetLogger().debug("\t     nRoomUser : {0}", cRoomInfo.nRoomUser);
                CServerLog.GetLogger().debug("\t  nRoomMaxUser : {0}", cRoomInfo.nRoomMaxUser);
                CServerLog.GetLogger().debug("\t    nBLUserCnt : {0}", cRoomInfo.nBlackListUserCnt);
                CServerLog.GetLogger().debug("\t    nGRUserCnt : {0}", cRoomInfo.nGlobalRiskUserCnt);
                CServerLog.GetLogger().debug("\t  nRealMapType : {0}", cRoomInfo.nRealMapType);
                CServerLog.GetLogger().debug("\t      nMapType : {0}", cRoomInfo.nMapType);
                CServerLog.GetLogger().debug("\t TimeToRespawn : {0}", cRoomInfo.fTimeToRespawn);
                CServerLog.GetLogger().debug("\t     eGameRule : {0}", cRoomInfo.eGameRule);
                CServerLog.GetLogger().debug("\t eWinCondition : {0}", cRoomInfo.eWinCondition);
                CServerLog.GetLogger().debug("\t      nWinGoal : {0}", cRoomInfo.nWinGoal);
                CServerLog.GetLogger().debug("\t   eWeaponType : {0}", cRoomInfo.eWeaponType);
                CServerLog.GetLogger().debug("\t eItemDropType : {0}", cRoomInfo.eItemDropType);
                CServerLog.GetLogger().debug("\t    dwGameAddr : {0}", cRoomInfo.dwGameAddr);
                CServerLog.GetLogger().debug("\t    dwGamePort : {0}", cRoomInfo.dwGamePort);
                CServerLog.GetLogger().debug("\t  nStartMember : {0}", cRoomInfo.nStartMemberCnt);
                CServerLog.GetLogger().debug("\t    nStartTime : {0}", cRoomInfo.nStartTime);
                CServerLog.GetLogger().debug("\t   szStartDate : {0}", cRoomInfo.szStartDate);
                CServerLog.GetLogger().debug("\t  szPartKeyDay : {0}", cRoomInfo.szPartKeyDay);
                CServerLog.GetLogger().debug("\t GameLogSerial : {0}", cRoomInfo.szGameLogSerial);
                CServerLog.GetLogger().debug("\t");

                for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                {
                    CServerLog.GetLogger().debug("\t ====== BL[{0}] ================================ GR[{1}] ======", i, i);
                    CServerLog.GetLogger().debug("\t     Key : {0} \t\t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].nClientKey,
                        cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey);
                    CServerLog.GetLogger().debug("\t nUserID : {0} \t\t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].nUserID,
                        cRoomInfo.m_aGlobalRiskPlayers[i].nUserID);
                    CServerLog.GetLogger().debug("\t TeamIdx : {0} \t\t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].nTeamIndex,
                        cRoomInfo.m_aGlobalRiskPlayers[i].nTeamIndex);
                    CServerLog.GetLogger().debug("\t bIsBoss : {0} \t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].bIsBoss,
                        cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss);
                    CServerLog.GetLogger().debug("\t bIsBots : {0} \t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].bIsBots,
                        cRoomInfo.m_aGlobalRiskPlayers[i].bIsBots);
                    CServerLog.GetLogger().debug("\t  bReady : {0} \t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].bReady,
                        cRoomInfo.m_aGlobalRiskPlayers[i].bReady);
                    CServerLog.GetLogger().debug("\t   bPlay : {0} \t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].bPlay,
                        cRoomInfo.m_aGlobalRiskPlayers[i].bPlay);
                    CServerLog.GetLogger().debug("\t   bLeft : {0} \t\t\t\t {1}",
                        cRoomInfo.m_aBlackListPlayers[i].bLeft,
                        cRoomInfo.m_aGlobalRiskPlayers[i].bLeft);
                }
            }

            CServerLog.GetLogger().debug("DumpRoomInfo : dump ok.");
        }
    }
}