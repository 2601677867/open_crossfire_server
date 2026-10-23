using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;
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
        private static void SendWeeklyWeaponBoxOpenResult(CMMUserContext cContext, CPacket cPacket,
            PROTO_REQUEST_WEEKLY_WEAPON_BOX_OPEN_RESULT tResult)
        {
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_WEEKLY_WEAPON);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_WEEKLY_WEAPON_BOX_OPEN_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }

        public static unsafe void OnRequestWeeklyWeaponExtend(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REQUEST_WEEKLY_WEAPON_EXTEND tExtend = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tExtend) );
            
            var tResult = new PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT();

            var cWeaponItem = (CWeaponItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, tExtend.lInvenSrl);
            if (cWeaponItem == null)
            {
                tResult.eResult = PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT.RESULT.UNKNOWNERROR;
                goto SEND_RESULT;
            }

            var cWeeklyWeapon = cContext.tStatInfo.lstWeeklyWeapons.Find(x => x.lClientInvenSrl == tExtend.lInvenSrl);
            if (cWeeklyWeapon == null
                || cWeeklyWeapon.cInfo.cItemInfo.eType != ITEM_TYPE.IT_WEAPON
                || cWeeklyWeapon.cInfo.nPrice == 999999)
            {
                tResult.eResult = PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT.RESULT.UNKNOWNERROR;
                goto SEND_RESULT;
            }

            tResult.iBoxSrl = (byte) cWeeklyWeapon.iBoxSrl;

            if (cContext.tStatInfo.nCash < cWeeklyWeapon.cInfo.nPrice)
            {
                tResult.eResult = PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT.RESULT.MONEY_NOT_ENOUGH;
                goto SEND_RESULT;
            }

            var tOldItemTime = cWeaponItem.GetItemTime().GetTime(1);
            
            var dtExpire = new DateTime(
                tOldItemTime.wYear, tOldItemTime.wMonth, tOldItemTime.wDay,
                tOldItemTime.wMinute, tOldItemTime.wHour, 0).AddDays(7);

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_EXTEND_WEEKLY_WEAPON, out var cParser,
                cContext.tStatInfo.nUserID, cWeeklyWeapon.lSrl, cWeeklyWeapon.cInfo.cItemInfo.szItemCode,
                dtExpire.ToString("yyyyMMddHHmmss"));

            if (!bSuccess)
            {
                tResult.eResult = PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT.RESULT.UNKNOWNERROR;
                goto SEND_RESULT;
            }
            
            if (cParser.IsResultError())
            {
                CServerLog.LogWeeklyWeapon(
                    "extend item - usn {0}, item_code {1}, dberr {2}",
                    cContext.tStatInfo.nUserID, cWeeklyWeapon.cInfo.cItemInfo.szItemCode, cParser.Result);
                tResult.eResult = PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT.RESULT.UNKNOWNERROR;
                goto SEND_RESULT;
            }

            if (!CPayLetter.GetInstance().RequestDeductWW(cContext,
                cWeeklyWeapon.cInfo.cItemInfo.nIndex,
                cWeeklyWeapon.cInfo.cItemInfo.szItemId,
                cWeeklyWeapon.cInfo.nPrice,
                100))
            {
                CServerLog.LogWeeklyWeapon(
                    "extend item - usn {0}, item_code {1}, RequestDeductWW fail",
                    cContext.tStatInfo.nUserID, cWeeklyWeapon.cInfo.cItemInfo.szItemCode);
                tResult.eResult = PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT.RESULT.UNKNOWNERROR;
                goto SEND_RESULT;
            }
            
            CServerLog.LogWeeklyWeapon(
                "extend item - usn {0}, item_code {1}, new_inven_srl {2}",
                cContext.tStatInfo.nUserID, cWeeklyWeapon.cInfo.cItemInfo.szItemCode, cParser.Result);

            var tInst = new WEAPONITEM_INST();
            tInst.szItemCode = cWeeklyWeapon.cInfo.cItemInfo.szItemCode;
            tInst.lInvenSrl = cParser.Result;
            tInst.tItemTime = tOldItemTime;
            tInst.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
            tInst.nCurrentGauge = 0;
            
            var cExtendedWeaponItem = (CWeaponItem) cContext.cInven.AddItem(tInst);
            cExtendedWeaponItem.GetItemTime().IncreaseTime(7, 0);
            cExtendedWeaponItem.GetInst((PROTO_ITEM_INST*) tResult.tInstBuffer, 0);
            
            cContext.cInven.DeleteItem(ITEM_TYPE.IT_WEAPON, cWeaponItem.m_nInvenIndex);

            tResult.lInvenSrl = tExtend.lInvenSrl;
            cContext.tStatInfo.nCash -= cWeeklyWeapon.cInfo.nPrice;
            
            tResult.eResult = PROTO_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT.RESULT.SUCCESS;
            tResult.nRemainCash = cContext.tStatInfo.nCash;
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_WEEKLY_WEAPON);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_WEEKLY_WEAPON_EXTEND_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        public static void OnRequestWeeklyWeaponBoxOpenAll(CMMUserContext cContext, CPacket cPacket)
        {
            var tResult = new PROTO_REQUEST_WEEKLY_WEAPON_BOX_OPEN_ALL_RESULT();
            tResult.aResults = new WEEKLY_WEAPON_BOX_OPEN_RESULT[P_SZ.MAX_WEEKLY_WEAPON_COUNT];
            tResult.aWeapons = new PROTO_WEEKLY_WEAPON[P_SZ.MAX_WEEKLY_WEAPON_COUNT];
            
            for (var i = 0; i < P_SZ.MAX_WEEKLY_WEAPON_COUNT; i++)
            {
                tResult.aResults[i] = ProcessOpenWeeklyWeaponBox(cContext, i, ref tResult.aWeapons[i], false);
            }
            
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_WEEKLY_WEAPON);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_WEEKLY_WEAPON_BOX_OPEN_ALL_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static WEEKLY_WEAPON_BOX_OPEN_RESULT ProcessOpenWeeklyWeaponBox(
            CMMUserContext cContext, int iBoxSrl, 
            ref PROTO_WEEKLY_WEAPON tWeapon, bool bOpenItem = true)
        {
            if (cContext.tStatInfo.lstWeeklyWeapons.FindIndex(x => x.iBoxSrl == iBoxSrl) >= 0)
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.ALREADY_OPENED;
            }
            
            if (CWeeklyWeapon.GetInstance().IsGachaTypeItem(iBoxSrl) && !bOpenItem)
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.NOT_OPEN;
            }
            
            if (!CWeeklyWeapon.GetInstance().CheckBoxSrl(iBoxSrl))
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.NOT_EXISTS;
            }

            if (!CWeeklyWeapon.GetInstance().CanBoxBeOpen(iBoxSrl))
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.NOT_OPEN;
            }

            if (!CWeeklyWeapon.GetInstance().CheckOpenTime())
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.CANNOT_OPEN_ON_MONDAY_MORNING;
            }
            
            var bIsStorageFull = false;
            for (var i = 0; i < (int) ITEM_TYPE.MAX_ITEM_TYPE; i++)
            {
                var nItemCount = cContext.cInven.GetItemCount((ITEM_TYPE) i);
                if (nItemCount + P_SZ.MAX_GACHA_GROUP_NUM >= P_SZ.MAX_LIST_ITEM - 10)
                    bIsStorageFull = true;
            }

            if (bIsStorageFull)
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.INVENTORY_FULL;
            }

            var cWeeklyWeaponInfo = CWeeklyWeapon.GetInstance().GetRandomWeaponByBoxSrl(iBoxSrl);
            if (cWeeklyWeaponInfo == null)
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.UNKNOWNERROR;
            }
            
            var bGiveSuccess = CWeeklyWeapon.GetInstance()
                .GiveWeeklyWeapon(cContext, iBoxSrl, cWeeklyWeaponInfo, out var lInvenSrl, out var dtExpire);
            if (!bGiveSuccess)
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.UNKNOWNERROR;
            }

            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(cWeeklyWeaponInfo.cItemInfo.szItemId);
            if (cItemInfo == null)
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.UNKNOWNERROR;
            }
            
            cContext.cInven.BuyItem(cWeeklyWeaponInfo.cItemInfo.szItemId, lInvenSrl, null, null, 
                cWeeklyWeaponInfo.cItemInfo.nIndex, false);

            var cItem = cContext.cInven.GetItemBySrl(cItemInfo.eType, lInvenSrl);
            if (cItem == null)
            {
                return WEEKLY_WEAPON_BOX_OPEN_RESULT.UNKNOWNERROR;
            }
            cItem.SetWeeklyWeapon(true);

            if (cItemInfo.eType == ITEM_TYPE.IT_FUNC)
            {
                SetFuncItemUseOn(cContext, cItem.m_nInvenIndex, true);
            }

            var tsExpire = dtExpire - DateTime.Now;
            tWeapon.tItemTime.wDay = tsExpire.Days;
            tWeapon.tItemTime.wHour = (ushort) tsExpire.Hours;
            tWeapon.tItemTime.wMinute = (ushort) tsExpire.Seconds;

            tWeapon.byOpen = 1;
            
            tWeapon.tReward.eRewardType = E_REWARD_TYPE.E_REWARD_TYPE_ITEM;
            tWeapon.tReward.nItemIndex = cWeeklyWeaponInfo.cItemInfo.nIndex;
            tWeapon.tReward.szItemID = cWeeklyWeaponInfo.cItemInfo.szItemId;
            tWeapon.tReward.nInvenSrl = lInvenSrl;
            tWeapon.tReward.nItemCnt = 1;
            
            return WEEKLY_WEAPON_BOX_OPEN_RESULT.SUCCESS;
        }

        public static void OnRequestWeeklyWeaponBoxOpen(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REQUEST_WEEKLY_WEAPON_BOX_OPEN tRequest = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRequest) );
            
            var tResult = new PROTO_REQUEST_WEEKLY_WEAPON_BOX_OPEN_RESULT();

            tResult.byBoxSrl = tRequest.byBoxSrl;
            tResult.eResult = ProcessOpenWeeklyWeaponBox(cContext, tRequest.byBoxSrl, ref tResult.tWeapon);

            SendWeeklyWeaponBoxOpenResult(cContext, cPacket, tResult);
        }
        
        public static void OnRequestWeeklyWeaponInfo(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REQUEST_WEEKLY_WEAPON_INFO tRequest = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRequest) );
            
            var tResult = new PROTO_REQUEST_WEEKLY_WEAPON_INFO_RESULT();
            tResult.byFlag = tRequest.byRequestLoc;
            tResult.aWeaponItems = new WEEKLY_WEAPON_ITEM[P_SZ.MAX_WEEKLY_WEAPON_COUNT];
            foreach (var item in cContext.tStatInfo.lstWeeklyWeapons)
            {
                // item.Key -> BOX_SRL (zero-based)
                if (!item.bTransferred)
                {
                    tResult.aWeaponItems[item.iBoxSrl].szItemCode = item.cInfo.cItemInfo.szItemCode;
                }
                
                tResult.aWeaponItems[item.iBoxSrl].byIsOpen = 1;
            }
            
            tResult.aWeaponTypes = CWeeklyWeapon.GetInstance().GetWeeklyWeaponTypeInfos();
            tResult.iNextArriveTime = CWeeklyWeapon.GetInstance().GetNextArrivalTime();

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_WEEKLY_WEAPON);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_WEEKLY_WEAPON_INFO_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }
    }
}