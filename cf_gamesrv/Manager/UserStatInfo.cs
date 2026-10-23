using Network.ProtocolStruct;

using static Network.Protocol.P_SZ;
using static Network.Protocol.MM_PK;

namespace cf_gamesrv.Manager
{
    public struct stUserStatWeaponInfo
    {
        public string szItemCode;
        public long nnInvenSRL;
        public int nGauge;
    }

    public struct stUserStatInfo
    {
        public stUserStatWeaponInfo[,] tWeaponInfo;
        public int nEPBoost;
        public int nGPBoost;
        public bool bJoinGame;
        public short nChannelID;
        public short nRoomID;
        public int nWinGoal;
        public DEATHMATCHTYPE eWinCondition;
        public short nMapType;
        public bool bLeft;
        public int nClientKey;
        public long nUserID;
        public int nStartTime;
        public string szStartDate;
        public string szDefaultCharItemId;
        public string szTeam;
        public string szRAS;
        public string szPCBID;
        public string szMyIP;
        public bool bClanUser;
        public string szClanID;
        public PROTO_MYCLANINFO tClanInfo;
        public uint nGamePoint;
        public int nRankingLevel;
        public long nEP;
        public int nRP;
        public string szLastPlayDate;
        public PROTO_WEAPONBUYLIST tProtoWeaponBuyList;
        public int[] aWeaponBuyListItemGauge;
        public int nWeaponBuyListMainWeaponCnt;
        public int nWeaponBuyListSubWeaponCnt;
        public WEAPON_CATEGORY[] aWeaponBuyListItemCategory;
        public long[] aItemInEffectInvenSRL;
        public int[] aItemInEffectGauge;
        public int[] aItemInEffectItemIndex;
        public int nFunctionItemCount;
        public bool bIsObserver;
        public bool bLeagueGameRoom;
    }
    
    public class CUserStatInfo
    {
        public stUserStatInfo[] aStatInfo;

        public CUserStatInfo()
        {
            aStatInfo = new stUserStatInfo[SF_MAX_USER_IN_ROOM];
            for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
            {
                aStatInfo[i].nUserID = -1;
                aStatInfo[i].tWeaponInfo = new stUserStatWeaponInfo[MAX_SACK_PER_USER, 2];
                aStatInfo[i].aWeaponBuyListItemGauge = new int[MAX_WEAPONBUYLIST_SIZE];
                aStatInfo[i].aWeaponBuyListItemCategory = new WEAPON_CATEGORY[MAX_WEAPONBUYLIST_SIZE];
                aStatInfo[i].aItemInEffectInvenSRL = new long[MAX_FUNC_ITEM];
                aStatInfo[i].aItemInEffectGauge = new int[MAX_FUNC_ITEM];
                aStatInfo[i].aItemInEffectItemIndex = new int[MAX_FUNC_ITEM];
            }
        }
    }
}