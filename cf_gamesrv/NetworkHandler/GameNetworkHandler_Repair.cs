using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Socket;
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
        private static void OnRepairItem(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REPAIR_ITEM tRepairReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRepairReq) );
            
            var tRepairRet = new PROTO_REPAIR_ITEM_RESULT();

            var cWeaponItem = (CWeaponItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, tRepairReq.nInvenSrl);
            if (cWeaponItem == null)
            {
                return;
            }

            if (!cWeaponItem.GetInfo().bRepairYN)
            {
                tRepairRet.eResult = REPAIRITEM.REPAIRITEM_IMPOSSIBLE;
                goto SEND_RESULT;
            }

            if (cWeaponItem.GetGauge() == cWeaponItem.GetInfo().nUseCount)
            {
                tRepairRet.eResult = REPAIRITEM.REPAIRITEM_ALREADY_FULL;
                goto SEND_RESULT;
            }

            if (cContext.tStatInfo.nGamePoint <= 0)
            {
                tRepairRet.eResult = REPAIRITEM.REPAIRITEM_NOMONEY;
                goto SEND_RESULT;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_REPAIR_ITEM, out var cParser, 
                cContext.tStatInfo.nUserID, 41, tRepairReq.nInvenSrl, 0);

            if (!bSuccess)
            {
                tRepairRet.eResult = REPAIRITEM.REPAIRITEM_FAIL;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result == -100)
                    tRepairRet.eResult = REPAIRITEM.REPAIRITEM_ALREADY_FULL;
                else if (cParser.Result == -1)
                    tRepairRet.eResult = REPAIRITEM.REPAIRITEM_NOMONEY;
                else
                    tRepairRet.eResult = REPAIRITEM.REPAIRITEM_FAIL;

                goto SEND_RESULT;
            }

            var nRepairPoint = (int) cParser.Result;
            var nFullGauge = cWeaponItem.GetInfo().nUseCount;
            var dRepairRate = cWeaponItem.GetInfo().dRepairRate;
            var nRealRepairPoint = (int) (nRepairPoint / dRepairRate);
            var nGauge = cWeaponItem.GetGauge();
            var nNewGauge = nGauge + 2 * nRealRepairPoint;
            if (nNewGauge > nFullGauge)
            {
                nNewGauge = nFullGauge;
            }
            
            cWeaponItem.SetGauge(nNewGauge, dRepairRate);

            tRepairRet.nInvenSrl = tRepairReq.nInvenSrl;
            tRepairRet.nNewGaugePercent = (short) (100 * nNewGauge / nFullGauge);
            if (nNewGauge > 0 && tRepairRet.nNewGaugePercent == 0)
                tRepairRet.nNewGaugePercent = 1;

            tRepairRet.nNewGaugeRepairMoney = cWeaponItem.GetRepairCost();
            tRepairRet.nSpendedGamePoint = nRepairPoint;
            cContext.tStatInfo.nGamePoint -= nRepairPoint;
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_REPAIR_ITEM_RESULT);
            cPacket.CopyToUserDataArea(tRepairRet);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnRepairAllItem(CMMUserContext cContext, CPacket cPacket)
        {
            var tRepairRet = new PROTO_REPAIR_ALLITEM_RESULT();
            tRepairRet.tProtoRepairItemData = new PROTO_REPAIR_ITEM_DATA[P_SZ.MAX_REPAIRALLITEM_COUNT];

            tRepairRet.nSpendedGamePoint = 0;
            tRepairRet.nRepairCnt = 0;
            tRepairRet.eResult = REPAIRALLITEM.REPAIRALLITEM_SUCCESS;

            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_WEAPON); i++)
            {
                var cWeaponItem = (CWeaponItem) cContext.cInven.GetItem(ITEM_TYPE.IT_WEAPON, i);
                var nCategory2 = cWeaponItem.GetInfo().nItemCategory2;
                if (nCategory2 >= 6 && nCategory2 <= 9) continue;
                if (!cWeaponItem.GetInfo().bRepairYN) continue;
                if (cWeaponItem.GetGauge() == cWeaponItem.GetInfo().nUseCount) continue;
                if (cContext.tStatInfo.nGamePoint <= 0) goto SEND_RESULT;

                var lInvenSRL = cWeaponItem.GetInvenSRL();
                
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    STORE_REPAIR_ITEM, out var cParser,
                    cContext.tStatInfo.nUserID, 41, lInvenSRL, 0);

                if (!bSuccess)
                {
                    tRepairRet.eResult = REPAIRALLITEM.REPAIRALLITEM_FAIL;
                    goto SEND_RESULT;
                }

                if (cParser.IsResultError())
                {
                    if (cParser.Result == -1)
                        tRepairRet.eResult = REPAIRALLITEM.REPAIRALLITEM_NOMONEY;
                    else
                        tRepairRet.eResult = REPAIRALLITEM.REPAIRALLITEM_FAIL;

                    if (cParser.Result == -100)
                    {
                        return;
                    }

                    goto SEND_RESULT;
                }
                
                var nRepairPoint = (int) cParser.Result;
                var nFullGauge = cWeaponItem.GetInfo().nUseCount;
                var dRepairRate = cWeaponItem.GetInfo().dRepairRate;
                var nRealRepairPoint = (int) (nRepairPoint / dRepairRate);
                var nGauge = cWeaponItem.GetGauge();
                var nNewGauge = nGauge + 2 * nRealRepairPoint;
                if (nNewGauge > nFullGauge)
                {
                    nNewGauge = nFullGauge;
                }
            
                cWeaponItem.SetGauge(nNewGauge, dRepairRate);
                
                tRepairRet.nSpendedGamePoint += nRepairPoint;
                tRepairRet.tProtoRepairItemData[tRepairRet.nRepairCnt].nInvenSrl = lInvenSRL;
                
                tRepairRet.tProtoRepairItemData[tRepairRet.nRepairCnt].nNewGaugePercent = (short) (100 * nNewGauge / nFullGauge);
                if (nNewGauge > 0 && tRepairRet.tProtoRepairItemData[tRepairRet.nRepairCnt].nNewGaugePercent == 0)
                    tRepairRet.tProtoRepairItemData[tRepairRet.nRepairCnt].nNewGaugePercent = 1;
                
                tRepairRet.tProtoRepairItemData[tRepairRet.nRepairCnt].nNewGaugeRepairMoney =
                    cWeaponItem.GetRepairCost();

                tRepairRet.nRepairCnt++;
            }
            
            SEND_RESULT:
            cContext.tStatInfo.nGamePoint -= tRepairRet.nSpendedGamePoint;
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_REPAIR_ALLITEM_RESULT);
            cPacket.CopyToUserDataArea(tRepairRet);
            CServer.SendMessage(cContext, cPacket);
        }
    }
}