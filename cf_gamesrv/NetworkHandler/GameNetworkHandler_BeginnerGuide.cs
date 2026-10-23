using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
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
    public partial class CGameNetworkHandler
    {
        private static void OnBeginnerGuideRewardReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_BEGINNER_GUIDE_REWARD_REQ tRewardReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRewardReq) );
            
            var tResult = new PROTO_BEGINNER_GUIDE_REWARD_RES();
            tResult.aReward = new ST_REWARD_ITEM_INFO[P_SZ.MAX_BEGINNER_GUIDE_REWARD_ITEM_COUNT];
            
            if (tRewardReq.wGuideType != cContext.tStatInfo.wBeginnerGuideType ||
                tRewardReq.wGuideLevel != cContext.tStatInfo.wBeginnerGuideLevel)
            {
                tResult.eResult = PROTO_BEGINNER_GUIDE_REWARD_RES.RESULT.BEGINNER_GUIDE_REWARD_FAIL;
                goto SEND_RESULT;
            }

            if (cContext.tStatInfo.bBeginnerGuideFinished)
            {
                tResult.eResult = PROTO_BEGINNER_GUIDE_REWARD_RES.RESULT.BEGINNER_GUIDE_REWARD_FAIL;
                goto SEND_RESULT;
            }

            if (!CBeginnerGuide.GetInstance().ProcessUserReward(cContext, ref tResult))
            {
                tResult.eResult = PROTO_BEGINNER_GUIDE_REWARD_RES.RESULT.BEGINNER_GUIDE_REWARD_FAIL;
                goto SEND_RESULT;
            }

            tResult.eResult = PROTO_BEGINNER_GUIDE_REWARD_RES.RESULT.BEGINNER_GUIDE_REWARD_SUCCESS;
            tResult.bFinished = cContext.tStatInfo.bBeginnerGuideFinished;
            tResult.wGuideType = cContext.tStatInfo.wBeginnerGuideType;
            tResult.wGuideLevel = cContext.tStatInfo.wBeginnerGuideLevel;

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BEGINNER_GUIDE);
            cPacket.SetThirdClass(PROTOCOL_BEGINNER_GUIDE_REWARD_RES);
            cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnBeginnerGuideEndReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_BEGINNER_GUIDE_END_REQ tEndReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tEndReq) );
            
            var tResult = new PROTO_BEGINNER_GUIDE_END_RES();

            if (tEndReq.bEnd)
            {
                cContext.tStatInfo.bBeginnerGuideFinished = true;
                tResult.bEnd = true;
            }
            
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BEGINNER_GUIDE);
            cPacket.SetThirdClass(PROTOCOL_BEGINNER_GUIDE_END_RES);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static string OnBeginnerGuidePacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_BEGINNER_GUIDE_REWARD_REQ:
                    OnBeginnerGuideRewardReq(cContext, cPacket);
                    return "BEGINNER_GUIDE_REWARD_REQ";
                case PROTOCOL_BEGINNER_GUIDE_END_REQ:
                    OnBeginnerGuideEndReq(cContext, cPacket);
                    return "BEGINNER_GUIDE_END_REQ";
                default:
                    return null;
            }
        }
    }
}