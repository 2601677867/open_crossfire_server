using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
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
        private static void OnHidden2SndSet(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_HIDDEN2_SND_SET_REQUEST tSndSetReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tSndSetReq) );
            
            var tResult = new PROTO_HIDDEN2_SND_SET_RESULT();

            if (cContext.tStatInfo.nUserID == -1) return;

            if (cContext.tStatInfo.bHasHidden2VolSetItem)
            {
                if (tSndSetReq.nVol_Environment > 100 ||
                    tSndSetReq.nVol_HumanHeard > 100 ||
                    tSndSetReq.nVol_HiddenHeard > 100)
                {
                    tResult.eResult = PROTO_HIDDEN2_SND_SET_RESULT.RESULT.HIDDEN2_SND_SET_VALUE_OVERFLOW;
                }
                else
                {
                    tResult.eResult = PROTO_HIDDEN2_SND_SET_RESULT.RESULT.HIDDEN2_SND_SET_SUCCESS;
                    cContext.tStatInfo.bUpdatedHidden2VolSet = true;
                    cContext.tStatInfo.nHidden2HumanVol = tSndSetReq.nVol_Environment;
                    cContext.tStatInfo.nHidden2GhostVol = tSndSetReq.nVol_HumanHeard;
                    cContext.tStatInfo.nHidden2EnvVol = tSndSetReq.nVol_HiddenHeard;
                }
            }
            else
            {
                tResult.eResult = PROTO_HIDDEN2_SND_SET_RESULT.RESULT.HIDDEN2_SND_SET_NO_FUNCTIONAL_ITEM;
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_HIDDEN2_SND_SET);
            cPacket.SetThirdClass(PROTOCOL_HIDDEN2_SND_SET_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }
    }
}