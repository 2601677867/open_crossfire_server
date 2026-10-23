using System;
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
        private static void OnReqVVIPKillCounterInfo(CMMUserContext cContext, CPacket cPacket)
        {
            var tResult = new PROTO_VVIP_KILL_COUNTER_INFO_RES();
            tResult.wCount = 0;
            tResult.aKillCounter = new PROTO_VVIP_KILL_COUNTER_INFO[P_SZ.MAX_LIST_ITEM];
            
            tResult.bHaveCounterVVIPWeapon = cContext.tStatInfo.dicKillCounter.Count > 0;
            if (tResult.bHaveCounterVVIPWeapon)
            {
                foreach (var item in cContext.tStatInfo.dicKillCounter)
                {
                    tResult.aKillCounter[tResult.wCount].lInvenSrl = item.Key;
                    tResult.aKillCounter[tResult.wCount].nKill = item.Value;

                    tResult.wCount++;
                }
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_VVIP_KILL_COUNTER);
            cPacket.SetThirdClass(PROTOCOL_VVIP_KILL_COUNTER_INFO_RES);
            cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }

        private static string OnVVIPKillCounterPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_VVIP_KILL_COUNTER_INFO_REQ:
                    OnReqVVIPKillCounterInfo(cContext, cPacket);
                    return "VVIP_KILL_COUNTER_INFO_REQ";
                default:
                    return null;
            }
        }
    }
}