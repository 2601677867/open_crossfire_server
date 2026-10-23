using cf_gamesrv.Config;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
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
    public partial class CGameNetworkHandler
    {
        public static void OnRequestMileageEnter(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REQUEST_MILEAGE_ENTER tReqEnter = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReqEnter) );
            
            var tEnterRet = new PROTO_REQUEST_MILEAGE_ENTER_RESULT();

            if (tReqEnter.bySeasonNum == CMileageSystem.GetInstance().GetSeasonNum())
            {
                tEnterRet.eResult = PROTO_REQUEST_MILEAGE_ENTER_RESULT.RESULT.SUCCESS;
                tEnterRet.bySeasonNum = tReqEnter.bySeasonNum;
                tEnterRet.iMileagePoint = cContext.tStatInfo.nMileagePoint;
                tEnterRet.iNextResetTime = CMileageSystem.GetInstance().GetNextResetTime();
                tEnterRet.iDummy = 1;
            }
            else
            {
                tEnterRet.eResult = PROTO_REQUEST_MILEAGE_ENTER_RESULT.RESULT.FAILED;
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_MILEAGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_MILEAGE_ENTER_RES);
            cPacket.CopyToUserDataArea(tEnterRet);
            CServer.SendMessage(cContext, cPacket);
        }
    }
}