using System;
using System.Collections.Generic;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.SharedFolder;

namespace cf_gamesrv.Manager
{
    public class CRoom
    {
        public struct EStartUserInstance
        {
            public CMMUserContext cContext;
            public byte m_nTeamIndex;
            public byte m_nSlotIndex;
        };
        
        //public object m_pSyncLock = new object();
        public CMMUserContext m_pHost;
        
        public readonly CMMUserContext[] m_gPlayers;
        public VVIP_ITEM[][] m_aUserVVIPItems;

        public short m_nMapIndex;
        public short m_nRealMapIndex;
        private int m_nTeamPlayerCount;

        public ROUNDTYPE m_eRoundType;
        public byte m_nWeaponType;
        public byte m_nRestriction;
        public int m_nObjective;
        public int m_nMatchGoal;
        public byte m_nAllowIntrusion;
        public float m_fRespawnTime;
        public short m_nRoomMaxPlayer;
        public short m_nMaxPlayerCount;
        public short m_nObservers;
        public byte m_nView;
        public bool m_bPassword;
        public string m_szPassword;
        public string m_sRoomName;
        public short m_nBotDifficulty;
        public byte m_nC4InstallationOption;
        public byte m_nExtensionPack;
        public byte m_nAutoSwap;
        public byte m_nBalance;
        public byte m_nTagOption;
        public short m_nBotWeapon;
        
        public uint m_dwVVIPUserCount;

        public short m_nCurrentPlayerCount;
        public short m_nBotCount;

        private readonly List<long> m_gKickedPlayersList;
        public readonly List<EStartUserInstance> m_gStartPendingPlayers;
        public short m_iStartPlayerCount;
        public string m_szGameLogSerial = "1000000000000";

        public bool m_bStarted;

        public int m_nGameMgmtServerKey;
        public int m_nGameServerManagerKey;
        public uint m_dwGameMgmtKeyIP;
        public uint m_nAppPort;
        public uint m_dwAppAddrInet;

        public CRoom()
        {
            
        }

        public CRoom(ROUNDTYPE eRoundType, byte nMatchType, byte nRestriction, int nObjective,
            int nMatchGoal, byte nAllowIntrusion, float fRespawnTime, short nRoomMaxPlayer,
            short nMaxPlayerCount, short nObservers,  byte nView, short nMapIndex, bool bPassword,
            string sPassword, string sRoomName, short nBotDifficulty,
            byte nC4InstallationOption, byte nExtensionPack, byte nAutoSwap)
        {
            m_gPlayers = new CMMUserContext[P_SZ.SF_MAX_USER_IN_ROOM];
            m_aUserVVIPItems = new VVIP_ITEM[P_SZ.SF_MAX_USER_IN_ROOM][];
            for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
            {
                //m_gPlayers[i] = null;
                //m_aUserVVIPItems[i] = new VVIP_ITEM[P_SZ.MAX_VVIP_ITEM_NUM];
            }

            m_pHost = null;

            m_eRoundType = eRoundType;
            m_nWeaponType = nMatchType;
            m_nRestriction = nRestriction;
            m_nObjective = nObjective;
            m_nMatchGoal = nMatchGoal;
            m_nAllowIntrusion = nAllowIntrusion;
            m_fRespawnTime = fRespawnTime;
            m_nRoomMaxPlayer = nRoomMaxPlayer;
            m_nMaxPlayerCount = nMaxPlayerCount;
            m_nObservers = nObservers;
            m_nView = nView;
            m_nMapIndex = nMapIndex;
            m_bPassword = bPassword;
            m_szPassword = sPassword;
            m_sRoomName = sRoomName;
            m_nBotDifficulty = nBotDifficulty;
            m_nC4InstallationOption = nC4InstallationOption;
            m_nExtensionPack = nExtensionPack;
            m_nAutoSwap = nAutoSwap;
            m_nBalance = 1;
            m_nTagOption = 0;
            m_nBotWeapon = -1;
            
            m_dwVVIPUserCount = 0;

            m_nCurrentPlayerCount = 0;
            m_bStarted = false;
            m_nBotCount = 0;
            
            m_gKickedPlayersList = new List<long>();
            m_gStartPendingPlayers = new List<EStartUserInstance>();
            m_iStartPlayerCount = 0;

            m_nRealMapIndex = 0;
            m_nTeamPlayerCount = m_nRoomMaxPlayer / 2;

            m_nGameServerManagerKey = -1;
        }

        public int SetFinishedGame()
        {
            m_bStarted = false;

            foreach (var cContext in m_gPlayers)
            {
                if (cContext == null) continue;
                
                cContext.tStatInfo.bJoined = false;
                cContext.tStatInfo.bPrepared = false;
            }

            return 0;
        }

        public bool AddBanUser(long lUSN)
        {
            lock (m_gKickedPlayersList)
            {
                if (m_gKickedPlayersList.Contains(lUSN))
                {
                    CServerLog.GetLogger()
                        .info("[CBaseRoomMgmt::AddBanUser] FAIL - ROOM ID: {0} USN: {1} / Already exists");
                    return false;
                }

                m_gKickedPlayersList.Add(lUSN);
                CServerLog.GetLogger().info("[CBaseRoomMgmt::AddBanUser] SUCCESS - ROOM ID: {0} USN: {1}");
            }

            return true;
        }

        public bool AmIBanned(long lUSN)
        {
            lock (m_gKickedPlayersList)
            {
                return m_gKickedPlayersList.Contains(lUSN);
            }
        }

        public void SetRealMapType(short nMapIndex)
        {
            if (nMapIndex < 1000)
            {
                m_nRealMapIndex = nMapIndex;
            }
            else
            {
                m_nRealMapIndex = nMapIndex;
            }
            
            CServerLog.GetLogger().info(
                "RandomMap {0}, RealMap {1}",
                m_nMapIndex, m_nRealMapIndex);
        }
        
        public short GetRealMapType()
        {
            return m_nRealMapIndex;
        }
        
        public short GetMapType()
        {
            return m_nMapIndex;
        }

        public void RecoveryMapType()
        {
            m_nRealMapIndex = m_nMapIndex;
        }

        public bool IsAllReady()
        {
            var nBLPlayersCount = 0;
            var nGRPlayersCount = 0;
            for (var i = 0; i < m_nTeamPlayerCount; i++)
            {
                if (m_gPlayers[i] == null) continue;
                
                if (m_gPlayers[i].tStatInfo.nUserID < 0)
                    nBLPlayersCount++;
                else if (m_gPlayers[i].tStatInfo.bPrepared || 
                         m_pHost.tStatInfo.nUserID == m_gPlayers[i].tStatInfo.nUserID)
                    nBLPlayersCount++;
                
                if (m_gPlayers[i + m_nTeamPlayerCount] == null) continue;
                
                if (m_gPlayers[i + m_nTeamPlayerCount].tStatInfo.nUserID < 0)
                    nGRPlayersCount++;
                else if (m_gPlayers[i + m_nTeamPlayerCount].tStatInfo.bPrepared ||
                         m_pHost.tStatInfo.nUserID == m_gPlayers[i + m_nTeamPlayerCount].tStatInfo.nUserID)
                    nGRPlayersCount++;
            }

            // Put modes that DO NOT require both sides here (ONE TEAM)
            if (m_eRoundType != ROUNDTYPE.ROUNDTYPE_DEATHMATCH &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_NANO &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_NANO3 &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_NANO4 &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_HIDDEN2_ELIMINATION &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_NANO5 &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_NANO6 &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_GUESSME_MODE &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_BOSS_BATTLE &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_WEAPONMASTER_DEATHMATCH &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_KINGS_DEATHMATCH &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_SHEEP_MODE &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_GUESSME2_MODE &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_KNOCKBACK_MODE &&
                m_eRoundType != ROUNDTYPE.ROUNDTYPE_HORROR_HIDE_AND_SEEK)
            {
                if (m_eRoundType == ROUNDTYPE.ROUNDTYPE_WAVE)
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
            else if (m_eRoundType == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_HIDDEN ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_HIDDEN2_ELIMINATION ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_TEAMMATCH_DEATH ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TD ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_LIGHT_TEAMMATCH ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_SPY ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TM ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_BIG_HEAD ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_ESCAPE_TEAMMATCH ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_WEAPONMASTER_TEAMDEATHMATCH ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING ||
                     m_eRoundType == ROUNDTYPE.ROUNDTYPE_KNOCKBACK_MODE)
            { // Check balance
                if (Math.Abs(nGRPlayersCount - nBLPlayersCount) > 1)
                    return false;
            }
            
            return true;
        }
    }
}