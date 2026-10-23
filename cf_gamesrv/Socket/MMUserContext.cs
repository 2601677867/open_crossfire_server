using System;
using System.Collections.Generic;
using cf_gamesrv.Inventory;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Log;
using cf_gamesrv.System;
using Commons.Native;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;
using Network.ProtocolStruct.Room;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Socket
{
    public class CMMUserContext : CUserTokenBase
    {
        public struct S_GAMEEND_DATA
        {
            public short nOldLevel { get; set; }
            public short nNewLevel { get; set; }
            public int nAddEP { get; set; }
            public int nAddGP { get; set; }
            public int nPlusEP { get; set; }
            public ushort nHeadshots { get; set; }
            
            public int nAchieveAddGP { get; set; }
            public int nAchieveAddEP { get; set; }
            public int nAchieveAddFP { get; set; }
        }
        
        public struct TStatInfo
        {
            public enum USER_STAT
            {
                IN_MMSERVER
            }
            
            public int iConnectTime { get; set; }
            public USER_STAT eUserStat { get; set; }
            public string szNameCardItemCode { get; set; }
            public USERMANNERS eManners { get; set; }
            
            public UCCCOLOR m_eNameColor { get; set; }
            public UCCCOLOR m_eChattingColor { get; set; }
       
            public int m_nNameCardIndex1 { get; set; }
            public int m_nNameCardIndex2 { get; set; }
            
            // GameEnd Datas
            public S_GAMEEND_DATA tGameEndData;

            public ST_ACHIEVE_USER_DATA tAchieve;

            public int nNumPercentageNextLevelEPs { get; set; }
            public int iLoginTime { get; set; }
            public double dConnectTime { get; set; }
            
            public int nUserID { get; set; }
            public string szUserID { get; set; }
            public string szLastPlayDate { get; set; }
            public string szName { get; set; }
            public string szCallName { get; set; }
            public string szDefaultCharId { get; set; }
            public string szOldDefaultCharId { get; set; }
            public int nMainSackSrl { get; set; }
            public string szPCBID { get; set; }
            public string szGameLogSerial { get; set; }
            public short nLevel { get; set; }
            public long nExp { get; set; }
            
            public short nHostingChannelID { get; set; }
            public short nHostingRoomID { get; set; }
            public string szHostingGameLogSerial { get; set; }

            public int nGamePoint { get; set; }
            public int nCash { get; set; }
            
            public int nMileagePoint { get; set; }
            public int nTodayMP { get; set; }
            
            
            public int nLastRecvTick { get; set; }
            public int nEnterChannelTick { get; set; }
            public int nRoomActionTick { get; set; }
            
            public short nServerID { get; set; }
            public short nChannelID { get; set; }
            public short nRoomID { get; set; }
            public int iUserInChannelLobby { get; set; }

            public bool bObserverState { get; set; }
            public byte nTeamIndex { get; set; }
            public byte nSlotIndex { get; set; }
            public ROOMLOCATION eRoomLocation { get; set; }
            public int nRoomLocationLimitTick { get; set; }

            public int nRoomMemberSeq { get; set; }
            
            public bool bPrepared { get; set; }
            public bool bJoined { get; set; }

            //public bool bLogin { get; set; }

            public bool bSupervisor { get; set; }
            public bool bAway { get; set; }
            public bool bUserSettingUpdated { get; set; }

            public MM_PK.PROTO_USER_SETTING tUserSetting;
            
            
            public PROTO_MYCLANINFO tClanInfo { get; set; }
            
            public string szClanName { get; set; }
            public ushort nClanBackground { get; set; }
            public ushort nClanOutline { get; set; }
            public ushort nClanSymbol { get; set; }
            
            
            
            //public uint nPendingExp { get; set; }
            
            public int nKill { get; set; }
            public int nDeath { get; set; }
            public int nWin { get; set; }
            public int nLose { get; set; }
            public int nDraw { get; set; }
            public int nHeadshotKillCount { get; set; }
            public int nFriendKillCount { get; set; }
            public int nEscapeCount { get; set; }
            public int iChatDenyUDate { get; set; }
            public bool bChatDeny { get; set; }
            public int iConnectDenyUDate { get; set; }
            public byte byTutorial { get; set; }
            
            public int nTodayExp { get; set; }
            public int nTodayGamePoint { get; set; }
            public int nTodayPlay { get; set; }
            public int nTodayKill { get; set; }
            public int nTodayDeath { get; set; }
            public int nTodayHeadshot { get; set; }
            public int nTodayWin { get; set; }
            public int nTodayLose { get; set; }
            public int nTodayDraw { get; set; }
            public int nGhostPlayCount { get; set; }
            public bool bQuickJoin { get; set; }
            
            public byte nState { get; set; }
            
            public string szPartKeyDay { get; set; }
            public string szLoginDate { get; set; }
            public byte byClanMember { get; set; }
            public long lClanKey { get; set; }
            public short sClanLLevel { get; set; }
            public byte byClanUserGrade { get; set; }
            public string szClanID { get; set; }
            public string szClanSrl { get; set; }
            public string szClanUserSrl { get; set; }
            public bool bFirstShowDailyScore { get; set; }

            public MM_PK.PROTO_USER_BADGE_INFO tBadgeInfo;
            
            // Fever...
            public byte byFeverLevel { get; set; }
            public int iFeverTime { get; set; }
            public int iEndFeverTime { get; set; } // In mins.
            public int iEndFeverTimestamp { get; set; } // In secs.
            public byte byFeverStep { get; set; }
            public int nFerverBonusEPPercent { get; set; }
            public int nFerverBonusGPPercent { get; set; }
            public int nFerverBonusAPPercent { get; set; }
            public int iFeverMinute { get; set; }
            public int nFeverGameGauge { get; set; }
            public int nFeverLuckyGauge { get; set; }
            public int iFeverBoostValue { get; set; }
            
            // Attendance...
            public int iAttendanceDay { get; set; }
            public bool bAttendanceRewarded { get; set; }
            public bool bAttendanceWeekendRewarded { get; set; }
            
            // Buddy Block List
            public bool bBlockListCached { get; set; }
            public Dictionary<long, string> dBlockList { get; set; }
            
            // FPoint System
            public int nFriendPoint { get; set; }
            
            // Weekly Weapon System
            public List<CWeeklyWeapon.WEEKLY_WEAPON_SERVER> lstWeeklyWeapons;
            
            // VIP Info
            public bool bSpecialUser { get; set; }
            public byte byVIPLevel { get; set; }
            public bool bGreenCommunityUser { get; set; }
            public E_GREEN_COMMUNITY_USER_STATE eGreenCommunityStatus { get; set; }
            
            // Gacha System
            public long lGachaLastOpenTicks { get; set; }
            public int iGachaLucky { get; set; }
            public short iGachaMaxCouponCnt { get; set; }
            public short iGachaCouponCnt { get; set; }
            public int iFreeBuyCooldown { get; set; }
            public int iDiscountCooldown { get; set; }
            
            // Coupon Event
            public bool[] bCouponEvents { get; set; }

            public MM_PK.PROTO_WEAPONBUYLIST tProtoWeaponBuyList;
            
            // Hidden 2
            public bool bHasHidden2VolSetItem { get; set; }
            public bool bUpdatedHidden2VolSet { get; set; }
            
            public int nHidden2HumanVol { get; set; }
            public int nHidden2GhostVol { get; set; }
            public int nHidden2EnvVol { get; set; }
            
            // Wave
            public byte byWaveLevel { get; set; }
            public CFuncItem cMainWaveCard { get; set; }

            // UCC Stuff...
            public string szUCCSprayText1 { get; set; }
            public string szUCCSprayText2 { get; set; }
            public byte nUCCTextColorIndex { get; set; }
            public byte nUCCBackGroudIndex { get; set; }
            
            public int nLastChangeColorCallnameTick { get; set; }
            public int nLastChangeColorChattingTick { get; set; }

            // Installment
            public CInstallmentUserInfo cInstallmentInfo;
            
            // VVIPKillCounter
            public Dictionary<long, int> dicKillCounter;
            
            // VVIPWeaponCC
            public Dictionary<long, CVVIPWeaponCCInfo> dicWeaponCC;
            
            // VVIP KillDeath Rollback
            public int nModeKill { get; set; }
            public int nModeDeath { get; set; }
            public int nRollbackKill { get; set; }
            public int nRollbackDeath { get; set; }
            public int nRollbackModeType { get; set; }
            public int nRollbackTime { get; set; }
            public string szRollbackGameLogSrl { get; set; }
            
            // BeginnerGuide
            public bool bBeginnerGuideFinished { get; set; }
            public short wBeginnerGuideType { get; set; }
            public short wBeginnerGuideLevel { get; set; }
            
            // TempStorage
            public int nStorageItemCount { get; set; }
            
            // GlobalRoom ...
            public short nLastChannelID { get; set; }
            public short nLastRoomID { get; set; }
            public long nnLastRoomCreateTime { get; set; }
            
            // Ring...
            public RING_DATA[] aUserRingData { get; set; }
            
            // AI...
            public uint m_dwTotalItemNum;
            public uint m_dwStorageItemNum;
            public AIPrizeItemInfo[] m_AIPrizeItem;
        }
        
        public TStatInfo tStatInfo;
        public CServerInven cInven;

        public CMMUserContext()
        {
            tStatInfo = new TStatInfo
            {
                eManners = USERMANNERS.USERMANNERS_DEFAULT,
                bQuickJoin = false,
                nUserID = -1,
                nRoomID = -1,
                nChannelID = -1,
                nRoomMemberSeq = -1,
                nCash = -1,
                szCallName = "",
                nTeamIndex = 0,
                nSlotIndex = 0,
                m_nNameCardIndex1 = -1,
                m_nNameCardIndex2 = -1,
                tAchieve = new ST_ACHIEVE_USER_DATA
                {
                    m_achieveDisplay = new ST_ACHIEVE_DISPLAY[2],
                    m_achieves = new List<ST_OBJECT>(),
                    m_ntyClientAchieves = new List<MM_PK.PROTO_ACHIEVEMENT_RESULT.ST_OBJECT>(),
                    m_ntyAchieves = new List<ST_OBJECT>()
                },
                tBadgeInfo = new MM_PK.PROTO_USER_BADGE_INFO
                {
                    stMainBadgeInfo = new PROTO_MAIN_BADGE_INFO(),
                    nBadgeLevel = new int[BADGE_KIND_MAX],
                    nAchieveValue = new int[BADGE_KIND_MAX, MAX_BADGE_CONDITION_COUNT]
                },
                bFirstShowDailyScore = true,
                lstWeeklyWeapons = new List<CWeeklyWeapon.WEEKLY_WEAPON_SERVER>(),
                tGameEndData = new S_GAMEEND_DATA(),
                tProtoWeaponBuyList = new MM_PK.PROTO_WEAPONBUYLIST
                {
                    aWeaponInvenSrl = new long[MAX_WEAPONBUYLIST_SIZE]
                },
                nMainSackSrl = 0,
                bCouponEvents = new bool[MAX_COUPON_EVENT_SRL],
                szDefaultCharId = "-",
                cInstallmentInfo = new CInstallmentUserInfo(),
                dicKillCounter = new Dictionary<long, int>(),
                dicWeaponCC = new Dictionary<long, CVVIPWeaponCCInfo>(),
                nLastRecvTick = NativeUtil.GetTickCount(),
                aUserRingData = new RING_DATA[MAX_RING_COUNT],
                m_AIPrizeItem = new AIPrizeItemInfo[MAX_AIGACHA_ITEM_GAME_NUM],
                lGachaLastOpenTicks = 0
            };
            bConnected = false;
            
            m_lVirtualInvenSrl = long.MaxValue - 50;
            cInven = new CServerInven();

            for (var i = 0; i < tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl.Length; i++)
            {
                tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[i] = -1;
            }
            
            for (var i = 0; i < MAX_RING_COUNT; i++)
            {
                tStatInfo.aUserRingData[i].nnFirst = -1;
                tStatInfo.aUserRingData[i].bFlag = 1;
                tStatInfo.aUserRingData[i].nNew = -1;

                tStatInfo.aUserRingData[i].aBuff = new RING_BUFF_DATA[MAX_RING_BUFF_COUNT];
                for (var j = 0; j < MAX_RING_BUFF_COUNT; j++)
                {
                    tStatInfo.aUserRingData[i].aBuff[j].nBuffType = -1;
                    tStatInfo.aUserRingData[i].aBuff[j].nBuffRarity = -1;
                    tStatInfo.aUserRingData[i].aBuff[j].nBuffValue = 0;
                }
            }
        }

        public uint nClientAddr { get; set; }
        public int nClientKey { get; set; }
        public bool bConnected { get; set; }

        public byte[] aChattingKey = null;
        public ulong lChattingKey;
        
        public void SetChattingKey(ulong nKey)
        {
            if (aChattingKey == null)
            {
                aChattingKey = new byte[8];
                lChattingKey = nKey | 0x78D645BC00000000;
                aChattingKey = BitConverter.GetBytes(lChattingKey);
            }
            else
            {
                aChattingKey = BitConverter.GetBytes(lChattingKey);
            }
            
            //Array.Reverse(aKey);
        }

        private long m_lVirtualInvenSrl;

        public long CreateVirtualInvenSrl()
        {
            return --m_lVirtualInvenSrl;
        }
        
        public bool IsVirtualInvenSrl()
        {
            return m_lVirtualInvenSrl > int.MaxValue;
        }
        
        public void ResetUserHostStat()
        {
            tStatInfo.nRollbackKill = 0;
            tStatInfo.nRollbackDeath = 0;
            tStatInfo.nRollbackModeType = 0;
            tStatInfo.szRollbackGameLogSrl = null;
            tStatInfo.nRollbackTime = 0;
        }

        public override IUserTokenBase CreateUserToken()
        {
            return new CMMUserContext();
        }
    }
}