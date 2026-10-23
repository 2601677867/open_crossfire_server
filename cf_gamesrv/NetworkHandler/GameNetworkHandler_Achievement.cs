using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Network.Packet;
using static Network.Protocol.SV_PK;
using static Network.Protocol.LG_PK;
using static Network.Protocol.MM_PK;
using static Network.Protocol.CHATTING_PK;
using static Network.Protocol.SP_PK;
using static Network.Protocol.P_IGC;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.MMACTION;
using static Network.Protocol.SPECTATING_PK;
using static Network.Protocol.GMS_PK;

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static string OnAchievementSystemPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_ACHIEVEMENT_LIST_REQ:
                    CAchievementSystem.GetInstance().onPacket_AchieveList(cContext, cPacket);
                    return "ACHIEVE_LIST_REQ";
                case PROTOCOL_ACHIEVEMENT_USERDATA_REQ:
                    CAchievementSystem.GetInstance().onPacket_AchieveUserData(cContext, cPacket);
                    return "ACHIEVE_USRDATA_REQ";
                case PROTOCOL_ACHIEVEMENT_PASSIVE_LIST_REQ:
                    CAchievementSystem.GetInstance().onPacket_PassiveList(cContext, cPacket);
                    return "ACHIEVE_PSV_LIST_REQ";
                default:
                    return null;
            }
        }
    }
}