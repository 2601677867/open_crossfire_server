//#define USE_MAX_BOT_COUNT

using System;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Room;
using Network.SharedFolder;

using static Network.Protocol.P_SZ;
using static Network.Protocol.MM_PK;
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.Manager
{
    public class CRoomMgmt
    {
        private CRoomInfo[] m_aRooms;
        public int m_nCurrentRoom;
        public SLOTINFO m_tNullSlot;

        public CRoomMgmt(short nChannelID)
        {
            m_aRooms = new CRoomInfo[MM_CHANNEL_MAX_ROOM];
            for (var i = 0; i < MM_CHANNEL_MAX_ROOM; i++)
            {
                m_aRooms[i] = new CRoomInfo();
            }

            m_tNullSlot = new SLOTINFO { nClientKey = -10000, nUserID = -1 };
        }

        public bool SetRoomTitle(short nRoomID, string szRoomTitle)
        {
            m_aRooms[nRoomID].szRoomName = szRoomTitle;
            return true;
        }

        public short SetFinishedGame(short nRoomID, bool bKeepPlayingState)
        {
            m_aRooms[nRoomID].sHostTeam = -1;
            m_aRooms[nRoomID].sHostIndex = -1;
            if (m_aRooms[nRoomID].nRoomID == -1) return -3;

            var nPlayingPlayerCnt = 0;
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000)
                {
                    nPlayingPlayerCnt++;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000)
                {
                    nPlayingPlayerCnt++;
                }
            }

            short nReturn = 0;
            
            if (nPlayingPlayerCnt != 0)
            {
                m_aRooms[nRoomID].eRoomStatus = bKeepPlayingState ? ROOMSTATUS.ROOMSTATUS_PLAYING : ROOMSTATUS.ROOMSTATUS_WAITING;
                m_aRooms[nRoomID].bStarted = false;
                m_aRooms[nRoomID].cRound = 0;
                
                for (var j = 0; j < MM_ROOM_TEAM_MAX_USER; j++)
                {
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[j].nClientKey >= 0)
                    {
                        m_aRooms[nRoomID].m_aBlackListPlayers[j].bReady = false;
                        m_aRooms[nRoomID].m_aBlackListPlayers[j].bEntering = false;
                        m_aRooms[nRoomID].m_aBlackListPlayers[j].bPlay = false;
                        m_aRooms[nRoomID].m_aBlackListPlayers[j].bHosted = false;
                        m_aRooms[nRoomID].m_aBlackListPlayers[j].bStartMember = false;
                    }
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[j].nClientKey >= 0)
                    {
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[j].bReady = false;
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[j].bEntering = false;
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[j].bPlay = false;
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[j].bHosted = false;
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[j].bStartMember = false;
                    }
                }
                
                for (var i = 0; i < SF_MAX_USER_IN_ROOM - 1; i++)
                {
                    m_aRooms[nRoomID].aBannedUserID[i] = -1;
                }
                m_aRooms[nRoomID].lstAIQuitUsers.Clear();
            }
            else
            {
                m_aRooms[nRoomID] = new CRoomInfo();
                nReturn = -1;
            }

            m_aRooms[nRoomID].nStartTime = -1;
            m_aRooms[nRoomID].szStartDate = null;
            m_aRooms[nRoomID].szGameLogSerial = null;
            m_aRooms[nRoomID].szPartKeyDay = null;
            
            var nBossClientKey = GetBossClientKey(nRoomID);
            var cBossContext = CMainServer.GetNetworkManager().GetSocketContext(nBossClientKey);
            if (cBossContext != null)
                cBossContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
            m_aRooms[nRoomID].nnModifyTime = NativeUtil.time64();
            SyncHostInfo(nRoomID);

            return nReturn;
        }

        public short ChangeReadyState(short nRoomID, int nClientKey, ref bool bReadyState)
        {
            short nReturn = -2;
            if (CServerConfig.GetServerHighProperty() != SERVERHIGHPROPERTY.CLAN_SERVER)
                if (m_aRooms[nRoomID].eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
                    nReturn = -1;

            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                {
                    if (nReturn == -1 &&
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady &&
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].bStartMember)
                    {
                        nReturn = 100;
                    }

                    if (nReturn == -2)
                    {
                        bReadyState = !m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady;
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady = bReadyState;
                        nReturn = 1;
                    }
                    return nReturn;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                {
                    if (nReturn == -1 &&
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady &&
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bStartMember)
                    {
                        nReturn = 100;
                    }

                    if (nReturn == -2)
                    {
                        bReadyState = !m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady;
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady = bReadyState;
                        nReturn = 1;
                    }
                    return nReturn;
                }
            }
            
            return nReturn;
        }

        public void RecoveryMapType(short nRoomID)
        {
            m_aRooms[nRoomID].nRealMapType = m_aRooms[nRoomID].nMapType;
        }

        public void SetRealMapType(short nRoomID, short nRealMapType)
        {
            if (m_aRooms[nRoomID].nRealMapType < 1000)
            {
                if (m_aRooms[nRoomID].nRealMapType != nRealMapType)
                {
                    nRealMapType = m_aRooms[nRoomID].nRealMapType;
                }
            }
            else if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                nRealMapType = m_aRooms[nRoomID].nClanMapType;
            }

            m_aRooms[nRoomID].nMapType = m_aRooms[nRoomID].nRealMapType;
            m_aRooms[nRoomID].nRealMapType = nRealMapType;
            m_aRooms[nRoomID].nClanMapType = nRealMapType;

            CServerLog.GetLogger().info(
                "RandomMap {0}, RealMap {1}",
                m_aRooms[nRoomID].nMapType, m_aRooms[nRoomID].nRealMapType);
        }

        public void ResetQulifyHostInfo(short nRoomID)
        {
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000)
                {
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bTempQualify = true;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000)
                {
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bTempQualify = true;
                }
            }
        }

        public bool IsAllReady(short nRoomID, ROOMSTATUS eRoomStatus)
        {
            var cRoomInfo = m_aRooms[nRoomID];
            if (CServerConfig.GetServerHighProperty() != SERVERHIGHPROPERTY.CLAN_SERVER &&
                cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
                return false;
            
            var nBLPlayersCount = 0;
            var nGRPlayersCount = 0;
            var nNotReadyPlayerCnt = 0;
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aBlackListPlayers[i].nClientKey != 10000)
                {
                    if (cRoomInfo.m_aBlackListPlayers[i].bIsBoss ||
                        cRoomInfo.m_aBlackListPlayers[i].bReady)
                    {
                        cRoomInfo.m_aBlackListPlayers[i].bStartMember = true;
                        if (!cRoomInfo.m_aBlackListPlayers[i].bIsObserver)
                            nBLPlayersCount++;
                    }
                }
                else if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == 10000)
                {
                    nBLPlayersCount++;
                }
                else
                {
                    cRoomInfo.m_aBlackListPlayers[i].bStartMember = false;
                    if (!cRoomInfo.m_aBlackListPlayers[i].bIsObserver)
                        nNotReadyPlayerCnt++;
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey != 10000)
                {
                    if (cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss ||
                        cRoomInfo.m_aGlobalRiskPlayers[i].bReady)
                    {
                        cRoomInfo.m_aGlobalRiskPlayers[i].bStartMember = true;
                        if (!cRoomInfo.m_aGlobalRiskPlayers[i].bIsObserver)
                            nGRPlayersCount++;
                    }
                }
                else if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == 10000)
                {
                    nGRPlayersCount++;
                }
                else
                {
                    cRoomInfo.m_aGlobalRiskPlayers[i].bStartMember = false;
                    if (!cRoomInfo.m_aGlobalRiskPlayers[i].bIsObserver)
                        nNotReadyPlayerCnt++;
                }
            }

            // Put modes that DO NOT require both sides here (ONE TEAM)
            if (cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_DEATHMATCH &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO3 &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO4 &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_HIDDEN2_ELIMINATION &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO5 &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO6 &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_GUESSME_MODE &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_BOSS_BATTLE &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_WEAPONMASTER_DEATHMATCH &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_KINGS_DEATHMATCH &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_SHEEP_MODE &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_GUESSME2_MODE &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_KNOCKBACK_MODE &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_HORROR_HIDE_AND_SEEK)
            {
                if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_WAVE)
                {
                    if (nBLPlayersCount + nGRPlayersCount < 6)
                        return false;
                    if (Math.Abs(nGRPlayersCount - nBLPlayersCount) >= 2)
                        return false;
                }
                if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
                    ;
                else if (nBLPlayersCount == 0 || nGRPlayersCount == 0)
                    return false;
            }
            else if (nBLPlayersCount + nGRPlayersCount < 2)
            {
                return false;
            }

            if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                
            }
            else if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_HIDDEN ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_HIDDEN2_ELIMINATION ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH_DEATH ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TD ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_LIGHT_TEAMMATCH ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_SPY ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TM ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_BIG_HEAD ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_ESCAPE_TEAMMATCH ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_WEAPONMASTER_TEAMDEATHMATCH ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING ||
                     cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_KNOCKBACK_MODE)
            { // Check balance
                if (cRoomInfo.bLeagueGameRoom) return true;
                
                if (Math.Abs(nGRPlayersCount - nBLPlayersCount) > 1)
                    return false;
            }

            cRoomInfo.eRoomStatus = eRoomStatus;
            return true;
        }

        private bool CheckItemModeType(int nRoomID, int nModeFlag)
        {
            if (nModeFlag == 2)
            {
                return m_aRooms[nRoomID].eGameRule >= ROUNDTYPE.ROUNDTYPE_TEAMMATCH && 
                       m_aRooms[nRoomID].eGameRule < ROUNDTYPE.ROUNDTYPE_MAX;
            }

            if (CServerConfig.GetServerHighProperty() == SERVERHIGHPROPERTY.CLAN_SERVER)
            {
                if ((nModeFlag & 0x80) != 0)
                    return true;
            }

            switch ( m_aRooms[nRoomID].eGameRule )
            {
                case ROUNDTYPE.ROUNDTYPE_TEAMMATCH:
                    return (nModeFlag & 8) != 0;
                case ROUNDTYPE.ROUNDTYPE_TEAMDEATHMATCH:
                case ROUNDTYPE.ROUNDTYPE_WAVE:
                    return (nModeFlag & 0x10) != 0;
                case ROUNDTYPE.ROUNDTYPE_HIDDEN:
                    return (nModeFlag & 0x40) != 0;
                case ROUNDTYPE.ROUNDTYPE_DEATHMATCH:
                    return (nModeFlag & 0x20) != 0;
                case ROUNDTYPE.ROUNDTYPE_AIMOD:
                case ROUNDTYPE.ROUNDTYPE_AIMOD2:
                case ROUNDTYPE.ROUNDTYPE_AIMOD3:
                    return (nModeFlag & 0x100) != 0;
                case ROUNDTYPE.ROUNDTYPE_NANO3:
                case ROUNDTYPE.ROUNDTYPE_NANO4:
                    return (nModeFlag & 0x2000) != 0;
                case ROUNDTYPE.ROUNDTYPE_HIDDEN2_ELIMINATION:
                case ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION:
                    return (nModeFlag & 0x200) != 0;
            }
            
            return false;
        }

        public short EnterRoom(short nRoomID,
            string szRoomPassword, int nClientKey, long nUSN,
            int nAutoMoveKey, bool bLeagueGame, uint dwLeagueIndex, uint dwTeamIndex)
        {
            var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
            if (cContext == null) return -100;

            var cRoomInfo = m_aRooms[nRoomID];
            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_WAVE)
            { 
                // todo: wave init...
            }

            if (cRoomInfo.nRoomID == -1 || cRoomInfo.nRoomID == -3)
            {
                return -2;
            }

            if (cRoomInfo.nRoomObserverMaxUser + cRoomInfo.nRoomMaxUser <= cRoomInfo.nRoomUser)
            {
                return -2;
            }

            if (!cRoomInfo.bIsOpen && cRoomInfo.szRoomPassword != szRoomPassword)
            {
                return -4;
            }

            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING &&
                cRoomInfo.nRoomUser == 0)
            {
                return -5;
            }
            
            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING &&
                !cRoomInfo.bIsPlayingEnter)
            {
                return -6;
            }

            if (cRoomInfo.bRoomNoEnter)
            {
                return -7;
            }

            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
            {
                if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD &&
                    IsAIQuitUser(nRoomID, nUSN))
                    return -15;

                var cIntrusionCoin = (CFuncItem) cContext.cInven.GetItemByCode(ITEM_TYPE.IT_FUNC, 
                    CAIMode.GetInstance().GetIntrusionCoinItemCode());

                if (cIntrusionCoin == null || cIntrusionCoin.GetGauge() == 0)
                {
                    var nAICheckRet = CAIMode.GetInstance().CheckIntrusion(
                        cRoomInfo.eGameRule, cRoomInfo.eWinCondition,
                        cRoomInfo.cRound, cRoomInfo.nMapType);
                    if (nAICheckRet < 0)
                    {
                        return nAICheckRet;
                    }
                }
            }

            cContext.tStatInfo.eRoomLocation = ROOMLOCATION.RL_ROOM;
            cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
            
            if (bLeagueGame && !cRoomInfo.bLeagueGameRoom)
            {
                cContext.tStatInfo.eRoomLocation = ROOMLOCATION.RL_NONE;
                cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
                return -11;
            }
            
            if (!bLeagueGame && cRoomInfo.bLeagueGameRoom)
            {
                cContext.tStatInfo.eRoomLocation = ROOMLOCATION.RL_NONE;
                cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
                return -11;
            }

            if (bLeagueGame && cRoomInfo.bLeagueStarting)
            {
                cContext.tStatInfo.eRoomLocation = ROOMLOCATION.RL_NONE;
                cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
                return -12;
            }

            var nGRPlayerCnt = 0;
            var nGRObserverCnt = 0;
            var nBLPlayerCnt = 0;
            var nBLObserverCnt = 0;
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey > -1)
                {
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsObserver)
                        ++nGRObserverCnt;
                    else
                        ++nGRPlayerCnt;
                }

                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey > -1)
                {
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsObserver)
                        ++nBLObserverCnt;
                    else
                        ++nBLPlayerCnt;
                }
            }

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                cRoomInfo.m_dwTeamEffectCount += cContext.cInven.GetTeamEffectCount((int) cRoomInfo.eGameRule);
            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                cRoomInfo.nChangeTeamEffectCount = (byte) cRoomInfo.m_dwTeamEffectCount;
            else
                cRoomInfo.nChangeTeamEffectCount += (byte) cContext.cInven.GetTeamEffectCount((int) ROUNDTYPE.ROUNDTYPE_AIMOD);

            var bJoinBlackList = false;
            
            if (cRoomInfo.nBlackListUserCnt <= cRoomInfo.nGlobalRiskUserCnt &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD2 &&
                cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD3)
                bJoinBlackList = true;
            
            var nSlotIndex = -1;
            var iTeamIndex = 2;

            if (bJoinBlackList)
            {
                for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                {
                    if (cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0) continue;
                    if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
                    {
                        if (!cRoomInfo.m_aBlackListPlayers[i].bLeft)
                            continue;
                    }

                    cRoomInfo.m_aBlackListPlayers[i].nClientKey = nClientKey;
                    cRoomInfo.m_aBlackListPlayers[i].nUserID = nUSN;
                    cRoomInfo.m_aBlackListPlayers[i].bIsBoss = false;
                    cRoomInfo.m_aBlackListPlayers[i].bIsBots = false;
                    
                    if (nBLPlayerCnt >= cRoomInfo.nRoomMaxUser / 2 &&
                        cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD &&
                        cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD2 &&
                        cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD3)
                    {
                        cRoomInfo.m_aBlackListPlayers[i].bIsObserver = true;
                    }
                    else
                    {
                        cRoomInfo.m_aBlackListPlayers[i].bIsObserver = false;
                        if (cContext.tStatInfo.nUserID != -1)
                            cRoomInfo.m_dwVVIPUserCount += (uint) (cContext.cInven.HaveVVIPItem() ? 1 : 0);
                    }

                    cRoomInfo.m_aBlackListPlayers[i].is_globalroom_enter_ = false;
                    cRoomInfo.m_aBlackListPlayers[i].nTeamIndex = TEAM_INDEX_BLACK_LIST;
                    cRoomInfo.m_aBlackListPlayers[i].bReady = false;
                    cRoomInfo.m_aBlackListPlayers[i].bPlay = false;
                    if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
                        cRoomInfo.m_aBlackListPlayers[i].bLeft = false;
                    cRoomInfo.m_aBlackListPlayers[i].bStartMember = false;
                    cRoomInfo.m_aBlackListPlayers[i].bTempQualify = true;
#if USE_CFVIP_SYSTEM
                    cRoomInfo.m_aBlackListPlayers[i].bSpecialUser = cContext.tStatInfo.bSpecialUser;
                    cRoomInfo.m_aBlackListPlayers[i].cSpecialUserLevel = cContext.tStatInfo.byVIPLevel;
                    cRoomInfo.m_aBlackListPlayers[i].bGreenCommunityUser = cContext.tStatInfo.bGreenCommunityUser;
#endif
                    cRoomInfo.m_aBlackListPlayers[i].nNameCardIndex1 = cContext.tStatInfo.m_nNameCardIndex1;
                    cRoomInfo.m_aBlackListPlayers[i].nNameCardIndex2 = cContext.tStatInfo.m_nNameCardIndex2;
                    cRoomInfo.m_aBlackListPlayers[i].stMainBadgeInfo = cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo;
                    cRoomInfo.m_aBlackListPlayers[i].nColorCallNameIndex = (byte) cContext.tStatInfo.m_eNameColor;
                    cRoomInfo.m_aBlackListPlayers[i].dwVVIPItemCount = cContext.cInven.GetVVIPItemCount();
                    CVVIPItem.CopyToStruct(cContext.cInven.GetVVIPItemList(), 
                        ref cRoomInfo.m_aBlackListPlayers[i].arrVVIPItemInfoIndex);
                    cContext.tStatInfo.tAchieve.GetAchieveEffectValue(
                        ref cRoomInfo.m_aBlackListPlayers[i].nAchieveCallNameEffectValue,
                        ref cRoomInfo.m_aBlackListPlayers[i].nAchieveNameCardEffectValue);
                    cRoomInfo.m_aBlackListPlayers[i].achieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];

                    cRoomInfo.nBlackListUserCnt++;
                    cRoomInfo.nRoomUser++;
                    iTeamIndex = TEAM_INDEX_BLACK_LIST;
                    nSlotIndex = i;
                    break;
                }
            }
            else
            {
                for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                {
                    if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0) continue;
                    if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
                    {
                        if (!cRoomInfo.m_aGlobalRiskPlayers[i].bLeft)
                            continue;
                    }

                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey = nClientKey;
                    cRoomInfo.m_aGlobalRiskPlayers[i].nUserID = nUSN;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss = false;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bIsBots = false;
                    
                    if (nGRPlayerCnt >= cRoomInfo.nRoomMaxUser / 2 &&
                        cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD &&
                        cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD2 &&
                        cRoomInfo.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD3)
                    {
                        cRoomInfo.m_aGlobalRiskPlayers[i].bIsObserver = true;
                    }
                    else
                    {
                        cRoomInfo.m_aGlobalRiskPlayers[i].bIsObserver = false;
                        if (cContext.tStatInfo.nUserID != -1)
                            cRoomInfo.m_dwVVIPUserCount += (uint) (cContext.cInven.HaveVVIPItem() ? 1 : 0);
                    }

                    cRoomInfo.m_aGlobalRiskPlayers[i].is_globalroom_enter_ = false;
                    cRoomInfo.m_aGlobalRiskPlayers[i].nTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bReady = false;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bPlay = false;
                    if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
                        cRoomInfo.m_aGlobalRiskPlayers[i].bLeft = false;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bStartMember = false;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bTempQualify = true;
#if USE_CFVIP_SYSTEM
                    cRoomInfo.m_aGlobalRiskPlayers[i].bSpecialUser = cContext.tStatInfo.bSpecialUser;
                    cRoomInfo.m_aGlobalRiskPlayers[i].cSpecialUserLevel = cContext.tStatInfo.byVIPLevel;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bGreenCommunityUser = cContext.tStatInfo.bGreenCommunityUser;
#endif
                    cRoomInfo.m_aGlobalRiskPlayers[i].nNameCardIndex1 = cContext.tStatInfo.m_nNameCardIndex1;
                    cRoomInfo.m_aGlobalRiskPlayers[i].nNameCardIndex2 = cContext.tStatInfo.m_nNameCardIndex2;
                    cRoomInfo.m_aGlobalRiskPlayers[i].stMainBadgeInfo = cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo;
                    cRoomInfo.m_aGlobalRiskPlayers[i].nColorCallNameIndex = (byte) cContext.tStatInfo.m_eNameColor;
                    cRoomInfo.m_aGlobalRiskPlayers[i].dwVVIPItemCount = cContext.cInven.GetVVIPItemCount();
                    CVVIPItem.CopyToStruct(cContext.cInven.GetVVIPItemList(), 
                        ref cRoomInfo.m_aGlobalRiskPlayers[i].arrVVIPItemInfoIndex);
                    cContext.tStatInfo.tAchieve.GetAchieveEffectValue(
                        ref cRoomInfo.m_aGlobalRiskPlayers[i].nAchieveCallNameEffectValue,
                        ref cRoomInfo.m_aGlobalRiskPlayers[i].nAchieveNameCardEffectValue);
                    cRoomInfo.m_aGlobalRiskPlayers[i].achieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];

                    cRoomInfo.nGlobalRiskUserCnt++;
                    cRoomInfo.nRoomUser++;
                    iTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                    nSlotIndex = i;
                    break;
                }
            }

            if (nSlotIndex != -1)
            {
                if (iTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    CServerLog.GetLogger().info(
                        "[CRoomMgmt::EnterRoom] ROOM : {0}, Key : {1}, usn : {2}, TEAM_INDEX_GLOBAL_RISK {3}!!!",
                        nRoomID, nClientKey, nUSN, nSlotIndex);
                }
                else if (iTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    CServerLog.GetLogger().info(
                        "[CRoomMgmt::EnterRoom] ROOM : {0}, Key : {1}, usn : {2}, TEAM_INDEX_BLACK_LIST {3}!!!",
                        nRoomID, nClientKey, nUSN, nSlotIndex);
                }
            }

            return cRoomInfo.nRoomUser;
        }
        
        // 1.0 quick join (original search 0x4d1300).  The request bounds are checked
        // first and an out-of-range request fails like any other miss; then every room
        // of the channel is tried in slot order and the first one the joiner can really
        // enter wins, so the join itself runs through the same EnterRoom the room list
        // uses and a room that refuses keeps the search going.  A quick join never
        // picks a locked, password-protected or league room.
        public short QuickJoin(int nClientKey, long lUSN, ref PROTO_QUICKJOIN tProtoQuickJoin)
        {
            var nUserCount = (sbyte) tProtoQuickJoin.nUserCount;

            if ((int) tProtoQuickJoin.eRoundType >= 0x10 ||
                tProtoQuickJoin.bwWeaponType >= 0x40 ||
                tProtoQuickJoin.bwRoomStatus >= 8 ||
                nUserCount >= 0x10 ||
                tProtoQuickJoin.iAILevel > 8)
            {
#if DEBUG
                CServerLog.GetLogger().packet(
                    "[QUICKJOIN] request out of range = {0}/{1}/{2}/{3}/{4}",
                    (int) tProtoQuickJoin.eRoundType, tProtoQuickJoin.bwWeaponType,
                    tProtoQuickJoin.bwRoomStatus, nUserCount, tProtoQuickJoin.iAILevel);
#endif
                return -1;
            }

            for (short nRoomID = 0; nRoomID < MM_CHANNEL_MAX_ROOM; nRoomID++)
            {
                var cRoomInfo = m_aRooms[nRoomID];

                if (cRoomInfo.nRoomID == -1 || cRoomInfo.nRoomID == -3) continue;
                if (!cRoomInfo.bIsOpen) continue;
                if (cRoomInfo.nRoomMaxUser + cRoomInfo.nRoomObserverMaxUser <= cRoomInfo.nRoomUser) continue;
                if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING &&
                    !cRoomInfo.bIsPlayingEnter) continue;
                if (!string.IsNullOrEmpty(cRoomInfo.szRoomPassword)) continue;
                if (cRoomInfo.bLeagueGameRoom) continue;
                if ((int) cRoomInfo.eGameRule != (int) tProtoQuickJoin.eRoundType) continue;
                if (((1 << cRoomInfo.eWeaponType) & tProtoQuickJoin.bwWeaponType) == 0) continue;
                if (tProtoQuickJoin.iMap != -1 && tProtoQuickJoin.iMap != cRoomInfo.nMapType) continue;
                if (((1 << (int) cRoomInfo.eRoomStatus) & tProtoQuickJoin.bwRoomStatus) == 0) continue;
                if (nUserCount > cRoomInfo.nRoomUser) continue;
                if ((tProtoQuickJoin.bEliteMode != 0) != cRoomInfo.bEliteMode) continue;

                // AIMOD rooms are matched on the AI level the room plays at, which the
                // original keeps in the win condition field.
                if ((int) tProtoQuickJoin.eRoundType == (int) ROUNDTYPE.ROUNDTYPE_AIMOD &&
                    ((1 << ((int) cRoomInfo.eWinCondition - 5)) & tProtoQuickJoin.iAILevel) == 0) continue;

                if (AmIBanned(nRoomID, lUSN)) continue;

                if (EnterRoom(nRoomID, "", nClientKey, lUSN, 0, false, 0, 0) >= 0)
                    return nRoomID;
            }

            return -1;
        }
        
        public void CopyUserStatInfo(short nRoomID,
            int nStartTime, string szStartDate, bool bJoinGame, string szTeam, int nClientKey)
        {
            if (nRoomID < 0 || nRoomID > MM_CHANNEL_MAX_ROOM) return;

            var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
            if (cContext == null) return;
            if (cContext.tStatInfo.nUserID == -1) return;

            var nMinStartTime = NativeUtil.GetTickCount();
            int index = -1;
            for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
            {
                if (m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[i].nUserID == -1)
                {
                    index = i;
                    break;
                }

                if (m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[i].bLeft)
                {
                    if (m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[i].nStartTime < nMinStartTime)
                    {
                        nMinStartTime = m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[i].nStartTime;
                        index = i;
                    }
                }
            }

            if (index == -1)
            {
                CServerLog.GetLogger().error("fail to CopyUserStatInfo!!!");
                return;
            }
            
            // copy weapon buy list (elite mode)
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aWeaponBuyListItemGauge = new int[MAX_WEAPONBUYLIST_SIZE];
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aWeaponBuyListItemCategory = new WEAPON_CATEGORY[MAX_WEAPONBUYLIST_SIZE];
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tProtoWeaponBuyList =
                cContext.tStatInfo.tProtoWeaponBuyList;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nWeaponBuyListMainWeaponCnt = 0;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nWeaponBuyListSubWeaponCnt = 0;
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_WEAPON); i++)
            {
                var cWeaponItem = (CWeaponItem) cContext.cInven.GetItem(ITEM_TYPE.IT_WEAPON, i);
                for (var j = 0; j < MAX_WEAPONBUYLIST_SIZE; j++)
                {
                    if (m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tProtoWeaponBuyList.aWeaponInvenSrl[j] ==
                        cWeaponItem.GetInvenSRL())
                    {
                        m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aWeaponBuyListItemGauge[j] =
                            cWeaponItem.GetGauge();
                        if (cWeaponItem.GetInfo().nItemCategory1 == (int)WEAPON_CATEGORY.WC_MAIN)
                        {
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nWeaponBuyListMainWeaponCnt++;
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aWeaponBuyListItemCategory[j] =
                                WEAPON_CATEGORY.WC_MAIN;
                        }
                        else if (cWeaponItem.GetInfo().nItemCategory1 == (int)WEAPON_CATEGORY.WC_SUB)
                        {
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nWeaponBuyListSubWeaponCnt++;
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aWeaponBuyListItemCategory[j] =
                                WEAPON_CATEGORY.WC_SUB;
                        }
                    }
                }
            }
            
            // copy sack weapon info
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo = new stUserStatWeaponInfo[MAX_SACK_PER_USER, 2];
            for (var i = 0; i < MAX_SACK_PER_USER; i++)
            {
                m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 0].nnInvenSRL = -1;
                m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 1].nnInvenSRL = -1;
            }

            for (var i = 0; i < cContext.cInven.GetSackCount(); i++)
            {
                var cSack = cContext.cInven.GetSack(i);
                if (cSack == null || !cSack.IsEnabled()) continue;
                
                var cMainWeapon = cSack.GetWeaponItem(WEAPON_CATEGORY.WC_MAIN, 0);
                var cSubWeapon = cSack.GetWeaponItem(WEAPON_CATEGORY.WC_SUB, 0);

                if (cMainWeapon != null)
                {
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 0].nnInvenSRL =
                        cMainWeapon.GetInvenSRL();
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 0].szItemCode =
                        cMainWeapon.GetItemCode();
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 0].nGauge =
                        cMainWeapon.GetGauge();
                }
                
                if (cSubWeapon != null)
                {
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 1].nnInvenSRL =
                        cSubWeapon.GetInvenSRL();
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 1].szItemCode =
                        cSubWeapon.GetItemCode();
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tWeaponInfo[i, 1].nGauge =
                        cSubWeapon.GetGauge();
                }
            }

            // calculate items ep and gp boost
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost = 0;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nGPBoost = 0;

            // character dress functional item boost (gp/ep)
            var cMainCharacter = cContext.cInven.GetMainCharacter();
            if (cMainCharacter != null)
            {
                for (var i = 0; i < MAX_DRESS_PART; i++)
                for (var j = 0; j < MAX_DRESS_LAYER; j++)
                {
                    var cDressItem = cMainCharacter.GetDressItem(i, j);
                    if (cDressItem == null) continue;

                    var nModeFlag = cDressItem.GetModeFlag();
                    var nPropertyVal = cDressItem.GetPropertyVal();
                    var nExtraVal = cDressItem.GetExtraVal();

                    if (nPropertyVal == IP_GP_UP)
                    {
                        if (CheckItemModeType(nRoomID, nModeFlag))
                        {
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nGPBoost += nExtraVal;
                            CServerLog.GetLogger().trace(
                                "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0}, character functional item: {1}, IP_GP_UP: {2}",
                                cContext.tStatInfo.nUserID, cDressItem.GetItemCode(), nExtraVal);
                        }
                        else
                        {
                            CServerLog.GetLogger().trace(
                                "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0} character functional item: {1} | " +
                                "IP_GP_UP not in effect place: {2}, gamerule: {3}, isclanserver: {4}",
                                cContext.tStatInfo.nUserID, cDressItem.GetItemCode(),
                                nModeFlag, m_aRooms[nRoomID].eGameRule, CServerConfig.GetServerHighProperty());
                        }
                    }
                    else if (nPropertyVal == IP_EP_UP)
                    {
                        if (CheckItemModeType(nRoomID, nModeFlag))
                        {
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += nExtraVal;
                            CServerLog.GetLogger().trace(
                                "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0}, character functional item: {1}, IP_EP_UP: {2}",
                                cContext.tStatInfo.nUserID, cDressItem.GetItemCode(), nExtraVal);
                        }
                        else
                        {
                            CServerLog.GetLogger().trace(
                                "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0} character functional item: {1} | " +
                                "IP_EP_UP not in effect place: {2}, gamerule: {3}, isclanserver: {4}",
                                cContext.tStatInfo.nUserID, cDressItem.GetItemCode(),
                                nModeFlag, m_aRooms[nRoomID].eGameRule, CServerConfig.GetServerHighProperty());
                        }
                    }
                }
            }
            else
            {
                CServerLog.GetLogger().info(
                    "[CBaseRoomMgmt::CopyUserStatInfo] Function Failed!!! 메인 캐릭터가 없음 1");
            }
            
            // dress set
            if (cMainCharacter != null)
            {
                var aSetDressID = new int[MAX_DRESS_PART, MAX_DRESS_LAYER];
                var aEffCount = new int[MAX_DRESS_PART, MAX_DRESS_LAYER];
                
                for (var i = 0; i < MAX_DRESS_PART; i++)
                for (var j = 0; j < MAX_DRESS_LAYER; j++)
                {
                    var cDressItem = (CDressItem) cMainCharacter.GetDressItem(i, j);
                    if (cDressItem == null) continue;

                    var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(cDressItem.GetItemCode());
                    if (cItemInfo == null)
                    {
                        CServerLog.GetLogger().info("[CBaseRoomMgmt::CopyUserStatInfo] SetEffect Failed!!! Not existed Item");
                        continue;
                    }

                    if (cItemInfo.bySetDressId != 0)
                    {
                        for (var ii = 0; ii < MAX_DRESS_PART; ii++)
                        for (var jj = 0; jj < MAX_DRESS_LAYER; jj++)
                        {
                            if (aSetDressID[ii, jj] == 0)
                            {
                                aSetDressID[ii, jj] = cItemInfo.bySetDressId;
                                aEffCount[ii, jj]++;
                                break;
                            }
                            
                            if (aSetDressID[ii, jj] == cItemInfo.bySetDressId)
                            {
                                aEffCount[ii, jj]++;
                                break;
                            }
                        }
                    }
                }

                for (var i = 0; i < MAX_DRESS_PART; i++)
                for (var j = 0; j < MAX_DRESS_LAYER; j++)
                {
                    for (var k = 0; k < MAX_SET_EFFECT_LIST; k++)
                    {
                        if (aSetDressID[i, j] == CMainServer.m_aSetEffectList[k].nSetDressID &&
                            aEffCount[i, j] == CMainServer.m_aSetEffectList[k].nEffCount)
                        {
                            if (CMainServer.m_aSetEffectList[k].nEffType == 1)
                            {
                                m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost +=
                                    CMainServer.m_aSetEffectList[k].nEffValue;
                            }
                        }
                    }
                }
            }
            
            // gp / ep up item
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                if (cFuncItem == null) continue;

                if (cFuncItem.GetItemCode() == "I0005")
                {
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += 50;
                }
                else if (cFuncItem.GetItemCode() == "I0006")
                {
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nGPBoost += 100;
                }
            }
            
            // US Special
#if COUNTRY_US
            if (cMainCharacter != null)
            {
                switch (cMainCharacter.GetItemIndex())
                {
                    case 0:
                    {
                        var cDressItem = cMainCharacter.GetDressItem(0, 0);
                        if (cDressItem != null && cDressItem.GetItemIndex() == 334)
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += 100;
                        break;
                    }
                    case 1:
                    {
                        var cDressItem = cMainCharacter.GetDressItem(0, 0);
                        if (cDressItem != null && cDressItem.GetItemIndex() == 52)
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += 10;
                        break;
                    }
                    case 2:
                    {
                        var cDressItem = cMainCharacter.GetDressItem(2, 0);
                        if (cDressItem != null && cDressItem.GetItemIndex() == 46)
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += 10;
                        break;
                    }
                    case 3:
                    {
                        var cDressItem = cMainCharacter.GetDressItem(0, 0);
                        if (cDressItem != null && cDressItem.GetItemIndex() == 47)
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += 10;
                        break;
                    }
                    case 4:
                    {
                        var cDressItem = cMainCharacter.GetDressItem(0, 0);
                        if (cDressItem != null && cDressItem.GetItemIndex() == 268)
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += 10;
                        break;
                    }
                    case 5:
                    {
                        var cDressItem = cMainCharacter.GetDressItem(0, 0);
                        if (cDressItem != null && cDressItem.GetItemIndex() == 270)
                            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += 10;
                        break;
                    }
                }
            }
            else
            {
                CServerLog.GetLogger().info(
                    "[CBaseRoomMgmt::CopyUserStatInfo] Function Failed!!! 메인 캐릭터가 없음 2");
            }
#endif

            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].bJoinGame = bJoinGame;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].szTeam = szTeam;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nClientKey = nClientKey;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nUserID = cContext.tStatInfo.nUserID;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nStartTime = nStartTime;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].szStartDate = szStartDate;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nChannelID = cContext.tStatInfo.nChannelID;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nRoomID = nRoomID;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nMapType = m_aRooms[nRoomID].nRealMapType;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].eWinCondition = m_aRooms[nRoomID].eWinCondition;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nWinGoal = m_aRooms[nRoomID].nWinGoal;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].szDefaultCharItemId = cContext.tStatInfo.szDefaultCharId;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nGamePoint = (uint) cContext.tStatInfo.nGamePoint;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEP = cContext.tStatInfo.nExp;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nRP = cContext.tStatInfo.nCash;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nRankingLevel = cContext.tStatInfo.nLevel;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].szLastPlayDate = cContext.tStatInfo.szLastPlayDate;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].bClanUser = cContext.tStatInfo.byClanMember == 1;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].szMyIP = cContext.IPAddress.ToString();
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].szPCBID = cContext.tStatInfo.szPCBID;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].szClanID = cContext.tStatInfo.szClanID;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].tClanInfo = cContext.tStatInfo.tClanInfo;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].bIsObserver = false;
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                {
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].bIsObserver =
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsObserver;
                    break;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                {
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].bIsObserver =
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsObserver;
                    break;
                }
            }
            
            //m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aItemInEffectInvenSRL = new long[P_SZ.MAX_FUNC_ITEM];
            //m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aItemInEffectGauge = new int[P_SZ.MAX_FUNC_ITEM];
            //m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aItemInEffectItemIndex = new int[P_SZ.MAX_FUNC_ITEM];
            
            // copy using func item
            var nFuncItemCnt = 0;
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i ++)
            {
                var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                if (cFuncItem == null) continue;
                if (cFuncItem.GetPropertyVal() == IP_SPRAY) continue;
                if (!CheckItemModeType(nRoomID, cFuncItem.GetModeFlag())) continue;
                if (!cFuncItem.GetUseOn()) continue;
                
                var nModeFlag = cFuncItem.GetModeFlag();
                var nPropertyVal = cFuncItem.GetPropertyVal();
                var nExtraVal = cFuncItem.GetExtraVal();

                if (nPropertyVal == IP_GP_UP)
                {
                    if (CheckItemModeType(nRoomID, nModeFlag))
                    {
                        m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nGPBoost += nExtraVal;
                        CServerLog.GetLogger().trace(
                            "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0}, character functional item: {1}, IP_GP_UP: {2}",
                            cContext.tStatInfo.nUserID, cFuncItem.GetItemCode(), nExtraVal);
                    }
                    else
                    {
                        CServerLog.GetLogger().trace(
                            "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0} character functional item: {1} | " +
                            "IP_GP_UP not in effect place: {2}, gamerule: {3}, isclanserver: {4}",
                            cContext.tStatInfo.nUserID, cFuncItem.GetItemCode(),
                            nModeFlag, m_aRooms[nRoomID].eGameRule, CServerConfig.GetServerHighProperty());
                    }
                }
                else if (nPropertyVal == IP_EP_UP)
                {
                    if (CheckItemModeType(nRoomID, nModeFlag))
                    {
                        m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nEPBoost += nExtraVal;
                        CServerLog.GetLogger().trace(
                            "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0}, character functional item: {1}, IP_EP_UP: {2}",
                            cContext.tStatInfo.nUserID, cFuncItem.GetItemCode(), nExtraVal);
                    }
                    else
                    {
                        CServerLog.GetLogger().trace(
                            "[CBaseRoomMgmt::CopyUserStatInfo] USN: {0} character functional item: {1} | " +
                            "IP_EP_UP not in effect place: {2}, gamerule: {3}, isclanserver: {4}",
                            cContext.tStatInfo.nUserID, cFuncItem.GetItemCode(),
                            nModeFlag, m_aRooms[nRoomID].eGameRule, CServerConfig.GetServerHighProperty());
                    }
                }

                if (cFuncItem.GetGauge() != MAX_ITEM_GAUGE)
                {
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aItemInEffectInvenSRL[nFuncItemCnt] =
                        cFuncItem.GetInvenSRL();
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aItemInEffectGauge[nFuncItemCnt] =
                        cFuncItem.GetGauge();
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].aItemInEffectItemIndex[nFuncItemCnt] =
                        cFuncItem.GetIndex();
                    nFuncItemCnt++;

                    if (nFuncItemCnt == MAX_FUNC_ITEM)
                        break;
                }
            }

            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].nFunctionItemCount = nFuncItemCnt;
            m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[index].bLeagueGameRoom = m_aRooms[nRoomID].bLeagueGameRoom;
        }
        
        public short SetStartGame(short nRoomID, string szStartDate, int nStartSeq)
        {
            // check if already started
            if (!string.IsNullOrEmpty(m_aRooms[nRoomID].szGameLogSerial)) 
                return -1;

            m_aRooms[nRoomID].nnCreateTime = NativeUtil.time64();
            m_aRooms[nRoomID].nStartTime = NativeUtil.GetTimestamp();
            m_aRooms[nRoomID].szStartDate = szStartDate;
            m_aRooms[nRoomID].szPartKeyDay = szStartDate.Substring(6, 2);
            m_aRooms[nRoomID].szGameLogSerial = szStartDate.Substring(6) + nStartSeq.ToString("00000");
            m_aRooms[nRoomID].nStartTeamClanIndex[0] = m_aRooms[nRoomID].nTeamClanIndex[0];
            m_aRooms[nRoomID].nStartTeamClanIndex[1] = m_aRooms[nRoomID].nTeamClanIndex[1];
            m_aRooms[nRoomID].szStartTeamClanID[0] = m_aRooms[nRoomID].szTeamClanID[0];
            m_aRooms[nRoomID].szStartTeamClanID[1] = m_aRooms[nRoomID].szTeamClanID[1];
            m_aRooms[nRoomID].eRoomStatus = ROOMSTATUS.ROOMSTATUS_PLAYING;
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUND_TYPE_ESCAPE ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2 ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD3)
            {
                m_aRooms[nRoomID].cRound = 1;
            }

            short nStartMemberCnt = 0;
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bStartMember)
                {
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bPlay = true;
                    nStartMemberCnt++;
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].szStartDate = szStartDate;
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nStartTime = m_aRooms[nRoomID].nStartTime; 
                    CopyUserStatInfo(
                        nRoomID,
                        m_aRooms[nRoomID].nStartTime,
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].szStartDate,
                        false,
                        "B",
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey);
                }
                else if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == 10000)
                {
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bPlay = true;
                    nStartMemberCnt++;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bStartMember)
                {
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bPlay = true;
                    nStartMemberCnt++;
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].szStartDate = szStartDate;
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nStartTime = m_aRooms[nRoomID].nStartTime;
                    CopyUserStatInfo(
                        nRoomID,
                        m_aRooms[nRoomID].nStartTime,
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].szStartDate,
                        false,
                        "G",
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey);
                }
                else if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == 10000)
                {
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bPlay = true;
                    nStartMemberCnt++;
                }
                
                m_aRooms[nRoomID].m_aBlackListPlayers[i].bLeft = true;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bLeft = true;
            }

            m_aRooms[nRoomID].nStartMemberCnt = nStartMemberCnt;
            return 1;
        }

        public bool SetPlay(short nRoomID, int nClientKey, bool bPlay, bool bMakeStartDate,
            out int nStartTime, out string szStartDate)
        {
            nStartTime = 0;
            szStartDate = null;
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                {
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bPlay = bPlay;

                    if (bMakeStartDate)
                    {
                        CTimeMaker.GetInstance().MakeTime(out m_aRooms[nRoomID].m_aBlackListPlayers[i].szStartDate);
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].nStartTime = NativeUtil.GetTimestamp();

                        nStartTime = m_aRooms[nRoomID].m_aBlackListPlayers[i].nStartTime;
                        szStartDate = m_aRooms[nRoomID].m_aBlackListPlayers[i].szStartDate;
                    }

                    return true;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                {
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bPlay = bPlay;
                    
                    if (bMakeStartDate)
                    {
                        CTimeMaker.GetInstance().MakeTime(out m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].szStartDate);
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nStartTime = NativeUtil.GetTimestamp();

                        nStartTime = m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nStartTime;
                        szStartDate = m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].szStartDate;
                    }
                    
                    return true;
                }
            }

            return false;
        }

        public bool SetForceReadyPlay(short nRoomID, int nClientKey, bool bReady)
        {
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                {
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady = bReady;
                    return true;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                {
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady = bReady;
                    return true;
                }
            }

            return false;
        }
        
        public bool IsAIQuitUser(short nRoomID, long lUSN)
        {
            return m_aRooms[nRoomID].lstAIQuitUsers.Contains(lUSN);
        }
        
        public int AddBanUser(short nRoomID, long lUSN)
        {
            if (nRoomID >= 0 && nRoomID < MM_CHANNEL_MAX_ROOM)
            {
                for (var i = 0; i < SF_MAX_USER_IN_ROOM - 1; i++)
                {
                    if (m_aRooms[nRoomID].aBannedUserID[i] == -1)
                    {
                        m_aRooms[nRoomID].aBannedUserID[i] = lUSN;
                        CServerLog.GetLogger().info(
                            "[CBaseRoomMgmt::AddBanUser] SUCCESS - ROOM ID: {0} USN: {1} / Room departed",
                            nRoomID, lUSN);
                        return 0;
                    }
                }
            }
            
            CServerLog.GetLogger().info(
                "[CBaseRoomMgmt::AddBanUser] FAIL - ROOM ID: {0} USN: {1} / Room departed",
                nRoomID, lUSN);
            return -1;
        }

        public bool AmIBanned(short nRoomID, long lUSN)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return false;

            for (var i = 0; i < SF_MAX_USER_IN_ROOM - 1; i++)
            {
                if (m_aRooms[nRoomID].aBannedUserID[i] == lUSN)
                    return true;
            }
            return false;
        }

        public short ChangeSetting(short nRoomID,
            ref PROTO_MM_ROOMSETTING_CHANGE tRoomSettingChange)
        {
            if (tRoomSettingChange.eChangeFlag.HasFlag(ROOMSETTINGCHANGEFLAG.ROOMSETTINGCHANGEFLAG_ROUND))
            {
                m_aRooms[nRoomID].cRound = tRoomSettingChange.cRound;
                return 1;
            }
            
            if (tRoomSettingChange.nRoomMaxUser > SF_MAX_USER_IN_ROOM ||
                tRoomSettingChange.nRoomObserverMaxUser > 14)
            {
                CServerLog.GetLogger().error(
                    "ChangeSetting {0} {1}", 
                    tRoomSettingChange.nRoomMaxUser,
                    tRoomSettingChange.nRoomObserverMaxUser);
                return -1;
            }

            if (m_aRooms[nRoomID].bLeagueGameRoom)
            {
                return -1;
            }
            
            // check valid...
            if (!CMapManager.CheckValidate(tRoomSettingChange.nMapType, tRoomSettingChange.eGameRule, tRoomSettingChange.eWeaponType) ||
                !CModeManager.CheckValidate(tRoomSettingChange.eGameRule, tRoomSettingChange.nMapType,
                    tRoomSettingChange.eWinCondition, tRoomSettingChange.nWinGoal, tRoomSettingChange.fTimeToRespawn, 
                    tRoomSettingChange.bIsPlayingEnter, 
                    tRoomSettingChange.bIsFreeCamera, tRoomSettingChange.bAutoSwap))
            {
                return -3;
            }
            
            if (tRoomSettingChange.eGameRule <= ROUNDTYPE.ROUNDTYPE_NONE || 
                tRoomSettingChange.eGameRule >= ROUNDTYPE.ROUNDTYPE_MAX)
            {
                return -5;
            }

            if ((tRoomSettingChange.eWeaponType & 128) == 0 &&
                tRoomSettingChange.eWeaponType >= 7 &&
                (tRoomSettingChange.eItemDropType & 128) == 0 &&
                tRoomSettingChange.eItemDropType < 2)
            {
                if (tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_DEATHMATCH)
                {
                    
                }
                CServerLog.GetLogger().info(
                    "[CRoomMgmt::ChangeSetting] eGameRule({0}), eWeaponType({1}), eItemDropType({2})",
                    (int)tRoomSettingChange.eGameRule,
                    tRoomSettingChange.eWeaponType,
                    tRoomSettingChange.eItemDropType);
                return -6;
            }

            // player should not change from ai / or to ai mode
            if (m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD &&
                tRoomSettingChange.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD &&
                tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD)
            {
                return -7;
            }
            
            if (tRoomSettingChange.nWinGoal > 100000)
            {
                return -8;
            }
            
            var bRoomGameRuleChanged = m_aRooms[nRoomID].eGameRule != tRoomSettingChange.eGameRule;

            /*bool bChangeGameRule = tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_SPECIAL &&
                                   tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_TRAINING_WEAPON &&
                                   tRoomSettingChange.eGameRule != ROUNDTYPE.ROUND_TYPE_ESCAPE &&
                                   tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_CS_MATCH &&
                                   tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_TUTORIAL &&
                                   tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO5 &&
                                   tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_NANO6 &&
                                   tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TD;

            // check map rule
            if (tRoomSettingChange.nMapType >= 0 && tRoomSettingChange.nMapType < MAX_MAP_INDEX)
            {
                if (CMapManager.GetMapGameRule(tRoomSettingChange.nMapType) <= ROUNDTYPE.ROUNDTYPE_NONE || 
                    CMapManager.GetMapGameRule(tRoomSettingChange.nMapType) >= ROUNDTYPE.ROUNDTYPE_MAX)
                {
                    CServerLog.GetLogger().etcinfo(
                        "[CRoomMgmt::ChangeSetting] GAME RULE : {0} , MAP TYPE : {1}",
                        tRoomSettingChange.eGameRule,
                        tRoomSettingChange.nMapType);
                    tRoomSettingChange.nMapType = 0;
                    bChangeGameRule = false;
                }
            }
            else
            {
                tRoomSettingChange.nMapType = 0;
                bChangeGameRule = false;
            }

            if (bChangeGameRule)
            {
                tRoomSettingChange.eGameRule = CMapManager.GetMapGameRule(tRoomSettingChange.nMapType);
            }
            else
            {
                CServerLog.GetLogger().etcinfo(
                    "[CRoomMgmt::ChangeSetting] GAME RULE : {0} , MAP TYPE : {1}",
                    tRoomSettingChange.eGameRule,
                    tRoomSettingChange.nMapType);
                tRoomSettingChange.eGameRule = CMapManager.GetMapGameRule(tRoomSettingChange.nMapType);
            }*/

            if (tRoomSettingChange.eGameRule != ROUNDTYPE.ROUNDTYPE_MAX)

                if (m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUND_TYPE_ESCAPE ||
                    m_aRooms[nRoomID].eRoomStatus != ROOMSTATUS.ROOMSTATUS_PLAYING)
                {
                    m_aRooms[nRoomID].nRealMapType = tRoomSettingChange.nMapType;
                    m_aRooms[nRoomID].nMapType = tRoomSettingChange.nMapType;
                }

            m_aRooms[nRoomID].bIsFreeCamera = tRoomSettingChange.bIsFreeCamera;
            m_aRooms[nRoomID].eGameRule = tRoomSettingChange.eGameRule;
            m_aRooms[nRoomID].bEliteMode = tRoomSettingChange.bEliteMode;
            m_aRooms[nRoomID].eWeaponType = tRoomSettingChange.eWeaponType;
            m_aRooms[nRoomID].eItemDropType = tRoomSettingChange.eItemDropType;
            m_aRooms[nRoomID].eWinCondition = tRoomSettingChange.eWinCondition;
            m_aRooms[nRoomID].nWinGoal = tRoomSettingChange.nWinGoal;
            m_aRooms[nRoomID].bIsPlayingEnter = tRoomSettingChange.bIsPlayingEnter;
            
            m_aRooms[nRoomID].fTimeToRespawn = tRoomSettingChange.fTimeToRespawn;
            if ((int) m_aRooms[nRoomID].fTimeToRespawn <= 0.0f)
                m_aRooms[nRoomID].fTimeToRespawn = 4.0f;
            
            m_aRooms[nRoomID].wInitialTP = tRoomSettingChange.wInitialTP;
            if (m_aRooms[nRoomID].wInitialTP > 16000)
            {
                m_aRooms[nRoomID].wInitialTP = 16000;
            }
            m_aRooms[nRoomID].bFriendlyFire = tRoomSettingChange.bFriendlyFire;
            m_aRooms[nRoomID].cRound = tRoomSettingChange.cRound;
            m_aRooms[nRoomID].bWaveBalance = tRoomSettingChange.bBalance;
            m_aRooms[nRoomID].sBotDifficulty = tRoomSettingChange.sBotDifficulty;
            m_aRooms[nRoomID].sBotWeapon = tRoomSettingChange.sBotWeapon;
            m_aRooms[nRoomID].bExtensionPack = tRoomSettingChange.bExtensionPack;
            m_aRooms[nRoomID].bAutoSwap = tRoomSettingChange.bAutoSwap;
            m_aRooms[nRoomID].bTigMatch = tRoomSettingChange.bTigMatch;

            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
            {
                if (CMapManager.IsMaxUserAIMap(m_aRooms[nRoomID].nMapType))
                    m_aRooms[nRoomID].nRoomMaxUser = 8;
                else if (CMapManager.IsExtendUserAIMap(m_aRooms[nRoomID].nMapType))
                    m_aRooms[nRoomID].nRoomMaxUser = 5;
                else
                    m_aRooms[nRoomID].nRoomMaxUser = 4;
                tRoomSettingChange.nRoomMaxUser = m_aRooms[nRoomID].nRoomMaxUser;
            }
            
            if (bRoomGameRuleChanged)
            {
                if (m_aRooms[nRoomID].IsAIBotMode())
                {
                    ProcessAIBotModeChange(nRoomID);
                    
                    // copy slot info
                    tRoomSettingChange.aUserID = new long[SF_MAX_USER_IN_ROOM];
                    tRoomSettingChange.aIsBots = new byte[SF_MAX_USER_IN_ROOM];

                    for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
                    {
                        if (i >= MM_ROOM_TEAM_MAX_USER)
                        {
                            tRoomSettingChange.aUserID[i] = m_aRooms[nRoomID].m_aGlobalRiskPlayers[i - MM_ROOM_TEAM_MAX_USER].nUserID;
                            tRoomSettingChange.aIsBots[i] = (byte) (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i - MM_ROOM_TEAM_MAX_USER].bIsBots ? 1 : 0);
                        }
                        else
                        {
                            tRoomSettingChange.aUserID[i] = m_aRooms[nRoomID].m_aBlackListPlayers[i].nUserID;
                            tRoomSettingChange.aIsBots[i] = (byte) (m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsBots ? 1 : 0);
                        }
                    }
                
                    tRoomSettingChange.bBotsMode = true;
                }
            }

            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMDEATHMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_DEATHMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH_DEATH)
            {
                m_aRooms[nRoomID].bLiveViewing = tRoomSettingChange.bLiveViewing;
            }
            else
            {
                tRoomSettingChange.bLiveViewing = false;
                m_aRooms[nRoomID].bLiveViewing = false;
            }

            CServerLog.GetLogger().debug(
                "[CRoomMgmt::ChangeSetting] changed to nMapType {0}", 
                m_aRooms[nRoomID].nMapType);
            
            return 1;
        }
        
        // 1.0 2/03 hands the GSM key ip / id directly on the wire (no 3.0 result struct).
        public bool SetRoomGameServerManagerKey(short nRoomID, short nGsmKey, uint dwGsmKeyIp)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return false;
            
            m_aRooms[nRoomID].nGameServerManagerKey = nGsmKey;
            m_aRooms[nRoomID].dwGameServerManagerKeyIP = dwGsmKeyIp;
            return true;
        }
        
        public bool SetRoomNoEnter(short nRoomID, bool bRoomNoEnter)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return false;
            
            m_aRooms[nRoomID].bRoomNoEnter = bRoomNoEnter;
            return true;
        }
        
        public bool GetRecvedHostResult(short nRoomID)
        {
            return m_aRooms[nRoomID].bRecvedHostResult;
        }
        
        public bool GetIsLoading(short nRoomID)
        {
            return m_aRooms[nRoomID].bIsLoading;
        }
        
        public short GetMapType(short nRoomID)
        {
            return m_aRooms[nRoomID].nMapType;
        }
        
        public short GetRealMapType(short nRoomID)
        {
            return m_aRooms[nRoomID].nRealMapType;
        }
        
        public short GetHostTeam(short nRoomID)
        {
            return m_aRooms[nRoomID].sHostTeam;
        }
        
        public short GetHostIndex(short nRoomID)
        {
            return m_aRooms[nRoomID].sHostIndex;
        }

        public int GetHostKey(short nRoomID)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return -1;

            if (m_aRooms[nRoomID].sHostIndex >= 0 && m_aRooms[nRoomID].sHostIndex < MM_ROOM_TEAM_MAX_USER)
            {
                if (m_aRooms[nRoomID].sHostTeam == TEAM_INDEX_GLOBAL_RISK)
                    return m_aRooms[nRoomID].m_aGlobalRiskPlayers[m_aRooms[nRoomID].sHostIndex].nClientKey;
                if (m_aRooms[nRoomID].sHostTeam == TEAM_INDEX_BLACK_LIST)
                    return m_aRooms[nRoomID].m_aBlackListPlayers[m_aRooms[nRoomID].sHostIndex].nClientKey;
            }

            return -1;
        }

        public bool SetRoomGameServerInfo(short nRoomID, uint gameAddr, uint gamePort)
        {
            m_aRooms[nRoomID].dwGameAddr = gameAddr;
            m_aRooms[nRoomID].dwGamePort = gamePort;
            
            return true;
        }
        
        public void SetRecvedHostResult(short nRoomID, bool bRecvedHostResult)
        {
            m_aRooms[nRoomID].bRecvedHostResult = bRecvedHostResult;
        }

        public void SetIsLoading(short nRoomID, bool bIsLoading)
        {
            m_aRooms[nRoomID].bIsLoading = bIsLoading;
        }

        public short ChangeObserverData(short nRoomID, int nClientKey, PROTO_CHANGE_OBSERVER tChangeObserver)
        {
            // check if player is ready or playing
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                {
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady ||
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].bPlay)
                        return -3;
                    break;
                }
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                {
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady ||
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bPlay)
                        return -3;
                    break;
                }
            }
            
            var nBlackListPlayerCnt = 0;
            var nGlobalRiskObserverCnt = 0;
            var nBlackListObserverCnt = 0;
            var nGlobalRiskPlayerCnt = 0;
            short nReturn = -1;
            var bChangeToPlayer = true;
            ref var ptSlotInfo = ref m_tNullSlot;
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                {
                    if (!m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsObserver)
                    {
                        nReturn = -2;
                        bChangeToPlayer = false;
                    }

                    ptSlotInfo = ref m_aRooms[nRoomID].m_aGlobalRiskPlayers[i];
                    tChangeObserver.nTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                }
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                {
                    if (!m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsObserver)
                    {
                        nReturn = -2;
                        bChangeToPlayer = false;
                    }
                    ptSlotInfo = ref m_aRooms[nRoomID].m_aBlackListPlayers[i];
                    tChangeObserver.nTeamIndex = TEAM_INDEX_BLACK_LIST;
                }
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey > -1)
                {
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsObserver)
                        ++nGlobalRiskObserverCnt;
                    else
                        ++nGlobalRiskPlayerCnt;
                }
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey > -1)
                {
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsObserver)
                        ++nBlackListObserverCnt;
                    else
                        ++nBlackListPlayerCnt;
                }
            }
            if (ptSlotInfo.nClientKey == -10000)
                return -3;
            // change to player
            if (bChangeToPlayer && nBlackListPlayerCnt + nGlobalRiskPlayerCnt >= m_aRooms[nRoomID].nRoomMaxUser)
                return nReturn;
            // change to observer
            if (!bChangeToPlayer && nBlackListObserverCnt + nGlobalRiskObserverCnt >= m_aRooms[nRoomID].nRoomObserverMaxUser)
                return nReturn;

            ref var ptNewSlotInfo = ref m_tNullSlot;
            var ptPlayers = new SLOTINFO[TEAM_INDEX_MAX_COUNT][];
            var aTeamIndex = new short[TEAM_INDEX_MAX_COUNT];
            
            if (tChangeObserver.nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
            {
                ptPlayers[0] = m_aRooms[nRoomID].m_aGlobalRiskPlayers;
                ptPlayers[1] = m_aRooms[nRoomID].m_aBlackListPlayers;
                aTeamIndex[0] = TEAM_INDEX_GLOBAL_RISK;
                aTeamIndex[1] = TEAM_INDEX_BLACK_LIST;
            }
            else
            {
                ptPlayers[0] = m_aRooms[nRoomID].m_aBlackListPlayers;
                ptPlayers[1] = m_aRooms[nRoomID].m_aGlobalRiskPlayers;
                aTeamIndex[0] = TEAM_INDEX_BLACK_LIST;
                aTeamIndex[1] = TEAM_INDEX_GLOBAL_RISK;
            }

            if (bChangeToPlayer)
            {
                for (short i = 0; i < TEAM_INDEX_MAX_COUNT; i++)
                {
                    for (short j = 0; j < m_aRooms[nRoomID].nRoomMaxUser / 2; j++)
                    {
                        ptNewSlotInfo = ref ptPlayers[i][j];
                        if (ptNewSlotInfo.nClientKey >= 0) continue;
                            
                        if (ptSlotInfo.nTeamIndex == TEAM_INDEX_BLACK_LIST && 
                            nBlackListPlayerCnt == m_aRooms[nRoomID].nRoomMaxUser / 2)
                        {
                            m_aRooms[nRoomID].nBlackListUserCnt--;
                            m_aRooms[nRoomID].nGlobalRiskUserCnt++;
                        }
                        if (ptSlotInfo.nTeamIndex == TEAM_INDEX_GLOBAL_RISK && 
                            nGlobalRiskPlayerCnt == m_aRooms[nRoomID].nRoomMaxUser / 2)
                        {
                            m_aRooms[nRoomID].nBlackListUserCnt++;
                            m_aRooms[nRoomID].nGlobalRiskUserCnt--;
                        }

                        ptNewSlotInfo = ptSlotInfo;
                        ptNewSlotInfo.bIsObserver = false;
                        ptNewSlotInfo.nTeamIndex = aTeamIndex[i];
                        ptSlotInfo = new SLOTINFO(true);
                        
                        return j;
                    }
                }
            }

            for (short i = 0; i < TEAM_INDEX_MAX_COUNT; i++)
            {
                for (short j = (short) (m_aRooms[nRoomID].nRoomMaxUser / 2); j < 8; j++)
                {
                    ptNewSlotInfo = ref ptPlayers[i][j];
                    if (ptNewSlotInfo.nClientKey >= 0) continue;
                        
                    if (ptSlotInfo.nTeamIndex == TEAM_INDEX_BLACK_LIST && 
                        nBlackListObserverCnt == m_aRooms[nRoomID].nRoomObserverMaxUser / 2)
                    {
                        m_aRooms[nRoomID].nBlackListUserCnt--;
                        m_aRooms[nRoomID].nGlobalRiskUserCnt++;
                    }
                    if (ptSlotInfo.nTeamIndex == TEAM_INDEX_GLOBAL_RISK && 
                        nGlobalRiskObserverCnt == m_aRooms[nRoomID].nRoomObserverMaxUser / 2)
                    {
                        m_aRooms[nRoomID].nBlackListUserCnt++;
                        m_aRooms[nRoomID].nGlobalRiskUserCnt--;
                    }

                    ptNewSlotInfo = ptSlotInfo;
                    ptNewSlotInfo.bIsObserver = true;
                    ptNewSlotInfo.nTeamIndex = aTeamIndex[i];
                    ptSlotInfo = new SLOTINFO(true);
                    
                    return j;
                }
            }

            return nReturn;
        }
        
        public short GetTeamIndex(short nRoomID, int nClientKey)
        {
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey > -1 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000)
                {
                    return TEAM_INDEX_BLACK_LIST;
                }
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000)
                {
                    return TEAM_INDEX_GLOBAL_RISK;
                }
            }
            return TEAM_INDEX_BLACK_LIST;
        }
        
        public int GetBossClientKey(short nRoomID)
        {
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsBoss)
                {
                    return m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey;
                }

                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsBoss)
                {
                    return m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey;
                }
            }
            return -1;
        }
        
        public bool SetRoomCSModeFlag(short nRoomID, bool bCSModeFlag)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return false;

            m_aRooms[nRoomID].m_bCSModeFlag = bCSModeFlag;
            return true;
        }
        
        public void MoveUserInfoToNewSlot(short nRoomID, 
            byte nPrevTeamIndex, byte nNewTeamIndex, int nPrevSlotIndex, int nNewSlotIndex)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return;

            ref var ptPrevSlot = ref m_aRooms[nRoomID].m_aBlackListPlayers[nPrevSlotIndex];
            ref var ptNewSlot = ref m_aRooms[nRoomID].m_aBlackListPlayers[nNewSlotIndex];
            if (nPrevTeamIndex == TEAM_INDEX_GLOBAL_RISK)
            {
                ptPrevSlot = ref m_aRooms[nRoomID].m_aGlobalRiskPlayers[nPrevSlotIndex];
            }
            if (nNewTeamIndex == TEAM_INDEX_GLOBAL_RISK)
            {
                ptNewSlot = ref m_aRooms[nRoomID].m_aGlobalRiskPlayers[nNewSlotIndex];
            }

            if (ptPrevSlot.nClientKey == -1)
            {
                CServerLog.PrintPrimaryError(
                    "[CRoomMgmt::MoveUserInfoToNewSlot] Prev Slot is Empty !! nChannelIndex : {0}, nRoomNumber : {1}",
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[0].nChannelID,
                    nRoomID);
                return;
            }
            
            if (ptNewSlot.nClientKey != -1)
            {
                CServerLog.PrintPrimaryError(
                    "[CRoomMgmt::MoveUserInfoToNewSlot] New Slot is Not Empty!! nChannelIndex : {0}, nRoomNumber : {1}",
                    m_aRooms[nRoomID].pcUserStatInfo.aStatInfo[0].nChannelID,
                    nRoomID);
                return;
            }

            ptNewSlot = ptPrevSlot;
            ptPrevSlot = new SLOTINFO();
            SyncHostInfo(nRoomID);
        }

        // 1.0 GSM flow (ProcessStartHostResult) recovers the host client key from the room's
        // legacy host fields (sHostTeam/sHostIndex, with bHosted as the slot marker). Those
        // fields are not maintained by the 3.0 room logic, so keep them in lockstep with
        // whichever slot actually carries bIsBoss. Called after every mutation that can move
        // or replace the boss: room create, ElectBoss, ChangeTeam, MoveUserInfoToNewSlot,
        // LeaveRoom, SetFinishedGame.
        public void SyncHostInfo(short nRoomID)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return;

            var cRoomInfo = m_aRooms[nRoomID];
            cRoomInfo.sHostTeam = -1;
            cRoomInfo.sHostIndex = -1;

            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                cRoomInfo.m_aBlackListPlayers[i].bHosted = false;
                cRoomInfo.m_aGlobalRiskPlayers[i].bHosted = false;
            }

            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aBlackListPlayers[i].nClientKey != 10000 &&
                    cRoomInfo.m_aBlackListPlayers[i].bIsBoss)
                {
                    cRoomInfo.sHostTeam = TEAM_INDEX_BLACK_LIST;
                    cRoomInfo.sHostIndex = (short) i;
                    cRoomInfo.m_aBlackListPlayers[i].bHosted = true;
                    return;
                }

                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss)
                {
                    cRoomInfo.sHostTeam = TEAM_INDEX_GLOBAL_RISK;
                    cRoomInfo.sHostIndex = (short) i;
                    cRoomInfo.m_aGlobalRiskPlayers[i].bHosted = true;
                    return;
                }
            }
        }

        public int GetBossIndex(short nRoomID, ref byte iTeamIndex, ref int iBossIndex)
        {
            if (nRoomID < 0 || nRoomID >= MM_CHANNEL_MAX_ROOM) return -1;

            var cRoomInfo = m_aRooms[nRoomID];
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aBlackListPlayers[i].nClientKey != 10000 &&
                    cRoomInfo.m_aBlackListPlayers[i].bIsBoss)
                {
                    iTeamIndex = TEAM_INDEX_BLACK_LIST;
                    iBossIndex = i;
                    return 0;
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss)
                {
                    iTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                    iBossIndex = i;
                    return 0;
                }
            }

            return -1;
        }
        
        public bool SetLocked(short nRoomID, int nIndex, bool bLocked)
        {
            if (nIndex >= MM_ROOM_TEAM_MAX_USER)
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nIndex - MM_ROOM_TEAM_MAX_USER].bLeft = bLocked;
            else
                m_aRooms[nRoomID].m_aBlackListPlayers[nIndex].bLeft = bLocked;

            return true;
        }

        public int GetClientKeyInRoom(short nRoomID, int nIndex)
        {
            if (nRoomID == -1) return -1;

            if (nIndex >= MM_ROOM_TEAM_MAX_USER)
                return m_aRooms[nRoomID].m_aGlobalRiskPlayers[nIndex - MM_ROOM_TEAM_MAX_USER].nClientKey;
            
            return m_aRooms[nRoomID].m_aBlackListPlayers[nIndex].nClientKey;
        }

        public int GetRoomWaitUserClientKeyAndBossState(short nRoomID, out int[] aClientKeys, out bool[] aBossStates)
        {
            aClientKeys = null;
            aBossStates = null;
            
            if (m_aRooms[nRoomID].nRoomID == -1) return 0;
            if (m_aRooms[nRoomID].bLeagueGameRoom) return 0;
            
            var cRoomInfo = m_aRooms[nRoomID];
            aClientKeys = new int[SF_MAX_USER_IN_ROOM];
            aBossStates = new bool[SF_MAX_USER_IN_ROOM];
            var nCount = 0;
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (!cRoomInfo.m_aBlackListPlayers[i].bReady && 
                    !cRoomInfo.m_aBlackListPlayers[i].bPlay && 
                    !cRoomInfo.m_aBlackListPlayers[i].bIsObserver && 
                    !cRoomInfo.m_aBlackListPlayers[i].bIsBots && 
                    cRoomInfo.m_aBlackListPlayers[i].nClientKey != 10000 && 
                    cRoomInfo.m_aBlackListPlayers[i].nClientKey >= 0)
                {
                    if (cRoomInfo.m_aBlackListPlayers[i].bIsBoss)
                        aBossStates[nCount] = true;
                    aClientKeys[nCount] = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                    nCount++;
                }
                if (!cRoomInfo.m_aGlobalRiskPlayers[i].bReady && 
                    !cRoomInfo.m_aGlobalRiskPlayers[i].bPlay && 
                    !cRoomInfo.m_aGlobalRiskPlayers[i].bIsObserver && 
                    !cRoomInfo.m_aGlobalRiskPlayers[i].bIsBots && 
                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey != 10000 && 
                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey >= 0)
                {
                    if (cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss)
                        aBossStates[nCount] = true;
                    aClientKeys[nCount] = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                    nCount++;
                }
            }

            return nCount;
        }

        public bool GetObserverState(CMMUserContext cContext, short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            if (cContext == null) return false;
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == cContext.nClientKey &&
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey > -1 &&
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000)
                        return m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsObserver;
                }
                else
                {
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == cContext.nClientKey &&
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey > -1 &&
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000)
                        return m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsObserver;
                }
            }

            return false;
            
        }

        public int ElectBoss(short nRoomID)
        {
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsBoss)
                {
                    return m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey;
                }
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsBoss)
                {
                    return m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey;
                }
            }
            
            // give to playing players first
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bPlay)
                {
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsBoss = true;
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady = false;
                    SyncHostInfo(nRoomID);
                    return m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey;
                }
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bPlay)
                {
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsBoss = true;
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady = false;
                    SyncHostInfo(nRoomID);
                    return m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey;
                }
            }
            
            // elect...
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000)
                {
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsBoss = true;
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady = false;
                    SyncHostInfo(nRoomID);
                    return m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey;
                }
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000)
                {
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsBoss = true;
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady = false;
                    SyncHostInfo(nRoomID);
                    return m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey;
                }
            }

            return -1;
        }

        public int LeaveRoom(short nRoomID, int nClientKey, out bool bForceFinishedGame, out GAMESERVER_INFO tGameServerInfo)
        {
            bForceFinishedGame = false;
            tGameServerInfo = new GAMESERVER_INFO();
            tGameServerInfo.nGameServerManagerKey = -1;
            
            var cRoomInfo = m_aRooms[nRoomID];
            var nUserCount = 0;
            var bFound = false;
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000)
                {
                    nUserCount++;
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                        bFound = true;
                }
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000)
                {
                    nUserCount++;
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                        bFound = true;
                }
            }

            if (!bFound) return -2;

            var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
            if (cContext == null) return -2;
            
            cContext.tStatInfo.eRoomLocation = 0;

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD && cRoomInfo.m_dwTeamEffectCount != 0)
                cRoomInfo.m_dwTeamEffectCount -= cContext.cInven.GetTeamEffectCount((int) cRoomInfo.eGameRule);

            if (cRoomInfo.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                cRoomInfo.nChangeTeamEffectCount = (byte) cRoomInfo.m_dwTeamEffectCount;
            else
                cRoomInfo.nChangeTeamEffectCount -= (byte) cContext.cInven.GetTeamEffectCount((int) ROUNDTYPE.ROUNDTYPE_AIMOD);

            if (nUserCount == 1) // room to be destroyed, last player
            {
                if (m_nCurrentRoom <= 0)
                    CServerLog.GetLogger().info("[CBaseRoomMgmt::LeaveRoom] m_nCurrentRoom<=0, n({0})", m_nCurrentRoom);
                m_nCurrentRoom--;
                if (m_nCurrentRoom < 0) m_nCurrentRoom = 0;

                if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
                {
                    tGameServerInfo.dwGameServerManagerKeyIP = cRoomInfo.dwGameServerManagerKeyIP;
                    tGameServerInfo.nGameServerManagerKey = cRoomInfo.nGameServerManagerKey;
                }
                    
                m_aRooms[nRoomID] = new CRoomInfo();

                return -1;
            }

            var tSlotInfo = GetUserInfoInRoomByUserID(nRoomID, cContext.tStatInfo.nUserID);
            if (tSlotInfo.nUserID == cContext.tStatInfo.nUserID && !tSlotInfo.bIsObserver)
                cRoomInfo.m_dwVVIPUserCount -= (uint) (cContext.cInven.HaveVVIPItem() ? 1 : 0);

            var bBoss = false;
            var bPlay = false;
            var nUserCnt = 0;
            var nStartTime = 0;
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == nClientKey)
                {
                    bBoss = cRoomInfo.m_aBlackListPlayers[i].bIsBoss;
                    bPlay = cRoomInfo.m_aBlackListPlayers[i].bPlay;
                    nStartTime = cRoomInfo.m_aBlackListPlayers[i].nStartTime;
                    cRoomInfo.m_aBlackListPlayers[i] = new SLOTINFO(true);
                    if (bPlay) cRoomInfo.m_aBlackListPlayers[i].bLeft = true;
                    nUserCnt = --cRoomInfo.nBlackListUserCnt;
                    break;
                }
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                {
                    bBoss = cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss;
                    bPlay = cRoomInfo.m_aGlobalRiskPlayers[i].bPlay;
                    nStartTime = cRoomInfo.m_aGlobalRiskPlayers[i].nStartTime;
                    cRoomInfo.m_aGlobalRiskPlayers[i] = new SLOTINFO(true);
                    if (bPlay) cRoomInfo.m_aGlobalRiskPlayers[i].bLeft = true;
                    nUserCnt = --cRoomInfo.nGlobalRiskUserCnt;
                    break;
                }
            }

            if (nUserCount > 1 && bBoss)
            {
                var nNewBossClientKey = ElectBoss(nRoomID);
                    
                var cNewBossContext = CMainServer.GetNetworkManager().GetSocketContext(nNewBossClientKey);
                if (cNewBossContext != null)
                    cNewBossContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
            }
            SyncHostInfo(nRoomID);

            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING && bPlay)
            {
                for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
                {
                    if (cRoomInfo.pcUserStatInfo.aStatInfo[i].nClientKey == nClientKey &&
                        cRoomInfo.pcUserStatInfo.aStatInfo[i].nStartTime == nStartTime &&
                        !cRoomInfo.pcUserStatInfo.aStatInfo[i].bLeft)
                    {
                        cRoomInfo.pcUserStatInfo.aStatInfo[i].bLeft = true;
                        break;
                    }
                }
            }
            
            cRoomInfo.nRoomUser--;
            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
            {
                bForceFinishedGame = true;
                for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                {
                    if (cRoomInfo.m_aBlackListPlayers[i].nClientKey != -1 &&
                        cRoomInfo.m_aBlackListPlayers[i].bPlay)
                    {
                        bForceFinishedGame = false;
                        break;
                    }
                        
                    if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey != -1 &&
                        cRoomInfo.m_aGlobalRiskPlayers[i].bPlay)
                    {
                        bForceFinishedGame = false;
                        break;
                    }
                }
            }

            return nUserCnt;
        }
        
        public short AddBot(short nRoomID, short nTeamIndex, short nSlotIndex)
        {
#if USE_MAX_BOT_COUNT
            if (m_aRooms[nRoomID].nRoomBots >= 2)
                return -1;
#endif
            if (m_aRooms[nRoomID].bStarted || m_aRooms[nRoomID].bIsLoading)
                return -2;
            if (m_aRooms[nRoomID].IsAIBotMode())
                return -2;
            
            if (m_aRooms[nRoomID].nRoomUser == m_aRooms[nRoomID].nRoomObserverMaxUser + m_aRooms[nRoomID].nRoomMaxUser)
                return -1;
            if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK && 
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey != -1)
                return -3;
            if (nTeamIndex == TEAM_INDEX_BLACK_LIST && 
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey != -1)
                return -3;

            if (nTeamIndex == TEAM_INDEX_BLACK_LIST)
            {
                if (m_aRooms[nRoomID].nBlackListUserCnt == 
                    (m_aRooms[nRoomID].nRoomObserverMaxUser + m_aRooms[nRoomID].nRoomMaxUser) / 2)
                    return -1;

                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey = 10000;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsBoss = false;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsBots = true;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nTeamIndex = nTeamIndex;
                m_aRooms[nRoomID].nBlackListUserCnt++;
            }
            else if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
            {
                if (m_aRooms[nRoomID].nGlobalRiskUserCnt == 
                    (m_aRooms[nRoomID].nRoomObserverMaxUser + m_aRooms[nRoomID].nRoomMaxUser) / 2)
                    return -1;

                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey = 10000;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsBoss = false;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsBots = true;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nTeamIndex = nTeamIndex;
                m_aRooms[nRoomID].nGlobalRiskUserCnt++;
            }

            m_aRooms[nRoomID].nRoomUser++;
            m_aRooms[nRoomID].nRoomBots++;
            return nSlotIndex;
        }
        
        public short AddAIBot(short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            if (m_aRooms[nRoomID].bStarted || m_aRooms[nRoomID].bIsLoading)
                return -2;
            if (!m_aRooms[nRoomID].IsAIBotMode())
                return -2;
            
            if (m_aRooms[nRoomID].nRoomBots == 8)
                return -1;
            if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK && 
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey != -1)
                return -3;
            if (nTeamIndex == TEAM_INDEX_BLACK_LIST && 
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey != -1)
                return -3;

            if (nTeamIndex == TEAM_INDEX_BLACK_LIST)
            {
                if (m_aRooms[nRoomID].nBlackListUserCnt == 8)
                    return -1;

                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey = 10000;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsBoss = false;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsBots = true;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nTeamIndex = nTeamIndex;
                m_aRooms[nRoomID].nBlackListUserCnt++;
            }
            else if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
            {
                if (m_aRooms[nRoomID].nGlobalRiskUserCnt == 8)
                    return -1;

                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey = 10000;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsBoss = false;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsBots = true;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nTeamIndex = nTeamIndex;
                m_aRooms[nRoomID].nGlobalRiskUserCnt++;
            }
            
            m_aRooms[nRoomID].nRoomBots++;
            return nSlotIndex;
        }

        private void RemoveAllAIBot(short nRoomID, out short nBotTeamIndex, out short nBossTeamIndex, out short nBossSlotIndex)
        {
            var cRoomInfo = m_aRooms[nRoomID];

            nBotTeamIndex = TEAM_INDEX_INVALID;
            nBossTeamIndex = TEAM_INDEX_INVALID;
            nBossSlotIndex = -1;
            
            for (short i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == 10000)
                {
                    cRoomInfo.m_aBlackListPlayers[i] = new SLOTINFO(true);
                    cRoomInfo.nBlackListUserCnt--;
                    cRoomInfo.nRoomBots--;
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == 10000)
                {
                    cRoomInfo.m_aGlobalRiskPlayers[i] = new SLOTINFO(true);
                    cRoomInfo.nGlobalRiskUserCnt--;
                    cRoomInfo.nRoomBots--;
                }

                if (cRoomInfo.m_aBlackListPlayers[i].bIsBoss)
                {
                    nBotTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                    nBossTeamIndex = TEAM_INDEX_BLACK_LIST;
                    nBossSlotIndex = i;
                }
                
                if (cRoomInfo.m_aGlobalRiskPlayers[i].bIsBoss)
                {
                    nBotTeamIndex = TEAM_INDEX_BLACK_LIST;
                    nBossTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                    nBossSlotIndex = i;
                }
            }
        }

        private void ProcessAIBotPlayerBalance(short nRoomID, 
            short nBossTeamIndex, short nBossSlotIndex, bool bMixGameRule)
        {
            var cRoomInfo = m_aRooms[nRoomID];
            
            if (!bMixGameRule)
            {
                // move all players to boss team
                var aSlotInfo = new SLOTINFO[MM_ROOM_TEAM_MAX_USER];
                var nCount = 0;
                
                for (short i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                {
                    if (cRoomInfo.m_aBlackListPlayers[i].nClientKey != -1)
                    {
                        aSlotInfo[nCount] = cRoomInfo.m_aBlackListPlayers[i];
                        nCount++;
                        cRoomInfo.m_aBlackListPlayers[i] = new SLOTINFO(true);
                    }

                    if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey != -1)
                    {
                        aSlotInfo[nCount] = cRoomInfo.m_aGlobalRiskPlayers[i];
                        nCount++;
                        cRoomInfo.m_aGlobalRiskPlayers[i] = new SLOTINFO(true);
                    }
                }

                if (nBossTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    for (short i = 0; i < nCount; i++)
                    {
                        cRoomInfo.m_aBlackListPlayers[i] = aSlotInfo[i];
                    }
                }
                else if (nBossTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    for (short i = 0; i < nCount; i++)
                    {
                        cRoomInfo.m_aGlobalRiskPlayers[i] = aSlotInfo[i];
                    }
                }
                else
                {
                    CServerLog.GetLogger().error(
                        "ProcessAIBotPlayerBalance : invalid boss team index {0}", 
                        nBossTeamIndex);
                }

                return;
            }
            
            // ai bot mixed
            // ...
        }

        private void ProcessAIBotMixModeChange(short nRoomID)
        {
            RemoveAllAIBot(nRoomID, out var nBotTeamIndex, out var nBossTeamIndex, out var nBossSlotIndex);
            ProcessAIBotPlayerBalance(nRoomID, nBossTeamIndex, nBossSlotIndex, true);
            
            for (short i = 0; i < AIBOT_MIX_DEFAULT_BOT_COUNT_EACH_TEAM; i++)
            {
                AddAIBot(nRoomID, TEAM_INDEX_BLACK_LIST, (short) (i + 4));
                AddAIBot(nRoomID, TEAM_INDEX_GLOBAL_RISK, (short) (i + 4));
            }
        }

        private void ProcessAIBotTMModeChange(short nRoomID)
        {
            RemoveAllAIBot(nRoomID, out var nBotTeamIndex, out var nBossTeamIndex, out var nBossSlotIndex);
            ProcessAIBotPlayerBalance(nRoomID, nBossTeamIndex, nBossSlotIndex, false);

            for (short i = 0; i < AIBOT_TM_DEFAULT_BOT_COUNT; i++)
            {
                AddAIBot(nRoomID, nBotTeamIndex, i);
            }
        }

        private void ProcessAIBotTDMModeChange(short nRoomID)
        {
            RemoveAllAIBot(nRoomID, out var nBotTeamIndex, out var nBossTeamIndex, out var nBossSlotIndex);
            ProcessAIBotPlayerBalance(nRoomID, nBossTeamIndex, nBossSlotIndex, false);

            for (short i = 0; i < AIBOT_TDM_DEFAULT_BOT_COUNT; i++)
            {
                AddAIBot(nRoomID, nBotTeamIndex, i);
            }
        }

        private void ProcessAIBotModeChange(short nRoomID)
        {
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
            {
                ProcessAIBotMixModeChange(nRoomID);
            }
            else if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH)
            {
                ProcessAIBotTMModeChange(nRoomID);
            }
            else if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH)
            {
                ProcessAIBotTDMModeChange(nRoomID);
            }
        }
        
        public short RemoveBot(short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            if (m_aRooms[nRoomID].bStarted || m_aRooms[nRoomID].bIsLoading)
                return -2;
            if (m_aRooms[nRoomID].IsAIBotMode() && m_aRooms[nRoomID].nRoomBots == 1)
            {
                // must be at least 1 bots for ai bot mode
                return -2;
            }

            if (nTeamIndex == TEAM_INDEX_BLACK_LIST)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey != 10000 ||
                    !m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsBots)
                    return -3;

                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey = -1;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsBoss = false;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsBots = false;
                m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nTeamIndex = -1;
                m_aRooms[nRoomID].nBlackListUserCnt--;
            }
            else if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
            {
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey != 10000 ||
                    !m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsBots)
                    return -3;
                
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey = -1;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsBoss = false;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsBots = false;
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nTeamIndex = -1;
                m_aRooms[nRoomID].nGlobalRiskUserCnt--;
            }

            //m_aRooms[nRoomID].nRoomUser--;
            m_aRooms[nRoomID].nRoomBots--;
            return nSlotIndex;
        }

        private bool CheckObserverStateOnChangeTeam(int nPlayerCnt, int nObserverCnt, 
            short nRmMaxUser, short nRmMaxObserver, bool bObserverState, short nSlotIndex)
        {
            if (nPlayerCnt >= nRmMaxUser / 2)
                return true;
            if (bObserverState)
                return nObserverCnt < nRmMaxObserver / 2;
            return nSlotIndex >= nRmMaxUser / 2;
        }

        private short ChangeTeamAIBotMode(CMMUserContext cContext, short nRoomID, short nTeamIndex)
        {
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH)
            {
                if (GetBossClientKey(nRoomID) != cContext.nClientKey)
                    return -1;
                
                // exchange all to another side
                var nGlobalRiskUserCnt = m_aRooms[nRoomID].nGlobalRiskUserCnt;
                m_aRooms[nRoomID].nGlobalRiskUserCnt = m_aRooms[nRoomID].nBlackListUserCnt;
                m_aRooms[nRoomID].nBlackListUserCnt = nGlobalRiskUserCnt;

                if (nTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        var tPrevSlotInfo = m_aRooms[nRoomID].m_aBlackListPlayers[i];
                        
                        m_aRooms[nRoomID].m_aBlackListPlayers[i] = m_aRooms[nRoomID].m_aGlobalRiskPlayers[i];
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].nTeamIndex = TEAM_INDEX_BLACK_LIST;
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i] = tPrevSlotInfo;
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                    }
                }
                else if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        var tPrevSlotInfo = m_aRooms[nRoomID].m_aGlobalRiskPlayers[i];
                        
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i] = m_aRooms[nRoomID].m_aBlackListPlayers[i];
                        m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                        m_aRooms[nRoomID].m_aBlackListPlayers[i] = tPrevSlotInfo;
                        m_aRooms[nRoomID].m_aBlackListPlayers[i].nTeamIndex = TEAM_INDEX_BLACK_LIST;
                    }
                }
                
                return 0;
            }

            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
            {
                return 0;
            }

            return -3;
        }
        
        public short ChangeTeam(CMMUserContext cContext, short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH)
                return ChangeTeamAIBotMode(cContext, nRoomID, nTeamIndex);
            if (nTeamIndex < 0 || nTeamIndex > 1)
                return -1;
            if (nSlotIndex < 0 || nSlotIndex > MM_ROOM_TEAM_MAX_USER)
                return -1;
            if (m_aRooms[nRoomID].bLeagueGameRoom)
                return -1;
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2 ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD3)
                return -1;
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_WAVE && m_aRooms[nRoomID].bWaveBalance)
                return -1;

            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == cContext.nClientKey)
                {
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bReady || m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bPlay)
                        return -1;
                    break;
                }
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == cContext.nClientKey)
                {
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[i].bReady || m_aRooms[nRoomID].m_aBlackListPlayers[i].bPlay)
                        return -1;
                    break;
                }
            }

            var nGlobalRiskPlayerCount = 0;
            var nGlobalRiskObserverCount = 0;
            var nBlackListPlayerCount = 0;
            var nBlackListObserverCount = 0;
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey > -1)
                {
                    if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].bIsObserver)
                        ++nGlobalRiskObserverCount;
                    else
                        ++nGlobalRiskPlayerCount;
                }
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey > -1)
                {
                    if (m_aRooms[nRoomID].m_aBlackListPlayers[i].bIsObserver)
                        ++nBlackListObserverCount;
                    else
                        ++nBlackListPlayerCount;
                }
            }

            short nNewSlotIndex = -2;

            if (m_aRooms[nRoomID].eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING)
            {
                if (nTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    if (m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_DEATHMATCH && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO3 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO4 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX && 
                        2 * m_aRooms[nRoomID].nBlackListUserCnt >= m_aRooms[nRoomID].nRoomMaxUser)
                    {
                        return -2;
                    }

                    for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != cContext.nClientKey) continue;
                        
                        if (m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey < 0 &&
                            m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bLeft)
                        {
                            m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex] = m_aRooms[nRoomID].m_aGlobalRiskPlayers[i];
                            m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsObserver =
                                CheckObserverStateOnChangeTeam(
                                    nGlobalRiskPlayerCount, nGlobalRiskObserverCount,
                                    m_aRooms[nRoomID].nRoomMaxUser, m_aRooms[nRoomID].nRoomObserverMaxUser,
                                    m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsObserver,
                                    nSlotIndex);
                            m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nTeamIndex = TEAM_INDEX_BLACK_LIST;
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[i] = new SLOTINFO(true);
                            m_aRooms[nRoomID].nBlackListUserCnt++;
                            m_aRooms[nRoomID].nGlobalRiskUserCnt--;
                            nNewSlotIndex = nSlotIndex;
                        }

                        break;
                    }
                }
                else if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    if (m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_DEATHMATCH && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO3 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO4 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX && 
                        2 * m_aRooms[nRoomID].nGlobalRiskUserCnt >= m_aRooms[nRoomID].nRoomMaxUser)
                    {
                        return -2;
                    }
                    
                    for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != cContext.nClientKey) continue;
                        
                        if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey < 0 &&
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bLeft)
                        {
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex] = m_aRooms[nRoomID].m_aBlackListPlayers[i];
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsObserver =
                                CheckObserverStateOnChangeTeam(
                                    nGlobalRiskPlayerCount, nGlobalRiskObserverCount,
                                    m_aRooms[nRoomID].nRoomMaxUser, m_aRooms[nRoomID].nRoomObserverMaxUser,
                                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsObserver,
                                    nSlotIndex);
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                            m_aRooms[nRoomID].m_aBlackListPlayers[i] = new SLOTINFO(true);
                            m_aRooms[nRoomID].nGlobalRiskUserCnt++;
                            m_aRooms[nRoomID].nBlackListUserCnt--;
                            nNewSlotIndex = nSlotIndex;
                        }

                        break;
                    }
                }
            }
            else
            {
                if (nTeamIndex == TEAM_INDEX_BLACK_LIST)
                {
                    if (m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_DEATHMATCH && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO3 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO4 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD &&
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX && 
                        2 * m_aRooms[nRoomID].nBlackListUserCnt >= m_aRooms[nRoomID].nRoomMaxUser + m_aRooms[nRoomID].nRoomObserverMaxUser)
                    {
                        return -2;
                    }

                    for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != cContext.nClientKey) continue;

                        if (m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nClientKey < 0)
                        {
                            m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex] = m_aRooms[nRoomID].m_aGlobalRiskPlayers[i];
                            m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsObserver =
                                CheckObserverStateOnChangeTeam(
                                    nGlobalRiskPlayerCount, nGlobalRiskObserverCount,
                                    m_aRooms[nRoomID].nRoomMaxUser, m_aRooms[nRoomID].nRoomObserverMaxUser,
                                    m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].bIsObserver,
                                    nSlotIndex);
                            m_aRooms[nRoomID].m_aBlackListPlayers[nSlotIndex].nTeamIndex = TEAM_INDEX_BLACK_LIST;
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[i] = new SLOTINFO(true);
                            m_aRooms[nRoomID].nBlackListUserCnt++;
                            m_aRooms[nRoomID].nGlobalRiskUserCnt--;
                            nNewSlotIndex = nSlotIndex;
                        }

                        break;
                    }
                }
                else if (nTeamIndex == TEAM_INDEX_GLOBAL_RISK)
                {
                    if (m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_DEATHMATCH && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO3 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_NANO4 && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD && 
                        m_aRooms[nRoomID].eGameRule != ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX && 
                        2 * m_aRooms[nRoomID].nGlobalRiskUserCnt >= m_aRooms[nRoomID].nRoomMaxUser + m_aRooms[nRoomID].nRoomObserverMaxUser)
                    {
                        return -2;
                    }
                    
                    for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
                    {
                        if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != cContext.nClientKey) continue;
                        
                        if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nClientKey < 0)
                        {
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex] = m_aRooms[nRoomID].m_aBlackListPlayers[i];
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsObserver =
                                CheckObserverStateOnChangeTeam(
                                    nGlobalRiskPlayerCount, nGlobalRiskObserverCount,
                                    m_aRooms[nRoomID].nRoomMaxUser, m_aRooms[nRoomID].nRoomObserverMaxUser,
                                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].bIsObserver,
                                    nSlotIndex);
                            m_aRooms[nRoomID].m_aGlobalRiskPlayers[nSlotIndex].nTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                            m_aRooms[nRoomID].m_aBlackListPlayers[i] = new SLOTINFO(true);
                            m_aRooms[nRoomID].nGlobalRiskUserCnt++;
                            m_aRooms[nRoomID].nBlackListUserCnt--;
                            nNewSlotIndex = nSlotIndex;
                        }

                        break;
                    }
                }
            }

            if (nNewSlotIndex >= 0)
                SyncHostInfo(nRoomID);

            return nNewSlotIndex;
        }

        public int RealCreateRoom(short nRoomID)
        {
            m_aRooms[nRoomID].nnModifyTime = NativeUtil.time64();
            m_aRooms[nRoomID].nnCreateTime = NativeUtil.time64();
            m_aRooms[nRoomID].nRoomID = nRoomID;
            m_nCurrentRoom++;
            m_aRooms[nRoomID].dwGameServerManagerKeyIP = 0;
            m_aRooms[nRoomID].nGameServerManagerKey = -1;
            SyncHostInfo(nRoomID);

            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2 ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD3)
                return m_aRooms[nRoomID].m_aGlobalRiskPlayers[0].nClientKey;
            
            return m_aRooms[nRoomID].m_aBlackListPlayers[0].nClientKey;
        }

        public short WaitCreateRoom(CMMUserContext cContext, ref PROTO_MM_ROOMCREATE tRoomCreate)
        {
            if (cContext == null) return -10;
            
            short nRoomID = -2;

            if (tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_WAVE)
            {
                
            }

            if (tRoomCreate.m_bLeagueGame)
            {
                tRoomCreate.nRoomMaxUser = MAX_LEAGUE_ONE_GAME_PLAY_USER_COUNT;
                tRoomCreate.szRoomPW = "";
                tRoomCreate.bIsOpen = true;
                tRoomCreate.bIsFreeCamera = false;
                tRoomCreate.nRoomObserverMaxUser = 6;
                tRoomCreate.nMapType = 0;
                tRoomCreate.eGameRule = ROUNDTYPE.ROUNDTYPE_MAX;
                tRoomCreate.eWeaponType = 0;
                tRoomCreate.eItemDropType = 1;
                tRoomCreate.bBanFlash = 0;
                
                if ( tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_DEATHMATCH )
                {
                    tRoomCreate.eWinCondition = DEATHMATCHTYPE.DEATHMATCHTYPE_KILL;
                    tRoomCreate.nWinGoal = 150;
                }
                else if ( tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH )
                {
                    tRoomCreate.eWinCondition = DEATHMATCHTYPE.DEATHMATCHTYPE_NONE;
                    tRoomCreate.nWinGoal = 7;
                }
                tRoomCreate.bEliteMode = false;
                tRoomCreate.bFriendlyFire = false;
                tRoomCreate.bIsPlayingEnter = true;
                NativeUtil.strncpy(ref tRoomCreate.szRoomName, "LeagueGameRoom", MM_ROOM_NAME_MAXLENGTH);
                tRoomCreate.fTimeToRespawn = 4.0f;
            }

            var nGameRuleMaxPlayer = SF_MAX_USER_IN_ROOM;
            if (tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
                nGameRuleMaxPlayer = 8;
            
            if (tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2 ||
                tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD3)
                nGameRuleMaxPlayer = 5;

            var nMaxPlayer = tRoomCreate.nRoomObserverMaxUser + tRoomCreate.nRoomMaxUser;
            if (nMaxPlayer > nGameRuleMaxPlayer || nMaxPlayer < 2 ||
                tRoomCreate.nRoomObserverMaxUser > 14 || tRoomCreate.nRoomMaxUser > SF_MAX_USER_IN_ROOM)
            {
                CServerLog.GetLogger().info(
                    "WaitCreateRoom {0} {1}",
                    tRoomCreate.nRoomMaxUser, tRoomCreate.nRoomObserverMaxUser);
                return -1;
            }

            if (tRoomCreate.nRoomUser != 1)
            {
                CServerLog.GetLogger().info(
                    "WaitCreateRoom {0}",
                    tRoomCreate.nRoomMaxUser);
                return -1;
            }

            if (!tRoomCreate.m_bLeagueGame)
            {
                if (!CMapManager.CheckValidate(tRoomCreate.nMapType, tRoomCreate.eGameRule, tRoomCreate.eWeaponType) ||
                    !CModeManager.CheckValidate(tRoomCreate.eGameRule, tRoomCreate.nMapType,
                        tRoomCreate.eWinCondition, tRoomCreate.nWinGoal, tRoomCreate.fTimeToRespawn, tRoomCreate.bIsPlayingEnter, 
                        tRoomCreate.bIsFreeCamera, tRoomCreate.bAutoSwap))
                {
                    return nRoomID;
                }
            }
            
            for (short i = 0; i < MM_CHANNEL_MAX_ROOM; i++)
            {
                if (m_aRooms[i].nRoomID == -1)
                {
                    nRoomID = i;
                    break;
                }
            }

            if (nRoomID < 0)
            {
                return nRoomID;
            }
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                m_aRooms[nRoomID].m_aBlackListPlayers[i] = new SLOTINFO(true);
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[i] = new SLOTINFO(true);
            }

            m_aRooms[nRoomID].nRoomID = -2;
            m_aRooms[nRoomID].szRoomName = NativeUtil.BArrToStr(tRoomCreate.szRoomName);
            m_aRooms[nRoomID].szRoomPassword = tRoomCreate.szRoomPW;
            m_aRooms[nRoomID].bIsOpen = tRoomCreate.bIsOpen;
            m_aRooms[nRoomID].bIsFreeCamera = tRoomCreate.bIsFreeCamera;
            m_aRooms[nRoomID].eGameRule = tRoomCreate.eGameRule;
            m_aRooms[nRoomID].eWeaponType = tRoomCreate.eWeaponType;
            m_aRooms[nRoomID].eItemDropType = tRoomCreate.eItemDropType;
            m_aRooms[nRoomID].bEliteMode = tRoomCreate.bEliteMode;
            m_aRooms[nRoomID].bFriendlyFire = tRoomCreate.bFriendlyFire;
            m_aRooms[nRoomID].bBanFlash = tRoomCreate.bBanFlash;
            m_aRooms[nRoomID].eWinCondition = tRoomCreate.eWinCondition;
            m_aRooms[nRoomID].nWinGoal = tRoomCreate.nWinGoal;
            if (tRoomCreate.nMapType < 0)
                CServerLog.GetLogger().info("waitcreateroom Invalid MapType [{0}]", tRoomCreate.nMapType);
            
            m_aRooms[nRoomID].nMapType = tRoomCreate.nMapType;
            m_aRooms[nRoomID].nRealMapType = tRoomCreate.nMapType;
            m_aRooms[nRoomID].nRoomMaxUser = tRoomCreate.nRoomMaxUser;
            m_aRooms[nRoomID].nRoomObserverMaxUser = tRoomCreate.nRoomObserverMaxUser;
            m_aRooms[nRoomID].nRoomUser = tRoomCreate.nRoomUser;
            m_aRooms[nRoomID].bIsPlayingEnter = tRoomCreate.bIsPlayingEnter;
            m_aRooms[nRoomID].nRoomBots = 0;
            m_aRooms[nRoomID].eRoomStatus = ROOMSTATUS.ROOMSTATUS_WAITING;
            
            if (tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD2 || 
                tRoomCreate.eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD3)
            {
                m_aRooms[nRoomID].m_aGlobalRiskPlayers[0].nTeamIndex = 1;
                m_aRooms[nRoomID].nBlackListUserCnt = 0;
                m_aRooms[nRoomID].nGlobalRiskUserCnt = 1;

                m_aRooms[nRoomID].m_aGlobalRiskPlayers[0].InitHost(cContext);
            }
            else
            {
                m_aRooms[nRoomID].m_aBlackListPlayers[0].nTeamIndex = 0;
                m_aRooms[nRoomID].nBlackListUserCnt = 1;
                m_aRooms[nRoomID].nGlobalRiskUserCnt = 0;
                
                m_aRooms[nRoomID].m_aBlackListPlayers[0].InitHost(cContext);
            }

            cContext.tStatInfo.eRoomLocation = ROOMLOCATION.RL_ROOM;

            if (tRoomCreate.m_bLeagueGame)
            {
                
            }
            else
            {
                m_aRooms[nRoomID].m_szFirstTeamName = "";
                m_aRooms[nRoomID].m_szSecondTeamName = "";
            }
            m_aRooms[nRoomID].cRound = 0;
            m_aRooms[nRoomID].fTimeToRespawn = tRoomCreate.fTimeToRespawn;
            
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
            {
                m_aRooms[nRoomID].m_dwTeamEffectCount = cContext.cInven.GetTeamEffectCount((int) m_aRooms[nRoomID].eGameRule);
            }

            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIMOD)
            {
                m_aRooms[nRoomID].nChangeTeamEffectCount = (byte) m_aRooms[nRoomID].m_dwTeamEffectCount;
            }
            else
            {
                m_aRooms[nRoomID].nChangeTeamEffectCount = (byte) cContext.cInven.GetTeamEffectCount((int) ROUNDTYPE.ROUNDTYPE_AIMOD);
            }
            
            m_aRooms[nRoomID].m_dwVVIPUserCount = (uint) (cContext.cInven.HaveVVIPItem() ? 1 : 0);
            
            if (tRoomCreate.eGameRule != ROUNDTYPE.ROUNDTYPE_WAVE)
                m_aRooms[nRoomID].bWaveBalance = false;

            m_aRooms[nRoomID].sBotDifficulty = tRoomCreate.nBotDifficulty;
            m_aRooms[nRoomID].sBotWeapon = -1;
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMDEATHMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_DEATHMATCH ||
                m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_TEAMMATCH_DEATH)
            {
                m_aRooms[nRoomID].bLiveViewing = true;
            }

            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH)
            {
                for (short i = 0; i < AIBOT_TM_DEFAULT_BOT_COUNT; i++)
                {
                    AddAIBot(nRoomID, TEAM_INDEX_GLOBAL_RISK, i);
                }
            }

            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH)
            {
                for (short i = 0; i < AIBOT_TDM_DEFAULT_BOT_COUNT; i++)
                {
                    AddAIBot(nRoomID, TEAM_INDEX_GLOBAL_RISK, i);
                }
            }
            
            if (m_aRooms[nRoomID].eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
            {
                for (short i = 0; i < AIBOT_MIX_DEFAULT_BOT_COUNT_EACH_TEAM; i++)
                {
                    AddAIBot(nRoomID, TEAM_INDEX_BLACK_LIST, (short) (i + 4));
                    AddAIBot(nRoomID, TEAM_INDEX_GLOBAL_RISK, (short) (i + 4));
                }
            }

            SyncHostInfo(nRoomID);
            return nRoomID;
        }

        public ref SLOTINFO GetUserInfoInRoom(int nRoomID, int nClientKey)
        {
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aBlackListPlayers[i].nClientKey == nClientKey)
                    return ref m_aRooms[nRoomID].m_aBlackListPlayers[i];
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey >= 0 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey != 10000 &&
                    m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nClientKey == nClientKey)
                    return ref m_aRooms[nRoomID].m_aGlobalRiskPlayers[i];
            }

            return ref m_tNullSlot;
        }
        
        public ref SLOTINFO GetUserInfoInRoomByUserID(int nRoomID, long nUserID)
        {
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (m_aRooms[nRoomID].m_aBlackListPlayers[i].nUserID == nUserID)
                    return ref m_aRooms[nRoomID].m_aBlackListPlayers[i];
                
                if (m_aRooms[nRoomID].m_aGlobalRiskPlayers[i].nUserID == nUserID)
                    return ref m_aRooms[nRoomID].m_aGlobalRiskPlayers[i];
            }

            return ref m_tNullSlot;
        }

        public CRoomInfo GetRoomInfo(int nIndex)
        {
            return m_aRooms[nIndex];
        }
    }
}