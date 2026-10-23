using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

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
    public class CBadgeSystemHandler : CBaseNetworkHandler
    {
        private static void ReqMainBadgeChange(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BADGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_MAINBADGE_CHANGE_RES);
        }

        private static void ReqUserBadgeInfo(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BADGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_USER_BADGE_INFO_RES);
            cPacket.CopyToUserDataArea(cContext.tStatInfo.tBadgeInfo);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void ReqBadgeInfo(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BADGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_BADGE_INFO_RES);
        }
        
        public static string OnPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_MAINBADGE_CHANGE_REQ:
                    ReqMainBadgeChange(cContext, cPacket);
                    return "MAINBADGE_CHANGE_REQ";
                case PROTOCOL_USER_BADGE_INFO_REQ:
                    ReqUserBadgeInfo(cContext, cPacket);
                    return "USER_BADGE_INFO_REQ";
                case PROTOCOL_BADGE_INFO_REQ:
                    ReqBadgeInfo(cContext, cPacket);
                    return "BADGE_INFO_REQ";
            }

            return null;
        }
    }
}