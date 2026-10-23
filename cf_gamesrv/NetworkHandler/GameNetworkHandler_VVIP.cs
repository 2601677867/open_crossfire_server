using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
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
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static void OnVVIPColorChangeReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_VVIP_COLOR_CHANGE_REQ tVVIPColorChangeReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tVVIPColorChangeReq) );
            
            var tResult = new PROTO_VVIP_COLOR_CHANGE_RESULT();

            if (!cContext.tStatInfo.dicWeaponCC.TryGetValue(
                tVVIPColorChangeReq.tVVIPWeaponCC.lInvenSRL, 
                out var cWeaponCCInfo))
            {
                tResult.eResult = PROTO_VVIP_COLOR_CHANGE_RESULT.RESULT.VVIP_WEAPON_CC_CHANGE_ERROR;
                goto SEND_RESULT;
            }

            if (cWeaponCCInfo == null)
            {
                tResult.eResult = PROTO_VVIP_COLOR_CHANGE_RESULT.RESULT.VVIP_WEAPON_CC_CHANGE_ERROR;
                goto SEND_RESULT;
            }
            
            // Check Color

            for (var i = 0; i < P_SZ.MAX_VVIP_WEAPON_CC_PART_NUM; i++)
            {
                
            }

            if (cWeaponCCInfo.tWeaponCCInfo.aUnlockedColorSet[0] == 0)
            {
                tResult.eResult = PROTO_VVIP_COLOR_CHANGE_RESULT.RESULT.VVIP_WEAPON_CC_CHANGE_NOT_OWN_COLOR;
                goto SEND_RESULT;
            }
            
            //////////////

            if (!CVVIPWeaponCC.GetInstance().UpdateUserVVIPWeaponCC(cContext))
            {
                tResult.eResult = PROTO_VVIP_COLOR_CHANGE_RESULT.RESULT.VVIP_WEAPON_CC_CHANGE_ERROR;
                goto SEND_RESULT;
            }
            
            tResult.eResult = PROTO_VVIP_COLOR_CHANGE_RESULT.RESULT.VVIP_WEAPON_CC_CHANGE_SUCCESS;

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_VVIP_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_VVIP_COLOR_CHANGE_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnVVIPColorInfoReq(CMMUserContext cContext, CPacket cPacket)
        {
            var tResult = new PROTO_VVIP_COLOR_INFO_RESULT();
            tResult.eResult = PROTO_VVIP_COLOR_INFO_RESULT.RESULT.VVIP_WEAPON_CC_INFO_SUCCESS;
            tResult.wCount = 0;

            foreach (var item in cContext.tStatInfo.dicWeaponCC)
            {
                var cInfo = item.Value;
                tResult.aVVIPWeaponCC[tResult.wCount] = cInfo.tWeaponCCInfo;

                tResult.wCount++;
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_VVIP_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_VVIP_COLOR_INFO_RESULT);
            cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnVVIPBuyWeaponCCExPalette(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE tVVIPBuyWeaponCcExPalette = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tVVIPBuyWeaponCcExPalette) );
            
            var tResult = new PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT();

            var cWeaponItemInfo = CItemSystem.GetInstance().GetInfoByCode(tVVIPBuyWeaponCcExPalette.szWeaponItemCode);
            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tVVIPBuyWeaponCcExPalette.szItemID);
            
            if (cWeaponItemInfo == null || cItemInfo == null)
            {
                tResult.eResult = PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT.RESULT.FAILED;
                goto SEND_RESULT;
            }

            if (cItemInfo.GetPropertyVal() != IP_VVIP_EX_COLOR_SET)
            {
                tResult.eResult = PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT.RESULT.FAILED;
                goto SEND_RESULT;
            }
            
            if (cItemInfo.GetFuncVal().ToString() != cWeaponItemInfo.szItemId)
            {
                tResult.eResult = PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT.RESULT.FAILED;
                goto SEND_RESULT;
            }

            var szItemType = cItemInfo.GetItemTypeString();
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_BUY_CASH_ITEM, out var cParser,
                cContext.tStatInfo.nUserID, "11",
                tVVIPBuyWeaponCcExPalette.szItemID, szItemType, "-", "-", 
                cContext.tStatInfo.byVIPLevel != 0 ? "Y" : "N", -1);

            if (!bSuccess)
            {
                tResult.eResult = PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT.RESULT.FAILED;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                tResult.eResult = PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT.RESULT.FAILED;
                goto SEND_RESULT;
            }
            
            tResult.szItemID = tVVIPBuyWeaponCcExPalette.szItemID;
            tResult.eResult = PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT.RESULT.SUCCESS;
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_VVIP_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_VVIP_BUY_WEAPON_CC_EX_PALETTE_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
            
            /*cPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_VVIP_SYSTEM);
            cPacket.SetThirdClass(15);
            cPacket.WriteShort(0);
            cPacket.WriteBytes(0, 56);
            cPacket.WriteInt(2);
            CServer.SendMessage(cContext, cPacket);*/
        }

        private static void OnVVIPColorUnlock(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_VVIP_BUY_WEAPON_CC_EX_PALETTE tVVIPBuyWeaponCcExPalette = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tVVIPBuyWeaponCcExPalette) );
            
        }

        private static string OnVVIPSystemPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_VVIP_KILL_DEATH_ROLL_BACK_REQ:
                    OnVVIPKillDeathRollBack(cContext, cPacket);
                    return "VVIP_ROLL_BACK_REQ"; 
                case PROTOCOL_VVIP_COLOR_CHANGE_REQ:
                    OnVVIPColorChangeReq(cContext, cPacket);
                    return "VVIP_COLOR_CHANGE_REQ";
                case PROTOCOL_VVIP_COLOR_INFO_REQ:
                    OnVVIPColorInfoReq(cContext, cPacket);
                    return "VVIP_COLOR_INFO_REQ";
                case PROTOCOL_VVIP_COLOR_UNLOCK:
                    OnVVIPColorUnlock(cContext, cPacket);
                    return "VVIP_COLOR_UNLOCK";
                case PROTOCOL_VVIP_BUY_WEAPON_CC_EX_PALETTE:
                    OnVVIPBuyWeaponCCExPalette(cContext, cPacket);
                    return "VVIP_BUY_WEAPON_CC_EX_PALETTE";
                default:
                    return null;
            }
        }
    }
}