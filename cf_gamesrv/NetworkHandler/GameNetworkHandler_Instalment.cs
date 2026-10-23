using System.Collections.Generic;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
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
        private static void OnInstalmentInfoReq(CMMUserContext cContext, CPacket cPacket)
        {
            var tResult = new PROTO_INSTALMENT_INFO_RESULT();
            tResult.eResult = PROTO_INSTALMENT_INFO_RESULT.RESULT.SUCCESS;
            tResult.wCount = 0;

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_USER_INSTALLMENT_INFO, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                tResult.eResult = PROTO_INSTALMENT_INFO_RESULT.RESULT.FAILED;
                goto SEND_RESULT;
            }

            tResult.aInfos = new PROTO_INSTALMENT_WEAPON_INFO[P_SZ.MAX_INSTALMENT_ITEM_COUNT];
            while (cParser.Peek())
            {
                var lInvenSRL = cParser.GetLong(1);
                var szItemID = cParser.GetString(2);
                var nTotalCount = cParser.GetInt(3);
                var nPaidCount = cParser.GetInt(4);
                
                tResult.aInfos[tResult.wCount].lInvenSRL = lInvenSRL;
                tResult.aInfos[tResult.wCount].szItemID = szItemID;
                tResult.aInfos[tResult.wCount].nTotalCount = nTotalCount;
                tResult.aInfos[tResult.wCount].nPaidCount = nPaidCount;

                cContext.tStatInfo.cInstallmentInfo.Add(lInvenSRL, szItemID, nTotalCount, nPaidCount);

                tResult.wCount++;
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_INSTALMENT_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_INSTALMENT_INFO_RESULT);
            cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static string OnInstalmentPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_INSTALMENT_INFO_REQUEST:
                    OnInstalmentInfoReq(cContext, cPacket);
                    return "INSTALMENT_INFO_REQUEST";
                default:
                    return null;
            }
        }
    }
}