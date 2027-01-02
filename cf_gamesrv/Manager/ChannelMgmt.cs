using System;
using System.Threading;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using Network.Protocol;
using Network.ProtocolStruct;

using static Network.Protocol.P_SZ;
using static Network.Protocol.MM_PK;

namespace cf_gamesrv.Manager
{
    public class CChannelMgmt : CBaseChannelMgmt
    {
        private object m_lockObj;

        public CChannelMgmt()
        {
            m_lockObj = new object();

            for (short i = 0; i < MM_CHANNEL_MAX_COUNT; i++)
            {
                SetRoomMgmt(i, m_aRoomMgmts[i]);
            }
        }

        public void SetRoomMgmt(short nChannelID, CRoomMgmt cRoomMgmt)
        {
            var cChannel = GetChannel(nChannelID);
            cChannel?.SetRoomMgmt(cRoomMgmt);
        }
        
        public bool SetRoomTitle(short nChannelID, short nRoomID, string szRoomTitle)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().SetRoomTitle(nRoomID, szRoomTitle);
            }

            return true;
        }

        public short SetFinishedGame(short nChannelID, short nRoomID, bool bKeepPlayingState)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return 99;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetFinishedGame(nRoomID, bKeepPlayingState);
            }
        }
        
        public short ChangeReadyState(short nChannelID, short nRoomID, int nClientKey, ref bool bReadyState)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return 0;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().ChangeReadyState(nRoomID, nClientKey, ref bReadyState);
            }
        }

        public short QuickJoin(short nChannelID, int nClientKey, long lUSN, ref PROTO_QUICKJOIN tProtoQuickJoin)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;

            short nReturn;
            lock (m_lockObj)
            {
                nReturn = cChannel.GetRoomMgmt().QuickJoin(nClientKey, lUSN, ref tProtoQuickJoin);
                if (nReturn >= 0)
                    cChannel.m_nLobbyUserCount--;
            }

            return nReturn;
        }
        
        public short EnterRoom(short nChannelID, short nRoomID,
            string szRoomPassword, int nClientKey, long nUSN,
            int nAutoMoveKey, bool bLeagueGame, uint dwLeagueIndex, uint dwTeamIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;

            short nReturn;
            lock (m_lockObj)
            {
                nReturn = cChannel.GetRoomMgmt().EnterRoom(nRoomID, 
                    szRoomPassword, nClientKey, nUSN, nAutoMoveKey, bLeagueGame, dwLeagueIndex, dwTeamIndex);
                if (nReturn >= 0)
                    cChannel.m_nLobbyUserCount--;
            }

            return nReturn;
        }
        
        public void CopyUserStatInfo(short nChannelID, short nRoomID,
            int nStartTime, string szStartDate, bool bJoinGame, string szTeam, int nClientKey)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().CopyUserStatInfo(nRoomID, nStartTime, szStartDate, bJoinGame, szTeam, nClientKey);
            }
        }
        
        public bool SetLocked(short nChannelID, short nRoomID, int nIndex, bool bLocked)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetLocked(nRoomID, nIndex, bLocked);
            }
        }
        
        public bool SetPlay(short nChannelID, short nRoomID, int nClientKey, bool bPlay, bool bMakeStartDate, 
            out int nStartTime, out string szStartDate)
        {
            nStartTime = 0;
            szStartDate = null;
            
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetPlay(nRoomID, nClientKey, bPlay, bMakeStartDate,
                    out nStartTime, out szStartDate);
            }
        }

        public bool SetForceReadyPlay(short nChannelID, short nRoomID, int nClientKey, bool bReady)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetForceReadyPlay(nRoomID, nClientKey, bReady);
            }
        }

        public bool IsAIQuitUser(short nChannelID, short nRoomID, long lUSN)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().IsAIQuitUser(nRoomID, lUSN);
            }
        }

        public int AddBanUser(short nChannelID, short nRoomID, long lUSN)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().AddBanUser(nRoomID, lUSN);
            }
        }
        
        public bool AmIBanned(short nChannelID, short nRoomID, long lUSN)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().AmIBanned(nRoomID, lUSN);
            }
        }

        public short ChangeSetting(short nChannelID, short nRoomID, 
            ref PROTO_MM_ROOMSETTING_CHANGE tRoomSettingChange)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().ChangeSetting(nRoomID, ref tRoomSettingChange);
            }
        }

        public bool SetRoomGameServerManagerKey(short nChannelID, short nRoomID,
            short nGsmKey, uint dwGsmKeyIp)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetRoomGameServerManagerKey(nRoomID, nGsmKey, dwGsmKeyIp);
            }
        }
        
        public void SetRealMapType(short nChannelID, short nRoomID, short nRealMapType)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().SetRealMapType(nRoomID, nRealMapType);
            }
        }
        
        public void RecoveryMapType(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().RecoveryMapType(nRoomID);
            }
        }

        public void ResetQulifyHostInfo(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().ResetQulifyHostInfo(nRoomID);
            }
        }

        public bool IsAllReady(short nChannelID, short nRoomID, ROOMSTATUS eRoomStatus)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().IsAllReady(nRoomID, eRoomStatus);
            }
        }
        
        public short SetStartGame(short nChannelID, short nRoomID, string szStartDate, int nStartSeq)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -2;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetStartGame(nRoomID, szStartDate, nStartSeq);
            }
        }   
        
        public bool SetRoomNoEnter(short nChannelID, short nRoomID, bool bRoomNoEnter)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetRoomNoEnter(nRoomID, bRoomNoEnter);
            }
        }
        
        public void SetRecvedHostResult(short nChannelID, short nRoomID, bool bRecvedHostResult)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().SetRecvedHostResult(nRoomID, bRecvedHostResult);
            }
        }

        public bool GetRecvedHostResult(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetRecvedHostResult(nRoomID);
            }
        }

        public bool GetIsLoading(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            { 
                return cChannel.GetRoomMgmt().GetIsLoading(nRoomID);
            }
        }
        
        public void SetIsLoading(short nChannelID, short nRoomID, bool bLoading)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().SetIsLoading(nRoomID, bLoading);
            }
        }
        
        public short GetMapType(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetMapType(nRoomID);
            }
        }
        
        public short GetRealMapType(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetRealMapType(nRoomID);
            }
        }
        
        public short GetHostTeam(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetHostTeam(nRoomID);
            }
        }
        
        public short GetHostIndex(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetHostIndex(nRoomID);
            }
        }
        
        public int GetHostKey(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetHostKey(nRoomID);
            }
        }

        public void SyncHostInfo(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;

            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().SyncHostInfo(nRoomID);
            }
        }

        public bool SetRoomGameServerInfo(short nChannelID, short nRoomID, uint gameAddr, uint gamePort)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetRoomGameServerInfo(nRoomID, gameAddr, gamePort);
            }
        }
        
        public int GetChannelUserCount(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_nUserCount ?? 0;
        }
        
        public int GetChannelLobbyUserCount(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_nLobbyUserCount ?? 0;
        }
        
        public short GetChannelID(short nChannelID)
        {
            return GetChannel(nChannelID)?.m_nChannelID ?? 0;
        }
        
        public int GetChannelRoomCount(short nChannelID)
        {
            return GetChannel(nChannelID)?.GetRoomMgmt().m_nCurrentRoom ?? 0;
        }
        
        public int GetClientKey(short nChannelID, int nIndex)
        {
            return GetChannel(nChannelID)?.m_aUsers[nIndex]?.nClientKey ?? -1;
        }
        
        public int GetClientKeyInRoom(short nChannelID, short nRoomID, int nIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetClientKeyInRoom(nRoomID, nIndex);
            }
        }
        
        public CMMUserContext GetClientSocketContext(short nChannelID, int nIndex)
        {
            return GetChannel(nChannelID)?.m_aUsers[nIndex];
        }

        public bool SetRoomCSModeFlag(short nChannelID, short nRoomID, bool bCSModeFlag)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().SetRoomCSModeFlag(nRoomID, bCSModeFlag);
            }
        }

        public void MoveUserInfoToNewSlot(short nChannelID, short nRoomID, 
            byte nPrevTeamIndex, byte nNewTeamIndex, int nPrevSlotIndex, int nNewSlotIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;
            
            lock (m_lockObj)
            {
                cChannel.GetRoomMgmt().MoveUserInfoToNewSlot(nRoomID, nPrevTeamIndex, nNewTeamIndex, nPrevSlotIndex, nNewSlotIndex);
            }
        }

        public int GetBossIndex(short nChannelID, short nRoomID, ref byte iTeamIndex, ref int iBossIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetBossIndex(nRoomID, ref iTeamIndex, ref iBossIndex);
            }
        }
        
        public int GetBossClientKey(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetBossClientKey(nRoomID);
            }
        }

        public int GetRoomWaitUserClientKeyAndBossState(short nChannelID, short nRoomID, out int[] aClientKeys, out bool[] aBossStates)
        {
            aClientKeys = null;
            aBossStates = null;
            
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return 0;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetRoomWaitUserClientKeyAndBossState(nRoomID, out aClientKeys, out aBossStates);
            }
        }

        public short GetTeamIndex(short nChannelID, short nRoomID, int nClientKey)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return 0;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetTeamIndex(nRoomID, nClientKey);
            }
        }
        
        public bool GetObserverState(CMMUserContext cContext, short nChannelID, short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().GetObserverState(cContext, nRoomID, nTeamIndex, nSlotIndex);
            }
        }

        public short AddBot(short nChannelID, short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().AddBot(nRoomID, nTeamIndex, nSlotIndex);
            }
        }
        
        public short AddAIBot(short nChannelID, short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().AddAIBot(nRoomID, nTeamIndex, nSlotIndex);
            }
        }
        
        public short RemoveBot(short nChannelID, short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -2;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().RemoveBot(nRoomID, nTeamIndex, nSlotIndex);
            }
        }

        public short ChangeTeam(CMMUserContext cContext, short nChannelID, short nRoomID, short nTeamIndex, short nSlotIndex)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;
            
            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().ChangeTeam(cContext, nRoomID, nTeamIndex, nSlotIndex);
            }
        }
        
        public int EnterChannel(CMMUserContext cContext, short nChannelID)
        {
            if (GetChannelUserCount(nChannelID) >= MM_CHANNEL_MAX_USER)
            {
                CServerLog.GetLogger().info(
                    "[CLAN_CHECK]<iKey : {0}> if( GetChannelUserCount(nChannelID) >= MM_CHANNEL_MAX_USER  ) : ChannelUserCount : {1}",
                    cContext.nClientKey, GetChannelUserCount(nChannelID));
                return -1;
            }
            
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;

            int nReturn;
            lock (m_lockObj)
            {
                for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
                {
                    if (cChannel.m_aUsers[i] == null)
                    {
                        cChannel.m_aUsers[i] = cContext;
                        cChannel.m_nUserCount++;
                        cChannel.m_nLobbyUserCount++;
                        break;
                    }
                }
                
                nReturn = cChannel.m_nUserCount;
            }
            
            if (nReturn == 0)
            {
                CServerLog.GetLogger().error("[CLAN_CHECK]<iKey : {0}> if( nReturn == 0 )", cContext.nClientKey);
                return -1;
            }
                
            return nReturn;
        }
        
        public int RealCreateRoom(CMMUserContext cContext, short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;

            int nReturn;
            lock (m_lockObj)
            {
                cChannel.m_nLobbyUserCount--;
                nReturn = cChannel.GetRoomMgmt().RealCreateRoom(nRoomID);
            }

            return nReturn;
        }
        
        public int LeaveChannel(CMMUserContext cContext, short nChannelID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -1;

            var nReturn = -1;
            lock (m_lockObj)
            {
                for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
                {
                    if (cChannel.m_aUsers[i] == cContext)
                    {
                        cChannel.m_aUsers[i] = null;
                        cChannel.m_nUserCount--;
                        cChannel.m_nLobbyUserCount--;
                        nReturn = i;
                        break;
                    }
                }
            }

            return nReturn;
        }

        public int LeaveRoom(short nChannelID, short nRoomID, int nClientKey, 
            out bool bForceFinishedGame, out GAMESERVER_INFO tGameServerInfo)
        {
            var cChannel = GetChannel(nChannelID);

            int nReturn;
            lock (m_lockObj)
            {
                nReturn = cChannel.GetRoomMgmt().LeaveRoom(nRoomID, nClientKey, out bForceFinishedGame, out tGameServerInfo);
                if (nReturn != -2)
                    cChannel.m_nLobbyUserCount++;
            }

            return nReturn;
        }
        
        public short WaitCreateRoom(short nChannelID, CMMUserContext cContext, ref PROTO_MM_ROOMCREATE tRoomCreate)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -10;

            return cChannel.GetRoomMgmt().WaitCreateRoom(cContext, ref tRoomCreate);
        }

        public CRoomInfo GetRoomInfo(short nChannelID, short nRoomID)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return null;
            if (nRoomID < 0 || nRoomID > MM_CHANNEL_MAX_ROOM) return null;

            return cChannel.GetRoomMgmt().GetRoomInfo(nRoomID);
        }
        
        public ref SLOTINFO GetUserInfoInRoom(short nChannelID, int nRoomID, int nClientKey)
        {
            var cChannel = GetChannel(nChannelID);

            lock (m_lockObj)
            {
                return ref cChannel.GetRoomMgmt().GetUserInfoInRoom(nRoomID, nClientKey);
            }
        }
        
        public ref SLOTINFO GetUserInfoInRoomByUserID(short nChannelID, int nRoomID, long nUserID)
        {
            var cChannel = GetChannel(nChannelID);

            lock (m_lockObj)
            {
                return ref cChannel.GetRoomMgmt().GetUserInfoInRoomByUserID(nRoomID, nUserID);
            }
        }

        public short ChangeObserverData(short nChannelID, short nRoomID, int nClientKey, PROTO_CHANGE_OBSERVER tChangeObserver)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return -3;

            lock (m_lockObj)
            {
                return cChannel.GetRoomMgmt().ChangeObserverData(nRoomID, nClientKey, tChangeObserver);
            }
        }

        public void CopyToProtoRoomList(short nChannelID, short nRoomID, ref PROTO_MM_ROOMLIST tProtoRoomList)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return;

            lock (m_lockObj)
            {
                var cRoomInfo = GetRoomInfo(nChannelID, nRoomID);
            
                tProtoRoomList.nRoomID = cRoomInfo.nRoomID;
                tProtoRoomList.bIsOpen = cRoomInfo.bIsOpen;
                tProtoRoomList.bIsFreeCamera = cRoomInfo.bIsFreeCamera;
                tProtoRoomList.eRoomGameRule = cRoomInfo.eGameRule;
                tProtoRoomList.bEliteMode = cRoomInfo.bEliteMode;
                tProtoRoomList.bFriendlyFire = cRoomInfo.bFriendlyFire;
                tProtoRoomList.eWeaponType = cRoomInfo.eWeaponType;
                tProtoRoomList.eItemDropType = cRoomInfo.eItemDropType;
                tProtoRoomList.eRoomStatus = cRoomInfo.eRoomStatus;
                tProtoRoomList.nMapType = cRoomInfo.nMapType;
                tProtoRoomList.nRoomMaxUser = cRoomInfo.nRoomMaxUser;
                tProtoRoomList.nRoomObserverMaxUser = cRoomInfo.nRoomObserverMaxUser;
                tProtoRoomList.nRoomUser = cRoomInfo.nRoomUser;

                var nBossClientKey = cChannel.GetRoomMgmt().GetBossClientKey(nRoomID);
                if (nBossClientKey >= 0)
                {
                    var cBossContext = CMainServer.GetNetworkManager().GetSocketContext(nBossClientKey);

                    tProtoRoomList.tClan = cBossContext.tStatInfo.tClanInfo;
                    tProtoRoomList.nBossNameColorIndex = (byte) cBossContext.tStatInfo.m_eNameColor;
                    tProtoRoomList.szBossName = cBossContext.tStatInfo.szCallName;
                    tProtoRoomList.nRankingLevel = cBossContext.tStatInfo.nLevel;
                    tProtoRoomList.wFameGrade =
                        FameSystem.GetInstance().GetFameGrade(cBossContext.tStatInfo.nUserID, cBossContext.tStatInfo.nLevel);
                    tProtoRoomList.eBossManners = cBossContext.tStatInfo.eManners;

    #if USE_CFVIP_SYSTEM
                    tProtoRoomList.bSpecialUser = cBossContext.tStatInfo.bSpecialUser;
                    tProtoRoomList.bSpecialUserLevel = cBossContext.tStatInfo.byVIPLevel;
                    tProtoRoomList.bGreenCommunityUser = cBossContext.tStatInfo.bGreenCommunityUser;
    #endif
                }
                else
                {
                    tProtoRoomList.szBossName = "******";
                    tProtoRoomList.nRankingLevel = 0;
                    tProtoRoomList.wFameGrade = 0;
                    tProtoRoomList.eBossManners = USERMANNERS.USERMANNERS_DEFAULT;
                }
                
                tProtoRoomList.nRoomHostPing = cRoomInfo.nRoomHostPing;
                tProtoRoomList.eWinCondition = cRoomInfo.eWinCondition;
                tProtoRoomList.nWinGoal = cRoomInfo.nWinGoal;
                tProtoRoomList.nRoomBots = cRoomInfo.nRoomBots;
                tProtoRoomList.bIsPlayingEnter = cRoomInfo.bIsPlayingEnter;
                NativeUtil.strncpy(
                    ref tProtoRoomList.szRoomName,
                    cRoomInfo.szRoomName, MM_ROOM_NAME_MAXLENGTH);
                tProtoRoomList.tRound = cRoomInfo.cRound;
                tProtoRoomList.m_dwVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;
                tProtoRoomList.m_bLeagueGameRoom = cRoomInfo.bLeagueGameRoom;
                tProtoRoomList.bWaveBalance = cRoomInfo.bWaveBalance;
                tProtoRoomList.sBotDifficulty = cRoomInfo.sBotDifficulty;
                tProtoRoomList.bExtensionPack = cRoomInfo.bExtensionPack;
                tProtoRoomList.bNewObserver = cRoomInfo.bLiveViewing;
                tProtoRoomList.bNewObserverViewable = cRoomInfo.bStarted;
                tProtoRoomList.bTigMatch = cRoomInfo.bTigMatch;
            }
        }
        
        public short CopyRoomList(short nChannelID, ref PROTO_MM_ROOMLIST_RESULT tRoomListRet)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return 0;

            short nListCount = 0;
            var nRoomCount = cChannel.GetRoomMgmt().m_nCurrentRoom;
            if (nRoomCount > 0)
            {
                for (short i = 0; i < MM_CHANNEL_MAX_ROOM; i++)
                {
                    var cRoomInfo = cChannel.GetRoomMgmt().GetRoomInfo(i);
                    if (cRoomInfo.nRoomID == -1 || cRoomInfo.nRoomID == -2 || cRoomInfo.nRoomID == -3)
                        continue;
                    
                    if (cRoomInfo.nRoomUser == 0)
                    {
                        nRoomCount--;
                        continue;
                    }

                    tRoomListRet.pProtoRoomList[nListCount].nRoomID = cRoomInfo.nRoomID;
                    tRoomListRet.pProtoRoomList[nListCount].bIsOpen = cRoomInfo.bIsOpen;
                    tRoomListRet.pProtoRoomList[nListCount].bIsFreeCamera = cRoomInfo.bIsFreeCamera;
                    tRoomListRet.pProtoRoomList[nListCount].eRoomGameRule = cRoomInfo.eGameRule;
                    tRoomListRet.pProtoRoomList[nListCount].bEliteMode = cRoomInfo.bEliteMode;
                    tRoomListRet.pProtoRoomList[nListCount].bFriendlyFire = cRoomInfo.bFriendlyFire;
                    tRoomListRet.pProtoRoomList[nListCount].eWeaponType = cRoomInfo.eWeaponType;
                    tRoomListRet.pProtoRoomList[nListCount].eItemDropType = cRoomInfo.eItemDropType;
                    tRoomListRet.pProtoRoomList[nListCount].eRoomStatus = cRoomInfo.eRoomStatus;
                    tRoomListRet.pProtoRoomList[nListCount].nRoomMaxUser = cRoomInfo.nRoomMaxUser;
                    tRoomListRet.pProtoRoomList[nListCount].nRoomObserverMaxUser = cRoomInfo.nRoomObserverMaxUser;
                    tRoomListRet.pProtoRoomList[nListCount].nRoomUser = cRoomInfo.nRoomUser;
                    tRoomListRet.pProtoRoomList[nListCount].nMapType = cRoomInfo.nMapType;
                    tRoomListRet.pProtoRoomList[nListCount].tRound = cRoomInfo.cRound;
                    
                    var nBossClientKey = cChannel.GetRoomMgmt().GetBossClientKey(i);
                    if (nBossClientKey >= 0)
                    {
                        var cBossContext = CMainServer.GetNetworkManager().GetSocketContext(nBossClientKey);
                        
                        tRoomListRet.pProtoRoomList[nListCount].tClan = cBossContext.tStatInfo.tClanInfo;
                        tRoomListRet.pProtoRoomList[nListCount].nBossNameColorIndex =
                            (byte) cBossContext.tStatInfo.m_eNameColor;
                        tRoomListRet.pProtoRoomList[nListCount].szBossName = cBossContext.tStatInfo.szCallName;
                        tRoomListRet.pProtoRoomList[nListCount].nRankingLevel = cBossContext.tStatInfo.nLevel;
                        tRoomListRet.pProtoRoomList[nListCount].wFameGrade = 
                            FameSystem.GetInstance().GetFameGrade(cBossContext.tStatInfo.nUserID, cBossContext.tStatInfo.nLevel);
                        tRoomListRet.pProtoRoomList[nListCount].eBossManners = cBossContext.tStatInfo.eManners;

#if USE_CFVIP_SYSTEM
                        tRoomListRet.pProtoRoomList[nListCount].bSpecialUser = cBossContext.tStatInfo.bSpecialUser;
                        tRoomListRet.pProtoRoomList[nListCount].bSpecialUserLevel = cBossContext.tStatInfo.byVIPLevel;
                        tRoomListRet.pProtoRoomList[nListCount].bGreenCommunityUser = cBossContext.tStatInfo.bGreenCommunityUser;
#endif
                    }
                    else
                    {
                        tRoomListRet.pProtoRoomList[nListCount].szBossName = "*****";
                        tRoomListRet.pProtoRoomList[nListCount].nRankingLevel = 0;
                        tRoomListRet.pProtoRoomList[nListCount].wFameGrade = 0;
                        tRoomListRet.pProtoRoomList[nListCount].eBossManners = USERMANNERS.USERMANNERS_DEFAULT;
                    }
                    
                    tRoomListRet.pProtoRoomList[nListCount].nRoomHostPing = cRoomInfo.nRoomHostPing;
                    tRoomListRet.pProtoRoomList[nListCount].eWinCondition = cRoomInfo.eWinCondition;
                    tRoomListRet.pProtoRoomList[nListCount].nWinGoal = cRoomInfo.nWinGoal;
                    NativeUtil.strncpy(
                        ref tRoomListRet.pProtoRoomList[nListCount].szRoomName,
                        cRoomInfo.szRoomName, MM_ROOM_NAME_MAXLENGTH);
                    tRoomListRet.pProtoRoomList[nListCount].bIsPlayingEnter = cRoomInfo.bIsPlayingEnter;
                    tRoomListRet.pProtoRoomList[nListCount].nRoomBots = cRoomInfo.nRoomBots;
                    tRoomListRet.pProtoRoomList[nListCount].m_dwVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;
                    tRoomListRet.pProtoRoomList[nListCount].m_bLeagueGameRoom = cRoomInfo.bLeagueGameRoom;
                    tRoomListRet.pProtoRoomList[nListCount].bWaveBalance = cRoomInfo.bWaveBalance;
                    tRoomListRet.pProtoRoomList[nListCount].sBotDifficulty = cRoomInfo.sBotDifficulty;
                    tRoomListRet.pProtoRoomList[nListCount].bExtensionPack = cRoomInfo.bExtensionPack;
                    tRoomListRet.pProtoRoomList[nListCount].bTigMatch = cRoomInfo.bTigMatch;
                    tRoomListRet.pProtoRoomList[nListCount].bNewObserver = cRoomInfo.bLiveViewing;
                    tRoomListRet.pProtoRoomList[nListCount].bNewObserverViewable = cRoomInfo.bStarted;
                    
                    if (tRoomListRet.pProtoRoomList[nListCount].eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING &&
                         cRoomInfo.nRoomUser < cRoomInfo.nRoomObserverMaxUser + cRoomInfo.nRoomMaxUser )
                    {
                        tRoomListRet.pProtoRoomList[nListCount].eRoomStatus = ROOMSTATUS.ROOMSTATUS_PLAYING_P_ENTER;
                    }
                    
                    nListCount++;
                }
            }
            
            return nListCount;
        }

        // 1.0 PROTO_MM_ROOMLIST is a 0xC4-byte packed record and the field order
        // differs from the 3.0 struct in MM_PK, so the 1.0 list is packed by hand.
        // Offsets are the ones CChannelMgmt::CopyRoomList writes in the original
        // cf_gamesrv.exe (0x4bff30).
        public const int MM_ROOMLIST_10_ENTRY_SIZE = 0xC4;
        private const int MM_ROOMLIST_10_HEADER_SIZE = 8;

        public short CopyRoomList10(short nChannelID, byte[] tRoomListData)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return 0;

            short nListCount = 0;
            lock (m_lockObj)
            {
                if (cChannel.GetRoomMgmt().m_nCurrentRoom <= 0) return 0;

                for (short i = 0; i < MM_CHANNEL_MAX_ROOM; i++)
                {
                    var cRoomInfo = cChannel.GetRoomMgmt().GetRoomInfo(i);
                    if (cRoomInfo.nRoomID == -1 || cRoomInfo.nRoomID == -2 || cRoomInfo.nRoomID == -3)
                        continue;

                    if (cRoomInfo.nRoomUser == 0) continue;

                    var tEntry = MM_ROOMLIST_10_HEADER_SIZE + nListCount * MM_ROOMLIST_10_ENTRY_SIZE;
                    PackRoomEntry10(tRoomListData, tEntry, cRoomInfo, i, cChannel.GetRoomMgmt());

                    nListCount++;
                }
            }

            return nListCount;
        }

        // The channel-room change carries a single room record, so the 0xC4-byte
        // entry is packed exactly like in the list. Returns false when the room is
        // gone (an invalid channel or room id) and nothing must be sent.
        public bool CopyRoomEntry10(short nChannelID, short nRoomID, byte[] tEntryData, int nOffset)
        {
            var cChannel = GetChannel(nChannelID);
            if (cChannel == null) return false;

            lock (m_lockObj)
            {
                var cRoomInfo = cChannel.GetRoomMgmt().GetRoomInfo(nRoomID);
                if (cRoomInfo == null) return false;

                PackRoomEntry10(tEntryData, nOffset, cRoomInfo, nRoomID, cChannel.GetRoomMgmt());
                return true;
            }
        }

        private static void PackRoomEntry10(byte[] buff, int offset, CRoomInfo cRoomInfo,
            short nRoomID, CRoomMgmt cRoomMgmt)
        {
            WriteInt16(buff, offset + 0x00, cRoomInfo.nRoomID);
            buff[offset + 0x02] = (byte) (cRoomInfo.bIsOpen ? 1 : 0);
            buff[offset + 0x03] = (byte) (cRoomInfo.bIsFreeCamera ? 1 : 0);
            WriteInt32(buff, offset + 0x04, (int) cRoomInfo.eGameRule);
            buff[offset + 0x08] = cRoomInfo.eWeaponType;
            buff[offset + 0x09] = cRoomInfo.eItemDropType;
            WriteInt32(buff, offset + 0x20, (int) cRoomInfo.eRoomStatus);
            WriteInt16(buff, offset + 0x1A, cRoomInfo.nRoomMaxUser);
            WriteInt16(buff, offset + 0x1C, cRoomInfo.nRoomObserverMaxUser);
            WriteInt16(buff, offset + 0x18, cRoomInfo.nRoomUser);
            WriteInt16(buff, offset + 0x16, cRoomInfo.nMapType);
            buff[offset + 0x14] = (byte) (cRoomInfo.bEliteMode ? 1 : 0);
            buff[offset + 0x15] = (byte) (cRoomInfo.bFriendlyFire ? 1 : 0);

            // A boss slot can point at a key that has no socket any more (a bot, or a
            // client that dropped), and the room list must not die over it.
            CMMUserContext cBossContext = null;
            var nBossClientKey = cRoomMgmt.GetBossClientKey(nRoomID);
            if (nBossClientKey >= 0)
                cBossContext = CMainServer.GetNetworkManager().GetSocketContext(nBossClientKey);

            if (cBossContext != null)
            {
                WriteClanInfo10(buff, offset + 0x24, cBossContext.tStatInfo.tClanInfo);
                buff[offset + 0x1E] = (byte) cBossContext.tStatInfo.m_eNameColor;
                WriteFixedString10(buff, offset + 0x46, 13, cBossContext.tStatInfo.szCallName);
                WriteInt32(buff, offset + 0x54, (int) cBossContext.tStatInfo.eManners);
                WriteInt32(buff, offset + 0x58, cBossContext.tStatInfo.nLevel);
            }
            else
            {
                WriteFixedString10(buff, offset + 0x46, 13, "*****");
                WriteInt32(buff, offset + 0x54, (int) USERMANNERS.USERMANNERS_DEFAULT);
            }

            WriteInt16(buff, offset + 0x0A, cRoomInfo.nRoomHostPing);
            WriteInt32(buff, offset + 0x0C, (int) cRoomInfo.eWinCondition);
            WriteInt32(buff, offset + 0x10, cRoomInfo.nWinGoal);
            WriteFixedString10(buff, offset + 0x5C, 0x50, cRoomInfo.szRoomName);
            buff[offset + 0xAC] = (byte) (cRoomInfo.bIsPlayingEnter ? 1 : 0);
            WriteInt16(buff, offset + 0xAE, cRoomInfo.nRoomBots);

            // The original only flips a PLAYING room into the
            // "playing, but you can still enter" state.
            if (cRoomInfo.eRoomStatus == ROOMSTATUS.ROOMSTATUS_PLAYING &&
                cRoomInfo.nRoomUser < cRoomInfo.nRoomMaxUser + cRoomInfo.nRoomObserverMaxUser)
            {
                WriteInt32(buff, offset + 0x20, (int) ROOMSTATUS.ROOMSTATUS_PLAYING_P_ENTER);
            }
        }

        private static void WriteInt32(byte[] buff, int offset, int value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 4);
        }

        private static void WriteInt16(byte[] buff, int offset, short value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 2);
        }

        private static void WriteFixedString10(byte[] buff, int offset, int size, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            var aBytes = Global.Encoding.GetBytes(value);
            Array.Copy(aBytes, 0, buff, offset, Math.Min(aBytes.Length, size - 1));
        }

        // PROTO_MYCLANINFO in 1.0 is the 26-byte clan name followed by the four
        // mark layers, which is what the original memcpy's into the room entry.
        public static void WriteClanInfo10(byte[] buff, int offset, PROTO_MYCLANINFO tClan)
        {
            if (tClan.aszClanName != null)
            {
                Array.Copy(tClan.aszClanName, 0, buff, offset,
                    Math.Min(tClan.aszClanName.Length, SF_MAX_CLAN_NAME_LENGTH));
            }

            WriteInt16(buff, offset + SF_MAX_CLAN_NAME_LENGTH + 0x00, (short) tClan.tClanMarkInfo.wMarkBGLayer);
            WriteInt16(buff, offset + SF_MAX_CLAN_NAME_LENGTH + 0x02, (short) tClan.tClanMarkInfo.wMarkOutLineLayer);
            WriteInt16(buff, offset + SF_MAX_CLAN_NAME_LENGTH + 0x04, (short) tClan.tClanMarkInfo.wMarkSymbolLayer);
            WriteInt16(buff, offset + SF_MAX_CLAN_NAME_LENGTH + 0x06, (short) tClan.tClanMarkInfo.wMarkEventLayer);
        }

        // 1.0 PROTO_CHANNEL_USERLIST is 0x54 bytes with the compiler's natural
        // alignment (the name at +0x2E is followed by 3 padding bytes before the
        // first int). Offsets are the ones the channel-userlist handler writes
        // at 0x4c697e.
        public const int MM_CHANNEL_USERLIST_10_ENTRY_SIZE = 0x54;

        public static void PackChannelUser10(byte[] buff, int offset, CMMUserContext cUserContext)
        {
            WriteInt32(buff, offset + 0x04, cUserContext.nClientKey);
            WriteInt32(buff, offset + 0x08, cUserContext.tStatInfo.nUserID);
            PackChannelUserChange10(buff, offset, cUserContext);
        }

        // 1.0 CHANGE_CHANNELUSER_LIST is a 0x58-byte payload: an int action followed by
        // the same 0x54-byte channel user record, but the original sender (0x45fc40)
        // leaves the slot key and user id zeroed and fills the rest from the user
        // itself.
        public const int CHANNEL_USER_CHANGE_10_SIZE = 0x58;

        public static void PackChannelUserChange10(byte[] buff, int offset, CMMUserContext cUserContext)
        {
            var tStat = cUserContext.tStatInfo;

            WriteInt32(buff, offset + 0x00, tStat.nLevel);
            WriteClanInfo10(buff, offset + 0x0C, tStat.tClanInfo);
            WriteFixedString10(buff, offset + 0x2E, SF_MAX_CHARACTER_NAME_LENGTH, tStat.szCallName);
            WriteInt32(buff, offset + 0x3C, tStat.m_nNameCardIndex1);
            WriteInt32(buff, offset + 0x40, tStat.m_nNameCardIndex2);
            WriteInt32(buff, offset + 0x44, tStat.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind);
            WriteInt32(buff, offset + 0x48, tStat.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel);
            WriteInt32(buff, offset + 0x4C, (int) tStat.m_eNameColor);
        }
    }
}