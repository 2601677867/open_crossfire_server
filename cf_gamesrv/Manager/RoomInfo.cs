using System.Collections.Generic;
using cf_gamesrv.Socket;
using Network.ProtocolStruct;
using Network.SharedFolder;

using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Manager
{
    public class CRoomInfo
    {
        public short nRoomID;
        public int nStartTime;
        public string szStartDate;
        public string szPartKeyDay;
        public string szGameLogSerial;
        public string szRoomName;
        public string szRoomPassword;
        public short nRoomMaxUser;
        public short nRoomObserverMaxUser;
        public short nRoomBots;
        public short nRoomUser;
        public short nGlobalRiskUserCnt;
        public short nBlackListUserCnt;
        public short nStartMemberCnt;
        public bool bIsOpen;
        public bool bIsLoading;
        public bool bIsFreeCamera;
        public bool bLiveViewing;
        public ROUNDTYPE eGameRule;
        public byte eWeaponType;
        public byte eItemDropType;
        public byte bBanFlash;
        public DEATHMATCHTYPE eWinCondition;
        public int nWinGoal;
        public bool bEliteMode;
        public short nMapType;
        public short nRealMapType;
        public short nClanMapType;
        public ROOMSTATUS eRoomStatus;
        public uint dwGameAddr;
        public uint dwGamePort;
        public short nRoomHostPing;
        public uint dwGameServerManagerKeyIP;
        public short nGameServerManagerKey;
        public SLOTINFO[] m_aBlackListPlayers;
        public SLOTINFO[] m_aGlobalRiskPlayers;
        public CUserStatInfo pcUserStatInfo;
        public long[] aBannedUserID;
        public short sHostTeam;
        public short sHostIndex;
        public bool bRecvedHostResult;
        public bool bIsPlayingEnter;
        public bool bClanMain;
        public int[] nTeamClanIndex;
        public string[] szTeamClanID;
        public string m_szFirstTeamName;
        public string m_szSecondTeamName;
        public int[] nStartTeamClanIndex;
        public string[] szStartTeamClanID;
        public bool m_bCSModeFlag;
        public float fTimeToRespawn;
        public ushort wInitialTP;
        public bool bFriendlyFire;
        public bool bRoomNoEnter;
        public byte cRound;
        public List<long> lstAIQuitUsers;
        public uint m_dwTeamEffectCount;
        public uint m_dwVVIPUserCount;
        public byte nChangeTeamEffectCount;
        public long nnModifyTime;
        public long nnCreateTime;
        public bool bLeagueGameRoom;
        public int nLeagueKey;
        public bool bLeagueStarting;
        public bool bStarted;
        public int nWaveLastSettingChangeTick;
        public bool bWaveBalance;
        public short sBotDifficulty;
        public short sBotWeapon;
        public bool bExtensionPack;
        public bool bTigMatch;
        public bool bAutoSwap;

        public CRoomInfo()
        {
            nRoomUser = -1;
            nRoomMaxUser = -1;
            nRoomObserverMaxUser = -1;
            nRoomID = -1;
            nRealMapType = -1;
            bIsOpen = true;
            eRoomStatus = ROOMSTATUS.ROOMSTATUS_WAITING;
            bIsPlayingEnter = true;
            sHostTeam = -1;
            sHostIndex = -1;
            nRoomHostPing = 0;
            dwGameServerManagerKeyIP = 0;
            nGameServerManagerKey = -1;
            m_bCSModeFlag = false;
            szTeamClanID = new string[2];
            szStartTeamClanID = new string[2];
            nTeamClanIndex = new int[2];
            nStartTeamClanIndex = new int[2];
            fTimeToRespawn = 4.0f;
            
            m_aBlackListPlayers = new SLOTINFO[MM_ROOM_TEAM_MAX_USER];
            m_aGlobalRiskPlayers = new SLOTINFO[MM_ROOM_TEAM_MAX_USER];
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                m_aBlackListPlayers[i] = new SLOTINFO(true);
                m_aGlobalRiskPlayers[i] = new SLOTINFO(true);
                //m_aBlackListPlayers[i].nClientKey = -1;
                //m_aGlobalRiskPlayers[i].nClientKey = -1;
            }
            
            aBannedUserID = new long[SF_MAX_USER_IN_ROOM - 1];
            for (var i = 0; i < SF_MAX_USER_IN_ROOM - 1; i++)
            {
                aBannedUserID[i] = -1;
            }
            
            lstAIQuitUsers = new List<long>();
            bWaveBalance = true;
            pcUserStatInfo = new CUserStatInfo();
        }

        public bool IsAIBotMode()
        {
            return eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH ||
                   eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH ||
                   eGameRule == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX;
        }

        public bool CheckAIModeAllReady(int nAILimitUser, out int nReadyUser)
        {
            var bAllReady = true;
            nReadyUser = 0;

            for (var i = 0; i < 8; i++)
            {
                var nClientKeyInRoom = m_aGlobalRiskPlayers[i].nClientKey;
                if (nClientKeyInRoom >= 0 && nClientKeyInRoom != 10000)
                {
                    if (m_aGlobalRiskPlayers[i].bIsBoss || m_aGlobalRiskPlayers[i].bReady)
                    {
                        m_aGlobalRiskPlayers[i].bStartMember = true;
                        nReadyUser++;
                    }
                    else
                    {
                        m_aGlobalRiskPlayers[i].bStartMember = false;
                        bAllReady = false;
                    }
                }
            }
            
            if (nReadyUser >= nAILimitUser)
            {
                if (CMapManager.IsMaxUserAIMap(nMapType) ||
                    CMapManager.IsExtendUserAIMap(nMapType))
                {
                    eRoomStatus = ROOMSTATUS.ROOMSTATUS_PLAYING;
                }
                else
                {
                    if (nGlobalRiskUserCnt < 4)
                        eRoomStatus = ROOMSTATUS.ROOMSTATUS_PLAYING;
                }
            }

            return bAllReady;
        }
    }
}