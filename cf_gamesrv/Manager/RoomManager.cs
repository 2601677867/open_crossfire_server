using System;
using System.Threading;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.SharedFolder;

namespace cf_gamesrv.Manager
{
    public static class CRoomManager
    {
        private static volatile int sm_nMemberSeq = 0;

        private static bool __IsOneTeamMode(ROUNDTYPE eMode)
        {
            if (eMode == ROUNDTYPE.ROUNDTYPE_AIMOD ||
                eMode == ROUNDTYPE.ROUNDTYPE_AIMOD2 ||
                eMode == ROUNDTYPE.ROUNDTYPE_AIMOD3)
            {
                return true;
            }
            
            return false;
        }

        public static int GetNextMemberSeq()
        {
            return Interlocked.Increment(ref sm_nMemberSeq);
        }

        public static bool IsOneTeamMode(int nChannelID, int nRoomID)
        {
            return __IsOneTeamMode(CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType);
        }
        
        public static bool RequireCheckBalance(int nChannelID, int nRoomID)
        {
            return
                !(CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_NANO ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_NANO3 ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_NANO4 ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_NANO5 ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_NANO6 ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_GUESSME_MODE ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_BOSS_BATTLE ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_KINGS_DEATHMATCH ||
                  CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_SHEEP_MODE ||
                  __IsOneTeamMode(CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType));
        }
        
        public static bool IsSimMode(int nChannelID, int nRoomID)
        {
            return
                CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH ||
                CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH;
        }
        
        public static bool IsRealSimMode(int nChannelID, int nRoomID)
        {
            return
                CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX ||
                CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH ||
                CSharedVariable.Channels[nChannelID].Rooms[nRoomID].m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH;
        }
        
        public static (int eResult, short nRoomID) CreateRoom(CMMUserContext pHost, 
            ROUNDTYPE eMode, byte nMatchType, byte nRestriction, int nObjective,
            int nMatchGoal, byte nAllowIntrusion, float fRespawnTime, short nRoomMaxPlayer,
            short nMaxPlayerCount, short nObservers,  byte nView, short nMapIndex, bool bPassword,
            string sPassword, string sRoomName, short nBotDifficulty,
            byte nC4InstallationOption, byte nExtensionPack, byte nAutoSwap)
        {
            try
            {
                /*if (!CMapManager.CheckValidate(nMapIndex, eMode, nMatchType) ||
                    !CModeManager.CheckValidate(eMode, nMapIndex,
                        nObjective, nMatchGoal, fRespawnTime, nAllowIntrusion, nView, nAutoSwap))
                {
                    return (2, -1);
                }*/
                
                // check special setting
                if (nBotDifficulty != -1 && nBotDifficulty != 1 && nBotDifficulty != 2 && nBotDifficulty != 3
                    && nBotDifficulty != 4 && nBotDifficulty != 5)
                {
                    return (2, -1);
                }
            
                if ((eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH || eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH)
                    && nMaxPlayerCount != 4 && nMaxPlayerCount != 5 && nMaxPlayerCount != 6
                    && nMaxPlayerCount != 7 && nMaxPlayerCount != 8)
                {
                    return (2, -1);
                }
            
                if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX
                    && nMaxPlayerCount != 4 && nMaxPlayerCount != 6 && nMaxPlayerCount != 8)
                {
                    return (2, -1);
                }
                
                if (eMode == ROUNDTYPE.ROUNDTYPE_LIGHT_TEAMMATCH ||
                    eMode == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                    eMode == ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING)
                {
                    nAutoSwap = (byte) (nAutoSwap == 1 ? 1 : 0);
                    //if (nAutoSwap != 0 && nAutoSwap != 1) // check auto swap
                    //{
                    //    return (2, -1);
                    //}
                }
                else // not specific teammatch, no auto swap
                {
                    nAutoSwap = 0;
                }
                
                var nChannelID = pHost.tStatInfo.nChannelID;
                var nRoomID = __GetFreeRoomID(nChannelID);
                if (nRoomID == -1) return (1, -1);
                
                pHost.tStatInfo.nRoomMemberSeq = GetNextMemberSeq();
                //pHost.iPlayer.bPrepared = true;

                var pRoomInfo = new CRoom(eMode, nMatchType, nRestriction, nObjective,
                    nMatchGoal, nAllowIntrusion, fRespawnTime, nRoomMaxPlayer, nMaxPlayerCount, nObservers, nView,
                    nMapIndex, bPassword, sPassword, sRoomName, nBotDifficulty,
                    nC4InstallationOption, nExtensionPack, nAutoSwap);
                if (__IsOneTeamMode(eMode))
                {
                    pHost.tStatInfo.nTeamIndex = 1;
                    pHost.tStatInfo.nSlotIndex = 0;
                    pRoomInfo.m_gPlayers[(pRoomInfo.m_nRoomMaxPlayer / 2)] = pHost; // Global Risk
                }
                else
                {
                    pHost.tStatInfo.nTeamIndex = 0;
                    pHost.tStatInfo.nSlotIndex = 0;
                    pRoomInfo.m_gPlayers[0] = pHost;
                }
                pRoomInfo.m_pHost = pHost;
                pRoomInfo.m_nCurrentPlayerCount = 1;
                
                pRoomInfo.m_aUserVVIPItems[0] = new VVIP_ITEM[P_SZ.MAX_VVIP_ITEM_NUM];

                var nBotCount = 0;
                if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH)
                {
                    nBotCount = 4;
                }
                else if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH)
                {
                    nBotCount = 5;
                }
                else if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
                {
                    for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
                    {
                        var nTeamIndex = (byte) (i / (pRoomInfo.m_nRoomMaxPlayer / 2));
                        var nSlotIndex = (byte) (i >= (pRoomInfo.m_nRoomMaxPlayer / 2) ? i - (pRoomInfo.m_nRoomMaxPlayer / 2) : i);

                        if (!(nSlotIndex >= 4)) continue;

                        var pBotToken = new CMMUserContext {tStatInfo = {nUserID = -1}};

                        pRoomInfo.m_gPlayers[nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2) + nSlotIndex] = pBotToken;
                        //pRoomInfo.m_nCurrentPlayerCount++;
                        pRoomInfo.m_nBotCount++;
                    }
                }

                for (short i = 0; i < nBotCount; i++)
                {
                    var pBotToken = new CMMUserContext {tStatInfo = {nUserID = -1}};
                    
                    pRoomInfo.m_gPlayers[1 * (pRoomInfo.m_nRoomMaxPlayer / 2) + i] = pBotToken;
                    //pRoomInfo.m_nCurrentPlayerCount++;
                    pRoomInfo.m_nBotCount++;
                }

                lock (CSharedVariable.Channels[nChannelID].m_pRoomOpLock)
                {
                    CSharedVariable.Channels[nChannelID].Rooms[nRoomID] = pRoomInfo;
                }
                
                pHost.tStatInfo.nRoomID = nRoomID;

                return (0, nRoomID);
            }
            catch (Exception e)
            {
                return (e.HResult, -1);
            }
        }

        public static void DestroyRoom(int nChannelIndex, int nRoomIndex)
        {
            //CSharedVariable.Channels[nChannelIndex].Rooms[nRoomIndex] = null;
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);
            pRoomInfo.m_pHost = null;
        }

        public static (short nAvailableRoomCount, short nInUseRoomCount) GetRoomCountInfo(int nChannelIndex)
        {
            short nAvailableRoomCount = 0, nInUseRoomCount = 0;
            
            lock (CSharedVariable.Channels[nChannelIndex].m_pRoomOpLock)
            {
                for (short i = 0; i < CSharedVariable.CH_MAX_ROOM_COUNT; i++)
                {
                    if (CSharedVariable.Channels[nChannelIndex].Rooms[i].m_pHost == null)
                    {
                        nAvailableRoomCount++;
                    }
                    else
                    {
                        nInUseRoomCount++;
                    }
                }
            }
            
            return (nAvailableRoomCount, nInUseRoomCount);
        }

        private static short __GetFreeRoomID(int nChannelIndex)
        {
            short nRoomID = -1;
            
            lock (CSharedVariable.Channels[nChannelIndex].Rooms)
            {
                for (short i = 0; i < CSharedVariable.CH_MAX_ROOM_COUNT; i++)
                {
                    if (CSharedVariable.Channels[nChannelIndex].Rooms[i].m_pHost != null) continue;
                    nRoomID = i;
                    break;
                }
            }

            return nRoomID;
        }

        public static CRoom GetRoomInfo(int ChannelIndex, int RoomIndex)
        {
            return CSharedVariable.Channels[ChannelIndex].Rooms[RoomIndex];
        }

        public static int SetStarted(int nChannelIndex, int nRoomIndex)
        {
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);
            
            lock (pRoomInfo.m_gStartPendingPlayers)
            {
                pRoomInfo.m_gStartPendingPlayers.Clear();
            }
            pRoomInfo.m_iStartPlayerCount = 0;
            
            pRoomInfo.m_bStarted = true;

            return 0;
        }
        
        public static int SetEnded(int nChannelIndex, int nRoomIndex)
        {
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);
            pRoomInfo.m_bStarted = false;

            return 0;
        }

        public static (short nTeamIndex, short nSlotIndex) InsertPlayer(int nChannelIndex, int nRoomIndex, CMMUserContext pToken)
        {
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);
            var (nTeamIndex, nSlotIndex) = __FindProperPos(nChannelIndex, nRoomIndex);
            
            CServerLog.GetLogger()
                .info(
                    $"InsertPlayer() nUSN {pToken.tStatInfo.nUserID} nChannelIndex {nChannelIndex} nRoomIndex {nRoomIndex} nTeamIndex {nTeamIndex} nSlotIndex {nSlotIndex}");
            if (nTeamIndex == -1 && nSlotIndex == -1)
            {
                // Room is full
                CServerLog.GetLogger()
                    .info(
                        $"InsertPlayer() Room Currently Full!!! nChannelIndex {nChannelIndex} nRoomIndex {nRoomIndex} ");
                return (-1, -1);
            }
            
            lock (pRoomInfo.m_gPlayers)
            {
                pRoomInfo.m_gPlayers[nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2) + nSlotIndex] = pToken;
                pRoomInfo.m_nCurrentPlayerCount++;

                if (pToken.tStatInfo.nUserID == -1) // BOT ADDED
                {
                    pRoomInfo.m_nBotCount++;
                }
            }
            
            //CChannelUtil.NotifyRoomInfoChange(nChannelIndex, nRoomIndex, pToken.tStatInfo.lUSN);

            pToken.tStatInfo.nRoomMemberSeq = GetNextMemberSeq();

            return (nTeamIndex, nSlotIndex);
        }
        
        public static (short nTeamIndex, short nSlotIndex) InsertPlayer(int nChannelIndex, int nRoomIndex, CMMUserContext pToken,
            short nTeamIndex, short nSlotIndex, bool IsSimBot = false)
        {
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);

            if (pRoomInfo.m_gPlayers[nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2) + nSlotIndex] != null)
            {
                return (-1, -1);
            }

            CServerLog.GetLogger()
                .info(
                    $"InsertPlayer() nUSN {pToken.tStatInfo.nUserID} nChannelIndex {nChannelIndex} nRoomIndex {nRoomIndex} nTeamIndex {nTeamIndex} nSlotIndex {nSlotIndex}");
            if (nTeamIndex == -1 && nSlotIndex == -1)
            {
                // Room is full
                CServerLog.GetLogger()
                    .info(
                        $"InsertPlayer() Room Currently Full!!! nChannelIndex {nChannelIndex} nRoomIndex {nRoomIndex} ");
                return (-1, -1);
            }
            
            lock (pRoomInfo.m_gPlayers)
            {
                pRoomInfo.m_gPlayers[nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2) + nSlotIndex] = pToken;

                if (!IsSimBot)
                {
                    pRoomInfo.m_nCurrentPlayerCount++;
                }

                if (pToken.tStatInfo.nUserID == -1) // BOT ADDED
                {
                    pRoomInfo.m_nBotCount++;
                }
            }
            
            //CChannelUtil.NotifyRoomInfoChange(nChannelIndex, nRoomIndex, pToken.tStatInfo.lUSN);

            pToken.tStatInfo.nRoomMemberSeq = GetNextMemberSeq();

            return (nTeamIndex, nSlotIndex);
        }

        public static int ReallocateHost(int nChannelIndex, int nRoomIndex)
        {
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);
            lock (pRoomInfo.m_gPlayers)
            {
                var gPlayers = pRoomInfo.m_gPlayers;

                var nMinMemberSeq = int.MaxValue;
                var nMinMemberIndex = -1;
                for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
                {
                    if (gPlayers[i] == null || gPlayers[i].tStatInfo.nUserID == -1) continue;

                    if (gPlayers[i].tStatInfo.nRoomMemberSeq < nMinMemberSeq)
                    {
                        nMinMemberSeq = gPlayers[i].tStatInfo.nRoomMemberSeq;
                        nMinMemberIndex = i;
                    }
                }

                if (nMinMemberIndex == -1)
                {
                    CServerLog.GetLogger()
                        .etcinfo($"::ReallocateHost() no members failed allocate new {nChannelIndex} {nRoomIndex}");
                    return -1;
                }

                // set our new host
                CServerLog.GetLogger()
                    .etcinfo(
                        $"::ReallocateHost() New host of {nChannelIndex} {nRoomIndex} = {gPlayers[nMinMemberIndex].tStatInfo.szCallName}");
                pRoomInfo.m_pHost = gPlayers[nMinMemberIndex];
            }

            return 0;
        }

        public static int RemovePlayer(int nChannelIndex, int nRoomIndex, short nTeamIndex, short nSlotIndex,
            bool IsSimBot = false)
        {
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);
            lock (pRoomInfo.m_gPlayers)
            {
                if (pRoomInfo.m_gPlayers[nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2) + nSlotIndex] == null) // user not exists
                {
                    return -1;
                }
                
                pRoomInfo.m_gPlayers[nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2) + nSlotIndex] = null;
                if (!IsSimBot)
                {
                    pRoomInfo.m_nCurrentPlayerCount--;
                }
            }
            return 0;
        }
        
        public static int SwapOneSideSimModePlayer(CMMUserContext pToken, short nNewTeamIndex, short nSlotIndex)
        {
            var pRoomInfo = GetRoomInfo(pToken.tStatInfo.nChannelID, pToken.tStatInfo.nRoomID);

            var nOldItemIndex = pToken.tStatInfo.nTeamIndex;
            lock (pRoomInfo.m_gPlayers)
            {
                for (var i = 0; i < (pRoomInfo.m_nRoomMaxPlayer / 2); i++)
                {
                    // exchange temp variable
                    var pTempTokenRef = pRoomInfo.m_gPlayers[i + nNewTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)];

                    // new place
                    pRoomInfo.m_gPlayers[i + nNewTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)] = pRoomInfo.m_gPlayers[i + nOldItemIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)];
                    pRoomInfo.m_gPlayers[i + nOldItemIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)] = pTempTokenRef;
                    
                    if (pRoomInfo.m_gPlayers[i + nNewTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)] != null &&
                        pRoomInfo.m_gPlayers[i + nNewTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)].tStatInfo.nUserID != -1)
                    {
                        pRoomInfo.m_gPlayers[i + nNewTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)].tStatInfo.nTeamIndex = (byte)nNewTeamIndex;
                        pRoomInfo.m_gPlayers[i + nNewTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)].tStatInfo.nSlotIndex = (byte)i;
                    }
                }
            }
            return 0;
        }
        
        public static int SwapPlayer(CMMUserContext pToken, short nTeamIndex, short nSlotIndex)
        {
            var pRoomInfo = GetRoomInfo(pToken.tStatInfo.nChannelID, pToken.tStatInfo.nRoomID);
            lock (pRoomInfo.m_gPlayers)
            {
                if (pRoomInfo.m_gPlayers[nSlotIndex + nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)] != null) // place has been ordered
                {
                    return 1;
                }
                
                pRoomInfo.m_gPlayers[pToken.tStatInfo.nSlotIndex + pToken.tStatInfo.nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)] = null; // remove original player
                pRoomInfo.m_gPlayers[nSlotIndex + nTeamIndex * (pRoomInfo.m_nRoomMaxPlayer / 2)] = pToken; // new player
            }
            return 0;
        }
		
		public static (short nTeamIndex, short nSlotIndex) __FindProperPos(int nChannelIndex, int nRoomIndex)
        {
            var pRoomInfo = GetRoomInfo(nChannelIndex, nRoomIndex);

            lock (pRoomInfo.m_gPlayers)
            {
                if (__IsOneTeamMode(pRoomInfo.m_eRoundType))
                {
                    short nSlotIndex = -1;
                    for (short i = 0; i < (pRoomInfo.m_nRoomMaxPlayer / 2); i++)
                    {
                        if (pRoomInfo.m_gPlayers[(pRoomInfo.m_nRoomMaxPlayer / 2) + i] == null)
                        {
                            // place found
                            nSlotIndex = i;
                            break;
                        }
                    }

                    return (1, nSlotIndex);
                }

                // warn: this is for 16 players game mode, others treat it specially!!!

                // find BL players count
                var nBLPlayersCount = 0;
                for (var i = 0; i < (pRoomInfo.m_nRoomMaxPlayer / 2); i++)
                {
                    if (pRoomInfo.m_gPlayers[i] != null)
                    {
                        nBLPlayersCount++;
                    }
                }

                // find GR players count
                var nGRPlayersCount = 0;
                for (var i = 0; i < (pRoomInfo.m_nRoomMaxPlayer / 2); i++)
                {
                    if (pRoomInfo.m_gPlayers[(pRoomInfo.m_nRoomMaxPlayer / 2) + i] != null)
                    {
                        nGRPlayersCount++;
                    }
                }

                if (nBLPlayersCount + nGRPlayersCount == pRoomInfo.m_nRoomMaxPlayer)
                {
                    return (-1, -1); // room is full
                }

                // which team has lesser player, insert, or else add to BL team as default option
                if (nBLPlayersCount > nGRPlayersCount) // BL has more players, insert to GR
                {
                    short nSlotIndex = -1;
                    for (short i = 0; i < (pRoomInfo.m_nRoomMaxPlayer / 2); i++)
                    {
                        if (pRoomInfo.m_gPlayers[(pRoomInfo.m_nRoomMaxPlayer / 2) + i] == null)
                        {
                            // place found
                            nSlotIndex = i;
                            break;
                        }
                    }

                    return (1, nSlotIndex);
                }
                else if (nBLPlayersCount <= nGRPlayersCount) // GR has more players, insert to BL
                {
                    short nSlotIndex = -1;
                    for (short i = 0; i < (pRoomInfo.m_nRoomMaxPlayer / 2); i++)
                    {
                        if (pRoomInfo.m_gPlayers[i] == null)
                        {
                            // place found
                            nSlotIndex = i;
                            break;
                        }
                    }

                    return (0, nSlotIndex);
                }
            }

            return (-1, -1); // error??
        }
    }
}