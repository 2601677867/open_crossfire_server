using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;

using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Manager
{
    public struct SLOTINFO
    {
        public bool bIsBoss;
        public bool bIsBots;
        public bool bIsObserver;
        public short nTeamIndex;
        public bool bReady;
        public bool bEntering;
        public bool bPlay;
        public bool bHosted;
        public bool bLeft;
        public bool bTempQualify;
        public bool bStartMember;
        public string szStartDate;
        public int nStartTime;
#if USE_CFVIP_SYSTEM
        public bool bSpecialUser;
        public byte cSpecialUserLevel; 
        public bool bGreenCommunityUser;
#endif
        public int nClientKey;
        public int nNameCardIndex1;
        public int nNameCardIndex2;
        public PROTO_MAIN_BADGE_INFO stMainBadgeInfo;
        public byte nColorCallNameIndex;
        public byte nColorChattingIndex;
        public uint dwVVIPItemCount;
        public VVIP_ITEM[] arrVVIPItemInfoIndex;
        public int nAchieveCallNameEffectValue;
        public int nAchieveNameCardEffectValue;
        public ST_ACHIEVE_DISPLAY achieveDisplayInfo;
        public PROTO_MYCLANINFO tClanInfo;
        public long nUserID;
        public bool is_globalroom_enter_;

        public SLOTINFO(bool bClear)
        {
            bIsBoss = false;
            bIsBots = false;
            bIsObserver = false;
            nNameCardIndex1 = -1;
            nNameCardIndex2 = -1;
            stMainBadgeInfo = new PROTO_MAIN_BADGE_INFO();
            nAchieveCallNameEffectValue = -1;
            nAchieveNameCardEffectValue = -1;
            achieveDisplayInfo = new ST_ACHIEVE_DISPLAY();
            achieveDisplayInfo.m_category = E_ACHIEVE_CATEGORY.E_AC_NONE;
            nTeamIndex = -1;
            bReady = false;
            bEntering = false;
            bPlay = false;
            nClientKey = -1;
            nUserID = -1;
            nColorCallNameIndex = 0;
            nColorChattingIndex = 0;
            dwVVIPItemCount = 0;
            arrVVIPItemInfoIndex = new VVIP_ITEM[MAX_VVIP_ITEM_NUM];
            tClanInfo = new PROTO_MYCLANINFO();
            is_globalroom_enter_ = false;
            bHosted = false;
            bLeft = true;
            bStartMember = false;
            bTempQualify = false;
            szStartDate = null;
            nStartTime = 0;
            
#if USE_CFVIP_SYSTEM
            bSpecialUser = false;
            cSpecialUserLevel = 0;
            bGreenCommunityUser = false;
#endif
        }

        public void InitHost(CMMUserContext cContext)
        {
            nClientKey = cContext.nClientKey;
            nUserID = cContext.tStatInfo.nUserID;
            bIsBoss = true;
            bHosted = true;
            bIsBots = false;
            bIsObserver = false;
            
#if USE_CFVIP_SYSTEM
            bSpecialUser = cContext.tStatInfo.bSpecialUser;
            cSpecialUserLevel = cContext.tStatInfo.byVIPLevel;
            bGreenCommunityUser = cContext.tStatInfo.bGreenCommunityUser;
#endif
            
            nNameCardIndex1 = cContext.tStatInfo.m_nNameCardIndex1;
            nNameCardIndex2 = cContext.tStatInfo.m_nNameCardIndex2;
            stMainBadgeInfo = cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo;
            nColorCallNameIndex = (byte) cContext.tStatInfo.m_eNameColor;
            cContext.tStatInfo.tAchieve.GetAchieveEffectValue(ref nAchieveCallNameEffectValue, ref nAchieveNameCardEffectValue);
            achieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
            bPlay = false;
            bStartMember = false;
            bTempQualify = true;
            dwVVIPItemCount = cContext.cInven.GetVVIPItemCount();
            CVVIPItem.CopyToStruct(cContext.cInven.GetVVIPItemList(), ref arrVVIPItemInfoIndex);
        }
    }
}