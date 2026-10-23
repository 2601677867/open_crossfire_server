using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Inventory.ItemTime;
using cf_gamesrv.Log;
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
        private static void OnReqDustBinList(CMMUserContext cContext)
        {
            var tResult = new PROTO_DUSTBIN_ITEM_INFO_RES();
            tResult.nResult = 0;
            tResult.wCount = 0;
            tResult.bChinaFlag = true;
            
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_USER_RECYCLE_BIN, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                tResult.nResult = 1;
                goto SEND_RESULT;
            }

            tResult.aItems = new PROTO_DUSTBIN_ITEM_INFO[P_SZ.MAX_DUSTBIN_ITEM_COUNT];
            while (cParser.Peek() && tResult.wCount < P_SZ.MAX_DUSTBIN_ITEM_COUNT)
            {
                tResult.aItems[tResult.wCount].nSRL = cParser.GetLong(1);
                tResult.aItems[tResult.wCount].nItemIndex = cParser.GetInt(2);
                tResult.aItems[tResult.wCount].nGauge = cParser.GetInt(3);
                
                CSharedMethod.ConvertToItemTime(cParser.GetString(4), out var tExpireTime);
                var cExpireTime = CItemTime.CreateItemTime(ref tExpireTime);
                tResult.aItems[tResult.wCount].tExpireTime = cExpireTime.GetTime(0);
                
                CSharedMethod.ConvertToItemTime(cParser.GetString(5), out var tDeleteTime);
                var cDeleteTime = CItemTime.CreateItemTime(ref tDeleteTime);
                tResult.aItems[tResult.wCount].tDeleteTime = cDeleteTime.GetTime(0);

                tResult.wCount++;
            }

            SEND_RESULT:
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_DUSTBIN);
            cPacket.SetThirdClass(PROTOCOL_DUSTBIN_ITEM_INFO_RES);
            cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
            CServer.SendMessage(cContext, cPacket);
            /*
            cPacket.WriteByte(0); // eResult?
            cPacket.WriteByte(1); // CN new
            cPacket.WriteShort(1); // Count
                
            cPacket.WriteLong(200); // lSrl (RECYLE_BIN dedicated)
            cPacket.WriteInt(662); // ItemIndex
            cPacket.WriteInt(99999); // ItemGauge
            
            cPacket.WriteShort(0);
            cPacket.WriteShort(0);
            cPacket.WriteInt(6); // Remaining Day (Item)
            cPacket.WriteShort(23); // Remaining Hour
            cPacket.WriteShort(56); // Remaining Minute
            
            cPacket.WriteShort(0);
            cPacket.WriteShort(0);
            cPacket.WriteInt(27); // Deletion Remaining Day
            cPacket.WriteShort(23); // ...
            cPacket.WriteShort(58); // ...
            */
        }

        private static void OnReqDustBinDelete(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_DUSTBIN_MOVE_TO_ITEM_REQ tDeleteReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tDeleteReq) );
            
            var tResult = new PROTO_DUSTBIN_MOVE_TO_ITEM_RES();
            tResult.nResult = 0;

            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(tDeleteReq.nItemIndex);
            if (cItemInfo == null)
            {
                tResult.nResult = 1;
                goto SEND_RESULT;
            }

            if (!cItemInfo.bDeleteYN)
            {
                tResult.nResult = 2;
                goto SEND_RESULT;
            }
            
            var cItem = cContext.cInven.GetItemBySrl(cItemInfo.eType, tDeleteReq.nInvenSRL);
            if (cItem == null)
            {
                tResult.nResult = 3;
                goto SEND_RESULT;
            }
            
            if (cItem.GetIndex() != tDeleteReq.nItemIndex)
            {
                tResult.nResult = 4;
                goto SEND_RESULT;
            }

            if (cItemInfo.eType == ITEM_TYPE.IT_WEAPON)
            {
                var cWeaponItem = (CWeaponItem) cItem;
                if (cWeaponItem.GetSack() != null)
                {
                    tResult.nResult = 5;
                    goto SEND_RESULT;
                }
            }
            else if (cItemInfo.eType == ITEM_TYPE.IT_CHAR)
            {
                var cCharItem = (CCharItem) cItem;
                if (cContext.tStatInfo.szDefaultCharId == cCharItem.GetItemID())
                {
                    tResult.nResult = 6;
                    goto SEND_RESULT;
                }
            }
            else if (cItemInfo.eType == ITEM_TYPE.IT_DRESS)
            {
                var cDressItem = (CDressItem) cItem;
                if (cDressItem.GetCharacterItem() != null)
                {
                    tResult.nResult = 7;
                    goto SEND_RESULT;
                }
            }
            else if (cItemInfo.eType == ITEM_TYPE.IT_FUNC)
            {
                var cFuncItem = (CFuncItem) cItem;
                if (cFuncItem.GetUseOn())
                {
                    tResult.nResult = 8; // already equipped
                    goto SEND_RESULT;
                }
            }
            
            tResult.nInvenSRL = tDeleteReq.nInvenSRL;
            tResult.tItem.nItemIndex = tDeleteReq.nItemIndex;

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USER_RECYCLE_BIN_INSERT, out var cParser,
                cContext.tStatInfo.nUserID,
                tDeleteReq.nInvenSRL,
                tDeleteReq.nItemIndex);

            if (!bSuccess)
            {
                tResult.nResult = 17; // unknown error
                goto SEND_RESULT;
            }
            
            if (cParser.IsResultError())
            {
                tResult.nResult = 22; // unknown error
                goto SEND_RESULT;
            }

            tResult.tItem.nSRL = cParser.Result;
            tResult.tItem.nItemIndex = cItem.GetIndex();
            tResult.tItem.nGauge = cItem.GetGauge();
            tResult.tItem.tExpireTime = cItem.GetItemTime().GetTime(0);
            tResult.tItem.tDeleteTime.wDay = 13;
            tResult.tItem.tDeleteTime.wHour = 23;
            tResult.tItem.tDeleteTime.wMinute = 59;

            if (!cContext.cInven.DeleteItem(cItemInfo.eType, cItem.m_nInvenIndex))
            {
                tResult.nResult = 33; // temporary error
                goto SEND_RESULT;
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_DUSTBIN);
            cPacket.SetThirdClass(PROTOCOL_DUSTBIN_MOVE_TO_ITEM_RES);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnReqDustBinRestore(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_DUSTBIN_MOVE_TO_INVEN_REQ tRestoreReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tRestoreReq) );
            var tResult = new PROTO_DUSTBIN_MOVE_TO_INVEN_RES();
            tResult.nResult = 0;

            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(tRestoreReq.nItemIndex);
            if (cItemInfo == null)
            {
                tResult.nResult = 1;
                goto SEND_RESULT;
            }

            if (!cItemInfo.bDeleteYN)
            {
                tResult.nResult = 2;
                goto SEND_RESULT;
            }
            
            if (cContext.cInven.GetItemCount(ITEM_TYPE.IT_WEAPON) >= P_SZ.MAX_LIST_ITEM - 1)
            {
                tResult.nResult = 14;
                goto SEND_RESULT;
            }
            
            if (cContext.cInven.GetItemCount(ITEM_TYPE.IT_DRESS) >= P_SZ.MAX_LIST_ITEM - 1)
            {
                tResult.nResult = 15;
                goto SEND_RESULT;
            }
            
            if (cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC) >= P_SZ.MAX_LIST_ITEM - 1)
            {
                tResult.nResult = 16;
                goto SEND_RESULT;
            }
            
            uint dwTotalInvenCnt = 0;
            
            for (var i = 0; i < (int) ITEM_TYPE.MAX_ITEM_TYPE; i++)
            {
                dwTotalInvenCnt += cContext.cInven.GetItemCount((ITEM_TYPE) i);
            }
            
            if (dwTotalInvenCnt >= P_SZ.MAX_ITEM - 1)
            {
                tResult.nResult = 9;
                goto SEND_RESULT;
            }
            
            tResult.nSRL = tRestoreReq.nSRL;

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USER_RECYCLE_BIN_RESTORE, out var cParser,
                cContext.tStatInfo.nUserID,
                tRestoreReq.nSRL,
                tRestoreReq.nItemIndex);

            if (!bSuccess)
            {
                tResult.nResult = 27;
                goto SEND_RESULT;
            }
            
            if (cParser.IsResultError())
            {
                switch (cParser.Result)
                {
                    case -2: // item expired
                        tResult.nResult = 25;
                        break;
                    case -3: // item delete expired
                        tResult.nResult = 26;
                        break;
                    case -4: // 5 min limit
                        tResult.nResult = 28;
                        break;
                    default:
                        tResult.nResult = 27;
                        break;
                }
                
                goto SEND_RESULT;
            }

            tResult.tInvenItem.nInvenSRL = cParser.GetLong(1);
            cItemInfo = CItemSystem.GetInstance().GetItemInfo(cParser.GetInt(2));
            tResult.tInvenItem.szItemID = cItemInfo.aPeriodItem[0].szItemId;
            tResult.tInvenItem.nDamage = 0;
            CSharedMethod.CopyToItemTime(cParser.GetString(4), ref tResult.tInvenItem.tExpireTime);

            if (cItemInfo.eType == ITEM_TYPE.IT_CHAR)
            {
                var b1 = CItemSystem.CopyDefaultDressInvenSrl(
                    tResult.tInvenItem.szItemID,
                    cContext,
                    ref tResult.tInvenItem.nDefaultDressInvenSrl);
                var b2 = CItemSystem.CopyDefaultFuncInvenSrl(
                    tResult.tInvenItem.szItemID,
                    cContext,
                    ref tResult.tInvenItem.nDefaultFuncInvenSrl);
                if (!b1 || !b2)
                {
                    tResult.nResult = 27; // temporary error
                    goto SEND_RESULT;
                }
            }

            cContext.cInven.BuyItem(
                tResult.tInvenItem.szItemID,
                tResult.tInvenItem.nInvenSRL,
                tResult.tInvenItem.nDefaultDressInvenSrl,
                tResult.tInvenItem.nDefaultFuncInvenSrl,
                -1,
                0,
                false);

            var cItem = cContext.cInven.GetItemBySrl(cItemInfo.eType, tResult.tInvenItem.nInvenSRL);
            if (cItem == null)
            {
                tResult.nResult = 27; // temporary error
                goto SEND_RESULT;
            }
            
            cItem.SetGauge(cParser.GetInt(3));

            tResult.tInvenItem.nGauge = cItem.GetGauge();
            cItem.GetItemTime().SetItemTime(ref tResult.tInvenItem.tExpireTime);
            tResult.tInvenItem.nRepairCost = cItem.GetRepairCost();
            tResult.tInvenItem.tExpireTime = cItem.GetItemTime().GetTime(0);

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_DUSTBIN);
            cPacket.SetThirdClass(PROTOCOL_DUSTBIN_MOVE_TO_INVEN_RES);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnReqDustBinDeleteDup(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_DUSTBIN_MOVE_TO_ITEM_DUP_REQ tDeleteDupReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tDeleteDupReq) );
            
            var tResult = new PROTO_DUSTBIN_MOVE_TO_ITEM_DUP_RES();
            tResult.nResult = 0;
            tResult.wCount = 0;
            tResult.aInvenSRL = new long[P_SZ.MAX_LIST_ITEM];

            var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(tDeleteDupReq.szItemCode);
            if (cItemInfo == null)
            {
                tResult.nResult = 17;
                goto SEND_RESULT;
            }

            tResult.nItemIndex = cItemInfo.nIndex;

            if (cItemInfo.eType == ITEM_TYPE.IT_FUNC)
            {
                for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
                {
                    var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                    if (cFuncItem.GetUseOn())
                    {
                        tResult.nResult = 8;
                        goto SEND_RESULT;
                    }
                }
            }

            var szSrlList = "";
            
            for (var i = 0; i < cContext.cInven.GetItemCount(cItemInfo.eType); i++)
            {
                var cItem = cContext.cInven.GetItem(cItemInfo.eType, i);

                if (cItem.IsSameItem(null, cItemInfo.szItemCode))
                {
                    var bEquipped = false;
                    for (var j = 0; j < tDeleteDupReq.wExceptionCount; j++)
                    {
                        if (cItem.GetInvenSRL() == tDeleteDupReq.aExceptionInvenSRL[j])
                            bEquipped = true;
                    }
                    
                    if (!bEquipped)
                    {
                        tResult.aInvenSRL[tResult.wCount] = cItem.GetInvenSRL();
                        tResult.wCount++;
                    }
                }
            }

            for (var i = 0; i < tResult.wCount; i++)
            {
                if (szSrlList != "") szSrlList += "/";
                szSrlList += tResult.aInvenSRL[i];
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USER_RECYCLE_BIN_INSERT_LIST, out var cParser,
                cContext.tStatInfo.nUserID,
                tResult.nItemIndex,
                tResult.wCount,
                szSrlList);
            
            if (!bSuccess || cParser.IsResultError())
            {
                CServerLog.GetLogger().error("DustBinDeleteDup: nSPErr {0}", cParser.Result);
                
                tResult.nResult = 22;
                goto SEND_RESULT;
            }

            // Delete items from server inventory...
            for (var i = 0; i < tResult.wCount; i++)
            {
                var cItem = cContext.cInven.GetItemBySrl(cItemInfo.eType, tResult.aInvenSRL[i]);
                if (cItem != null)
                    cContext.cInven.DeleteItem(cItemInfo.eType, cItem.m_nInvenIndex);
            }

            OnReqDustBinList(cContext);

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_DUSTBIN);
            cPacket.SetThirdClass(PROTOCOL_DUSTBIN_MOVE_TO_ITEM_DUP_RES);
            cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }

        private static string OnDustBinPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_DUSTBIN_ITEM_INFO_REQ:
                    OnReqDustBinList(cContext);
                    return "DUSTBIN_ITEM_INFO_REQ";
                case PROTOCOL_DUSTBIN_MOVE_TO_ITEM_REQ:
                    OnReqDustBinDelete(cContext, cPacket);
                    return "DUSTBIN_MOVE_TO_ITEM_REQ";
                case PROTOCOL_DUSTBIN_MOVE_TO_INVEN_REQ:
                    OnReqDustBinRestore(cContext, cPacket);
                    return "DUSTBIN_MOVE_TO_INVEN_REQ";
                case PROTOCOL_DUSTBIN_MOVE_TO_ITEM_DUP_REQ:
                    OnReqDustBinDeleteDup(cContext, cPacket);
                    return "DUSTBIN_MOVE_TO_ITEM_DUP_REQ";
                default:
                    return null;
            }
        }
    }
}