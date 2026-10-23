using cf_gamesrv.Log;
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
using static Network.Assert.ProtocolAssert;

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.NetworkHandler
{
    public class CSpectatingNetworkHandler : CBaseNetworkHandler
    {
        private static void OnRequestSpectatingRecommendationRoomList(CMMUserContext cContext, CPacket cPacket)
        {
            
        }

        private static int v_global = 1;
        
        private static void OnRequestSpectating(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REQUEST_SPECTATING tSpectating = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tSpectating) );
            
            CServerLog.GetLogger().info("OnRequestSpectating - usn {0}, requester {1}", 
                tSpectating.lTargetUSN, cContext.tStatInfo.nUserID);
            
            var tSpectateResult = new PROTO_REQUEST_SPECTATING_RESULT();

            switch (tSpectating.eReason)
            {
                case PROTO_REQUEST_SPECTATING.REASON.FROM_LOBBY:
                    tSpectateResult.eResult = PROTO_REQUEST_SPECTATING_RESULT.RESULT.CANNOT_SPECTATE;
                    break;
                case PROTO_REQUEST_SPECTATING.REASON.FROM_SPECTATE_BUDDY_BUTTON:
                    tSpectateResult.eResult = PROTO_REQUEST_SPECTATING_RESULT.RESULT.WRONG_ROOM_INFO;
                    break;
                default:
                    tSpectateResult.eResult = PROTO_REQUEST_SPECTATING_RESULT.RESULT.CANNOT_SPECTATE;
                    CServerLog.GetLogger().info("invalid tSpectating.eReason!!!");
                    break;
            }
            
            cPacket.SetFirstClass(PROTOCOL_SPECTATING);
            cPacket.SetSecondClass(PROTOCOL_SPECTATING_SECOND);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_SPECTATING_RESULT);
            cPacket.CopyToUserDataArea(tSpectateResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        public static void OnClientPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass()) 
            {
                case PROTOCOL_REQUEST_SPECTATING:
                    OnRequestSpectating(cContext, cPacket);
                    break;
                case PROTOCOL_REQUEST_SPECTATING_RECOMMENDATION_ROOM_LIST:
                    OnRequestSpectatingRecommendationRoomList(cContext, cPacket);
                    break;
            }
        }
    }
}