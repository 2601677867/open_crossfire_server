using System;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using Network.Client;
using Network.Packet;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;
using Network.Server;
using Security.SafePassword;

namespace cf_gamesrv.Util
{
    internal static class CSharedMethod
    {
        #region Logic Methods

        public static void AddRoomInfo(ref CPacketWriter packet, CRoom roomInfo, short nRoomNumber)
        {
			if (roomInfo.m_pHost == null)
			{
				CServerLog.GetLogger().error("[SharedMethod::AddRoomInfo()] Invalid Host Info!!!");
                return;
            }
            
            //packet.CreateBuffer(254);
            
            packet.WriteShort(nRoomNumber); // nRoomID
            packet.WriteByte(roomInfo.m_bPassword ? (byte) 0 : (byte) 1); // bIsOpen
            packet.WriteByte(roomInfo.m_nView); // bIsOpenCamera
            packet.WriteInt((int) roomInfo.m_eRoundType); // eRoomGameRule
            packet.WriteByte(roomInfo.m_nWeaponType); // eWeaponType
            packet.WriteByte(roomInfo.m_nRestriction); // eItemDropType
            packet.WriteByte(0); // BAN Throws
            packet.WriteByte(1); // ???
            packet.WriteShort(0); // nRoomHostPing
            packet.WriteInt(roomInfo.m_nObjective); // eWinCondition
            packet.WriteInt(roomInfo.m_nMatchGoal); // nWinGoal
            packet.WriteByte(0); // bEliteMode
            packet.WriteByte(0); // bFriendlyFire
            packet.WriteShort(roomInfo.m_nMapIndex);
            packet.WriteShort(roomInfo.m_nCurrentPlayerCount); // Current Player Number
            packet.WriteShort(roomInfo.m_nMaxPlayerCount); // Max Player
            packet.WriteShort(roomInfo.m_nObservers); // nRoomObserverMaxUser
            packet.WriteByte((byte)roomInfo.m_pHost.tStatInfo.m_eNameColor); // nBossNameColorIndex

            // IsStarted? (0: yes (unable to join), 1: no, 2: yes and can join)
            if (roomInfo.m_bStarted)
            {
                if (roomInfo.m_nAllowIntrusion == 0 ||
                    roomInfo.m_nCurrentPlayerCount >= roomInfo.m_nMaxPlayerCount)
                {
                    packet.WriteInt( (int) ROOMSTATUS.ROOMSTATUS_PLAYING );
                }
                else
                {
                    packet.WriteInt( (int) ROOMSTATUS.ROOMSTATUS_PLAYING_P_ENTER );
                }
            }
            else
            {
                packet.WriteInt( (int) ROOMSTATUS.ROOMSTATUS_WAITING );
            }

            // szBossClanName
            packet.WriteString(roomInfo.m_pHost.tStatInfo.szClanName, 26); // Clanname
            packet.WriteUShort(roomInfo.m_pHost.tStatInfo.nClanBackground); // BG 31
            packet.WriteUShort(roomInfo.m_pHost.tStatInfo.nClanOutline); // OUTLINE 172
            packet.WriteUShort(roomInfo.m_pHost.tStatInfo.nClanSymbol); // SYMBOL 138
            packet.WriteShort(0); // Event Clan Symbol
            
            packet.WriteString(roomInfo.m_pHost.tStatInfo.szCallName, 13);
            
            packet.WriteInt((int) USERMANNERS.USERMANNERS_DEFAULT); // eBossManners
            packet.WriteInt(roomInfo.m_pHost.tStatInfo.nLevel); // nRankingLevel
            packet.WriteShort(0); // FamePoint
            
            packet.WriteString(roomInfo.m_sRoomName, 27); // szRoomName
            
            packet.WriteByte(roomInfo.m_nAllowIntrusion); // bIsPlayingEnter
            packet.WriteShort(roomInfo.m_nBotCount); // nRoomBots
            packet.WriteByte(0); // bSpecialUser
            packet.WriteByte(0); // bSpecialUserLevel
            packet.WriteByte(0); // bGreenCommunityUser
            packet.WriteInt((int) TOURROOM_STATE.TOUR_NONE); // eTourRoomState
            packet.WriteByte(0); // eRound
            packet.WriteUInt(roomInfo.m_dwVVIPUserCount); // m_dwVVIPUserCount
            packet.WriteInt(0); // m_bLeagueGameRoom
            packet.WriteByte(0); // WAVE balance
            packet.WriteByte(0);
            packet.WriteByte(0xFF); // Throwing Axe
            packet.WriteShort(1); // ???
                
            packet.WriteShort(roomInfo.m_nBotDifficulty); // Bot??
            packet.WriteByte(0); // ? bot weapon?
            packet.WriteByte(roomInfo.m_nExtensionPack);
            packet.WriteByte(0); // observerModeEnabled
            packet.WriteByte(0); // observerModeViewable -> isGamePlaying
            packet.WriteByte(0); // ?
            packet.WriteByte(0); // ?
            packet.WriteByte(0); // nTigMatch
            
            packet.WriteString("", 100); // league Name / rez name?
            
            //packet.FinishBuffer();
        }

        public static void AddPlayerInfo(ref CPacketWriter cPacket, CMMUserContext cContext)
        {
            var nNametagFlag = -1;
            var nNametagColor = -1;
            
            if (cContext.tStatInfo.m_nNameCardIndex2 > 0) // function5, always > 0
            {
                nNametagFlag = 0;
                nNametagColor = cContext.tStatInfo.m_nNameCardIndex2;
            }

            cPacket.WriteInt(cContext.tStatInfo.nLevel); // Level
            cPacket.WriteShort(0); // ???
            cPacket.WriteInt(cContext.nClientKey); // ??? or 0 Client Key??
            cPacket.WriteLong(cContext.tStatInfo.nUserID);
            cPacket.WriteString(cContext.tStatInfo.szClanName, 26); // Clanname
            cPacket.WriteUShort(cContext.tStatInfo.nClanBackground); // BG 31
            cPacket.WriteUShort(cContext.tStatInfo.nClanOutline); // OUTLINE 172
            cPacket.WriteUShort(cContext.tStatInfo.nClanSymbol); // SYMBOL 138
            cPacket.WriteShort(0); // Event Clan Symbol
            
            cPacket.WriteString(cContext.tStatInfo.szCallName, 13);
                
            cPacket.WriteInt(nNametagFlag); // flag??
            cPacket.WriteInt(nNametagColor); // nametag
            
            cPacket.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind); // BadgeType(0:Sniper,1:Soldier,2:Scout,3:Elite,4:Assassin)
            cPacket.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel); // BadgeGrade (9 = max)
            
            cPacket.WriteBool(cContext.tStatInfo.bSpecialUser); // bSpecialUser
            cPacket.WriteByte(cContext.tStatInfo.byVIPLevel); // bSpecialUserLevel
            cPacket.WriteShort(0);
            cPacket.WriteBool(cContext.tStatInfo.bGreenCommunityUser); // bGreenCommunityUser
            
            cPacket.WriteInt((int)cContext.tStatInfo.m_eNameColor); // Name Color
            cPacket.WriteInt((int)cContext.tStatInfo.m_eChattingColor); // Chatting Color
            
            cPacket.WriteInt(3); // 名字背景是否有彩色下划线光环(0-3) or -1 nAchieveCallNameEffectValue
            cPacket.WriteInt(2); // 名片周围是否有彩色光环(0-3) or -1 nAchieveNameCardEffectValue
            
            // ST_ACHIEVE_DISPLAY
            cPacket.WriteInt(1);    //    m_category
            cPacket.WriteInt(0x1a); //    m_nIndex
            cPacket.WriteInt(4);    //    m_nSubIndex
            
            cPacket.WriteByte(36); // Ranking Match Level (0-37)
            cPacket.WriteByte(1);  // Ranking Match isDisplay
            cPacket.WriteByte(24);
            cPacket.WriteByte(1);
        }

        public static void AddBotRoomInfo(ref CPacketWriter cPacket, byte nTeamIndex, byte nSlotIndex = 0)
        {
            //cPacket.CreateBuffer(700);

            cPacket.WriteByte(0); // IsHost
            cPacket.WriteByte(1); // IsBot
            cPacket.WriteByte(0); // IsObserver
            cPacket.WriteShort(nTeamIndex); // Team
            cPacket.WriteByte(0); // IsReady
            cPacket.WriteByte(0); // IsInGame

            cPacket.WriteInt(0); // level
            cPacket.WriteShort(0); // ?
            cPacket.WriteInt(0); // kill, (smaller) unknown?
            cPacket.WriteInt(0); // Kill
            cPacket.WriteInt(0); // Dead
            cPacket.WriteInt(0); // Win
            cPacket.WriteInt(2); // bots(or noob) = 2, some = 3
            cPacket.WriteLong(-1); // USN , bot = - 1
            cPacket.WriteString("", 26); // Clanname
            cPacket.WriteShort(0); // BG
            cPacket.WriteShort(0); // OUTLINE
            cPacket.WriteShort(0); // SYMBOL
            cPacket.WriteShort(0);

            cPacket.WriteString("", 13); // UserName
            cPacket.WriteInt(-1); // NameCard Flag 0 = show, -1 = don't show
            cPacket.WriteInt(-1); // NameCard
            
            cPacket.WriteInt(0); // BadgeType(0:Sniper,1:Soldier,2:Scout,3:Elite,4:Assassin) no = 0
            cPacket.WriteInt(0); // BadgeGrade no = 0
            
            cPacket.WriteByte(0); // IsVIP
            cPacket.WriteByte(0); // vip level
            cPacket.WriteShort(0); // ?
            cPacket.WriteByte(0); // green community
            cPacket.WriteByte(0); // nColorChattingIndex
            cPacket.WriteByte(0); // nColorCallNameIndex
            
            cPacket.WriteUInt(0); // # of VVIP Items, dwVVIPItemCount
            for (var j = 0; j < 32; j++)
            {
                cPacket.WriteInt(0);
                cPacket.WriteBytes(0, 8);
            }

            cPacket.WriteInt(0); // 名字背景是否有彩色下划线光环(0-3) no/bot = -1, nAchieveCallNameEffectValue
            cPacket.WriteInt(0); // 名片周围是否有彩色光环(0-3) no/bot = -1, nAchieveNameCardEffectValue

            cPacket.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_NONE); // AchievementType(0:COMBAT, 1:SYSTEM) bot = -1 (m_category)
            cPacket.WriteInt(0); // AchieveID (m_nIndex)
            cPacket.WriteInt(0); // AchieveLevel (m_nSubIndex)

            cPacket.WriteBool(false); // 是否 为QuickJoin, is_globalroom_enter_
            
            cPacket.WriteInt(0); // Character Item Index

            cPacket.WriteByte(0); // RankLevel
            cPacket.WriteByte(0); // RankLevel2
            cPacket.WriteByte(0); // isShowRank
            cPacket.WriteByte(0); // isShowRank2
            
            // 0x0a, 9, 0x0b, 0x0c or 0x0d?? , bgType?
            cPacket.WriteInt(0); // 0x01, 0x02
            
            // Ring 1
            cPacket.WriteInt(-1); // 0x00, if have ring = 0?

            cPacket.WriteLong(0); // nItemSrl
            cPacket.WriteInt(0); // nItemIndex
            cPacket.WriteByte(1); // always??
            cPacket.WriteInt(-1); // new
            
            cPacket.WriteInt(-1); // 0x01
            cPacket.WriteInt(-1); // 0x02
            cPacket.WriteInt(0); // 0x0c
            
            cPacket.WriteInt(-1); // 0x01
            cPacket.WriteInt(-1); // 0x02
            cPacket.WriteInt(0); // 0x0c
            
            cPacket.WriteInt(-1); // 0x04
            cPacket.WriteInt(-1); // 0x02
            cPacket.WriteInt(0); // 0x05
            
            // Ring 2 ( Accessory Item[Display] )
            cPacket.WriteInt(-1);

            cPacket.WriteLong(0); // nItemSrl
            cPacket.WriteInt(0); // nItemIndex
            cPacket.WriteByte(1);
            cPacket.WriteInt(-1); // new

            cPacket.WriteInt(-1); // BUFF 1 TYPE
            cPacket.WriteInt(-1); // RARITY 1 (THE BIGGER THE LOWER) FROM 0~4
            cPacket.WriteInt(0); // BUFF 1 VALUE
            
            cPacket.WriteInt(-1);
            cPacket.WriteInt(-1);
            cPacket.WriteInt(0);
            
            cPacket.WriteInt(-1);
            cPacket.WriteInt(-1);
            cPacket.WriteInt(0);
            
            cPacket.WriteByte(0);
            cPacket.WriteByte(0);
            cPacket.WriteInt(0);
            cPacket.WriteInt(0);

            cPacket.WriteShort(nSlotIndex);
            
            // new profile display datas
            cPacket.WriteByte(0);
            cPacket.WriteString("", 6);
            cPacket.WriteInt(0); // mainweapon
            cPacket.WriteInt(0);
            cPacket.WriteInt(0); // kill
            cPacket.WriteInt(0); // death
            cPacket.WriteByte(0); // + 681
            cPacket.WriteInt(0); // + 682 NOT FOUND
            cPacket.WriteInt(0); // + 686 NOT FOUND
            cPacket.WriteInt(0); // + 690 NOT FOUND
            cPacket.WriteBytes(0, 3); // + 694
            
            cPacket.WriteShort(0); // + 697
            cPacket.WriteByte(0); // + 699
            
            //cPacket.FinishBuffer();
        }
        
        public static void AddPlayerRoomInfo(ref CPacketWriter cPacket, CMMUserContext cContext, byte nTeamIndex,
            byte IsHost)
        {
            // 700 bytes in total
            //cPacket.CreateBuffer(700);
            var cRoomInfo = CRoomManager.GetRoomInfo(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
            
            var nNametagFlag = -1;
            var nNametagColor = -1;
            
            if (cContext.tStatInfo.m_nNameCardIndex2 > 0) // function5, always > 0
            {
                nNametagFlag = 0;
                nNametagColor = cContext.tStatInfo.m_nNameCardIndex2;
            }
            
            cPacket.WriteByte(IsHost); // IsHost
            cPacket.WriteByte(0); // IsBot
            cPacket.WriteByte(0); // IsObserver
            cPacket.WriteShort(nTeamIndex); // Team
            cPacket.WriteByte(cContext.tStatInfo.bPrepared ? (byte)1 : (byte)0); // IsReady
            cPacket.WriteByte(cContext.tStatInfo.bJoined ? (byte)1 : (byte)0); // IsInGame

            cPacket.WriteInt(cContext.tStatInfo.nLevel); // level
            cPacket.WriteShort(0); // honor
            cPacket.WriteInt(cContext.tStatInfo.nKill); // nNumKill
            cPacket.WriteInt(cContext.tStatInfo.nDeath); // nNumDeath
            cPacket.WriteInt(cContext.tStatInfo.nWin); // nNumWin
            cPacket.WriteInt(cContext.tStatInfo.nLose); // nNumLose
            cPacket.WriteInt((int) USERMANNERS.USERMANNERS_DEFAULT); // eUserManners
            cPacket.WriteLong(cContext.tStatInfo.nUserID); // USN , bot = - 1
            cPacket.WriteString(cContext.tStatInfo.szClanName, 26); // Clanname
            cPacket.WriteUShort(cContext.tStatInfo.nClanBackground); // BG 31
            cPacket.WriteUShort(cContext.tStatInfo.nClanOutline); // OUTLINE 172
            cPacket.WriteUShort(cContext.tStatInfo.nClanSymbol); // SYMBOL 138
            cPacket.WriteShort(0); // EVENT SYMBOL

            cPacket.WriteString(cContext.tStatInfo.szCallName, 13); // UserName, 13
            cPacket.WriteInt(nNametagFlag); // NameCard Flag 0 = show, -1 = don't show, nNameCardIndex1
            cPacket.WriteInt(nNametagColor); // NameCard, nNameCardIndex2
            
            cPacket.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind); // BadgeType(0:Sniper,1:Soldier,2:Scout,3:Elite,4:Assassin) no = 0
            cPacket.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind); // BadgeGrade no = 0
            
            cPacket.WriteBool(cContext.tStatInfo.bSpecialUser); // IsVIP
            cPacket.WriteByte(cContext.tStatInfo.byVIPLevel); // vip level
            cPacket.WriteShort(0); // ?
            cPacket.WriteBool(cContext.tStatInfo.bGreenCommunityUser); // green community
            cPacket.WriteByte((byte) cContext.tStatInfo.m_eChattingColor); // nColorChattingIndex
            cPacket.WriteByte((byte) cContext.tStatInfo.m_eNameColor); // nColorCallNameIndex
            
            var dwVVIPItemCount = cContext.cInven.GetVVIPItemCount();
            
            cPacket.WriteUInt(dwVVIPItemCount); // # of VVIP Items, dwVVIPItemCount
            for (var j = 0; j < 32; j++)
            {
                if (dwVVIPItemCount > j)
                {
                    cPacket.WriteInt(cRoomInfo.m_aUserVVIPItems[0][j].m_nItemIndex); // VVIP Item Index // 3561
                    cPacket.WriteByte(1); // levels, max = 10, nonavailble weapon = 1
                    cPacket.WriteByte(1);
                    cPacket.WriteByte(1);
                    cPacket.WriteByte(0);
                    // 34, 35: add refresh mission chance %d times
                    // 33: add 1 ammo each
                    // 32: 0.5 secs
                    // 31: 1 secs
                    cPacket.WriteShort(0); // special buff, 32, normally -1
                    cPacket.WriteShort(0);
                }
                else
                {
                    cPacket.WriteInt(0);
                    cPacket.WriteBytes(0, 8);
                }
            }

            cPacket.WriteInt(-1); // 名字背景是否有彩色下划线光环(0-3) no/bot = -1, nAchieveCallNameEffectValue
            cPacket.WriteInt(-1); // 名片周围是否有彩色光环(0-3) no/bot = -1, nAchieveNameCardEffectValue

            cPacket.WriteInt((int)cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_category); // AchievementType(0:COMBAT, 1:SYSTEM) bot = -1 (m_category)
            cPacket.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nIndex); // AchieveID (m_nIndex)
            cPacket.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nSubIndex); // AchieveLevel (m_nSubIndex)

            cPacket.WriteBool(cContext.tStatInfo.bQuickJoin); // 是否 为QuickJoin, is_globalroom_enter_

            cPacket.WriteInt(cContext.cInven.GetMainCharacter().GetIndex()); // Character Item Index

            cPacket.WriteByte(0); // RankLevel
            cPacket.WriteByte(0); // RankLevel2
            cPacket.WriteByte(0); // isShowRank
            cPacket.WriteByte(0); // isShowRank2
            
            // 0x0a, 9, 0x0b, 0x0c or 0x0d?? , bgType?
            cPacket.WriteInt(0); // 0x01, 0x02
            
            // Ring 1
            cPacket.WriteInt(-1); // 0x00, if have ring = 0?

            cPacket.WriteLong(0); // nItemSrl
            cPacket.WriteInt(0); // nItemIndex
            cPacket.WriteByte(1); // always??
            cPacket.WriteInt(-1); // new
            
            cPacket.WriteInt(-1); // 0x01
            cPacket.WriteInt(-1); // 0x02
            cPacket.WriteInt(0); // 0x0c
            
            cPacket.WriteInt(-1); // 0x01
            cPacket.WriteInt(-1); // 0x02
            cPacket.WriteInt(0); // 0x0c
            
            cPacket.WriteInt(-1); // 0x04
            cPacket.WriteInt(-1); // 0x02
            cPacket.WriteInt(0); // 0x05
            
            // Ring 2 ( Accessory Item[Display] )
            cPacket.WriteInt(-1);

            cPacket.WriteLong(0); // nItemSrl
            cPacket.WriteInt(0); // nItemIndex
            cPacket.WriteByte(1);
            cPacket.WriteInt(-1); // new

            cPacket.WriteInt(-1); // BUFF 1 TYPE
            cPacket.WriteInt(-1); // RARITY 1 (THE BIGGER THE LOWER) FROM 0~4
            cPacket.WriteInt(0); // BUFF 1 VALUE
            
            cPacket.WriteInt(-1);
            cPacket.WriteInt(-1);
            cPacket.WriteInt(0);
            
            cPacket.WriteInt(-1);
            cPacket.WriteInt(-1);
            cPacket.WriteInt(0);
            
            cPacket.WriteByte(0);
            cPacket.WriteByte(0);
            cPacket.WriteInt(0);
            cPacket.WriteInt(0);

            cPacket.WriteShort(cContext.tStatInfo.nSlotIndex);

            //var pCharacter = CCharacterManager.GetDefaultCharacterInstance(cContext.tStatInfo.lUSN);
            //var pBagItems = CStorageManager.UserBagItemInfos[cContext.tStatInfo.lUSN];

            // new profile display datas
            var cMainWeaponItem = cContext.cInven.GetMainSack().GetWeaponItem(WEAPON_CATEGORY.WC_MAIN, 0);

            cPacket.WriteByte(0);
            cPacket.WriteString(cContext.cInven.GetMainCharacter().GetItemCode(), 6);
            cPacket.WriteInt(cMainWeaponItem != null ? cMainWeaponItem.GetIndex() : -1); // mainweapon
            cPacket.WriteInt(0);
            cPacket.WriteInt(cContext.tStatInfo.nKill); // kill
            cPacket.WriteInt(cContext.tStatInfo.nDeath); // death
            
            cPacket.WriteByte(5); // + 681
            cPacket.WriteInt(0); // + 682 NOT FOUND
            cPacket.WriteInt(0); // + 686 NOT FOUND
            cPacket.WriteInt(0); // + 690 NOT FOUND
            cPacket.WriteBytes(0, 3); // + 694
            
            cPacket.WriteShort(0); // + 697
            cPacket.WriteByte(0); // + 699

            //cPacket.FinishBuffer();
        }

        public static void AddEmptyPlayerRoomInfo(ref CPacketWriter packet)
        {
            packet.WriteBytes(0, 700);
            //packet.CreateBuffer(700);
            //packet.FinishBuffer();
        }
        
        #endregion
        
        #region Util Methods

        public static void ConvertToDateTime(string datetimevar, out DateTime dt)
        {
            dt = new DateTime(
                int.Parse(datetimevar.Substring(0, 4)),
                int.Parse(datetimevar.Substring(4, 2)),
                int.Parse(datetimevar.Substring(6, 2)),
                int.Parse(datetimevar.Substring(8, 2)),
                int.Parse(datetimevar.Substring(10, 2)),
                int.Parse(datetimevar.Substring(12, 2)));
        }
        
        public static void ConvertToItemTime(string szDateTime, out ITEM_TIME itemtime)
        {
            itemtime.wYear = Convert.ToUInt16(szDateTime.Substring(0, 4));
            itemtime.wMonth = Convert.ToUInt16(szDateTime.Substring(4, 2));
            itemtime.wDay = Convert.ToInt32(szDateTime.Substring(6, 2));
            itemtime.wHour = Convert.ToUInt16(szDateTime.Substring(8, 2));
            itemtime.wMinute = Convert.ToUInt16(szDateTime.Substring(10, 2));
        }

        public static void CopyToSystemTime(DateTime dt, ref SYSTEMTIME systemtime)
        {
            systemtime.wYear = (ushort) dt.Year;
            systemtime.wMonth = (ushort) dt.Month;
            systemtime.wDayOfWeek = (ushort) dt.DayOfWeek;
            systemtime.wDay = (ushort) dt.Day;
            systemtime.wHour = (ushort) dt.Hour;
            systemtime.wMinute = (ushort) dt.Minute;
            systemtime.wSecond = (ushort) dt.Second;
            systemtime.wMilliseconds = (ushort) dt.Millisecond;
        }
        
        public static void CopyToItemTime(DateTime dt, ref ITEM_TIME itemtime)
        {
            itemtime.wYear = (ushort) dt.Year;
            itemtime.wMonth = (ushort) dt.Month;
            itemtime.wDay = (ushort) dt.Day;
            itemtime.wHour = (ushort) dt.Hour;
            itemtime.wMinute = (ushort) dt.Minute;
        }
        
        public static void CopyToItemTime(string szDateTime, ref ITEM_TIME itemtime)
        {
            itemtime.wYear = Convert.ToUInt16(szDateTime.Substring(0, 4));
            itemtime.wMonth = Convert.ToUInt16(szDateTime.Substring(4, 2));
            itemtime.wDay = Convert.ToInt32(szDateTime.Substring(6, 2));
            itemtime.wHour = Convert.ToUInt16(szDateTime.Substring(8, 2));
            itemtime.wMinute = Convert.ToUInt16(szDateTime.Substring(10, 2));
        }

        public static E_REWARD_TYPE GetRewardTypeByString(string szRewardType)
        {
            switch (szRewardType)
            {
                case "P":
                    return E_REWARD_TYPE.E_REWARD_TYPE_EMPTY;
                case "E":
                    return E_REWARD_TYPE.E_REWARD_TYPE_EP;
                case "I":
                    return E_REWARD_TYPE.E_REWARD_TYPE_ITEM;
                case "G":
                    return E_REWARD_TYPE.E_REWARD_TYPE_GP;
                case "C":
                    return E_REWARD_TYPE.E_REWARD_TYPE_COUPON;
                case "A":
                    return E_REWARD_TYPE.E_REWARD_TYPE_ALPHABET;
                case "F":
                    return E_REWARD_TYPE.E_REWARD_TYPE_FEVER;
                case "M":
                    return E_REWARD_TYPE.E_REWARD_TYPE_MP;
                default:
                    return E_REWARD_TYPE.E_REWARD_TYPE_NONE;
            }
        }

        #endregion
    } 
}
