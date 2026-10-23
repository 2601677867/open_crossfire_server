using System;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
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
        private static void OnStorageList(CMMUserContext cContext, CPacket cPacket)
        {
            var tStorageListRet = new PROTO_STORAGE_LIST_RESULT();
            
            if (cContext.tStatInfo.nStorageItemCount <= 0)
                goto SEND_RESULT;
            
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_USER_STORAGE, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                tStorageListRet.m_nResult = 1;
                goto SEND_RESULT;
            }

            tStorageListRet.m_nStorageCount = cContext.tStatInfo.nStorageItemCount;
            tStorageListRet.m_StorageItems = new StorageItem[P_SZ.MAX_STORAGE_ITEM_NUM];
            while (cParser.Peek() && tStorageListRet.m_dwCount < P_SZ.MAX_STORAGE_ITEM_NUM)
            {
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_nContinueFlag = cParser.GetInt(1);
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_StorageSRL = cParser.GetLong(2);
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_szItemID = cParser.GetString(3);
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_szEndDate = cParser.GetString(4);
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_szRegDate = cParser.GetString(5);
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_szFromItemCode = cParser.GetString(6);
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_szGetItemCode = cParser.GetString(7);
                tStorageListRet.m_StorageItems[tStorageListRet.m_dwCount].m_nSentType = cParser.GetInt(8);
                tStorageListRet.m_dwCount++;
            }
            
            // 2|3: 日日任务奖励
            // 4|8: 悬赏任务奖励
            // 6: 挑战模式奖励
            // 13: 运营者赠送
            // 19|49: 
            // 50: 战场模式奖励
            // 60: 称呼系统奖励
            // 61: 活力值系统奖励
            // default: System

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_STORAGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_STORAGE_LIST_RESULT);
            cPacket.CopyToUserDataArea(tStorageListRet, tStorageListRet.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnStorageItemDelete(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_STORAGE_ITEM_DELETE tStorageItemDelete = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tStorageItemDelete) );
            
            var tStorageItemDeleteRet = new PROTO_STORAGE_ITEM_DELETE_RESULT();

            tStorageItemDeleteRet.m_StorageSRL = tStorageItemDelete.m_StorageSRL;
            tStorageItemDeleteRet.m_nStorageCount = cContext.tStatInfo.nStorageItemCount;

            var bSuccess = CServerDataManager.ExecuteGameSP(STORE_USER_STORAGE_DELETE, out var cParser);
            if (!bSuccess)
            {
                CServerLog.LogStorage(
                    "[ExecuteQuery Failed][{0}]",
                    CServerDataManager.GetQueryString(STORE_USER_STORAGE_DELETE));
                tStorageItemDeleteRet.m_nResult = 1;
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                if (cParser.Result == -1)
                    tStorageItemDeleteRet.m_nResult = 3;
                if (cParser.Result == -1)
                    tStorageItemDeleteRet.m_nResult = 4;
                else
                    tStorageItemDeleteRet.m_nResult = 1;

                CServerLog.LogStorage(
                    "[ExecuteQuery Failed dbqueryfailed][{0}], Error : {1}",
                    CServerDataManager.GetQueryString(STORE_USER_STORAGE_DELETE),
                    cParser.Result);
                goto SEND_RESULT;
            }

            if (cParser.Result == 0)
            {
                if (cContext.tStatInfo.nStorageItemCount > 0)
                    cContext.tStatInfo.nStorageItemCount--;
                else
                    cContext.tStatInfo.nStorageItemCount = 0;
                
                tStorageItemDeleteRet.m_nStorageCount = cContext.tStatInfo.nStorageItemCount;
            }
            else
            {
                tStorageItemDeleteRet.m_nResult = 1;
                CServerLog.LogStorage(
                    "OnStorageItemDelete DB Error : {0}, USN : {1}",
                    1, cContext.tStatInfo.nUserID);
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_STORAGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_STORAGE_ITEM_DELETE_RESULT);
            cPacket.CopyToUserDataArea(tStorageItemDeleteRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static bool CheckStorageMovement(CMMUserContext cContext, int nAddCnt)
        {
            uint dwTotalInvenCnt = 0;
            
            for (var i = 0; i < (int) ITEM_TYPE.MAX_ITEM_TYPE; i++)
            {
                var dwTypeCnt = cContext.cInven.GetItemCount((ITEM_TYPE) i);
                if (dwTypeCnt + nAddCnt >= P_SZ.MAX_LIST_ITEM)
                {
                    CServerLog.LogStorage(
                        "OnStorageItemInvenMovement CheckStorageMovement dwTypeCnt Error : {0} EA, ADD {1} EA",
                        dwTypeCnt, nAddCnt);
                    return false;
                }

                dwTotalInvenCnt += dwTypeCnt;
            }

            if (dwTotalInvenCnt + nAddCnt >= P_SZ.MAX_ITEM)
            {
                CServerLog.LogStorage(
                    "OnStorageItemInvenMovement CheckStorageMovement dwTypeCnt dwTotalInvenCnt : {0} EA, ADD {1} EA",
                    dwTotalInvenCnt, nAddCnt);
                return false;
            }

            return true;
        }
        
        private static unsafe void OnStorageItemMove(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_STORAGE_ITEM_MOVEMENT tStorageItemMovement = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tStorageItemMovement) );
            
            var tStorageItemMovementRet = new PROTO_STORAGE_ITEM_MOVEMENT_RESULT();

            if (!CheckStorageMovement(cContext, 1))
            {
                tStorageItemMovementRet.m_nResult = 2;
                CServerLog.LogStorage(
                    "OnStorageItemInvenMovement CheckStorageMovement Error : {0}, USN : {1}",
                    tStorageItemMovementRet.m_nResult, cContext.tStatInfo.nUserID);
                goto SEND_RESULT;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USER_STORAGE_ITEM_INSERT, out var cParser,
                cContext.tStatInfo.nUserID, tStorageItemMovement.m_StorageSRL);

            if (!bSuccess)
            {
                tStorageItemMovementRet.m_nResult = 1;
                CServerLog.LogStorage(
                    "[ExecuteQuery Failed][{0}]",
                    CServerDataManager.GetQueryString(STORE_USER_STORAGE_ITEM_INSERT));
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                switch (cParser.Result)
                {
                    case -1:
                        tStorageItemMovementRet.m_nResult = 3;
                        break;
                    case -2:
                        tStorageItemMovementRet.m_nResult = 4;
                        break;
                    case -3:
                        tStorageItemMovementRet.m_nResult = 6;
                        break;
                    default:
                        tStorageItemMovementRet.m_nResult = 1;
                        break;
                }
                
                CServerLog.LogStorage(
                    "[ExecuteQuery Failed dbqueryfailed][{0}], Error : {1}",
                    CServerDataManager.GetQueryString(STORE_USER_STORAGE_ITEM_INSERT),
                    cParser.Result);
                goto SEND_RESULT;
            }
            
            if (cParser.Result < 0)
            {
                tStorageItemMovementRet.m_InvenInfo.m_StorageSRL = tStorageItemMovement.m_StorageSRL;
                tStorageItemMovementRet.m_nResult = 1;
                CServerLog.LogStorage(
                    "OnStorageItemInvenMovement DB Error : {0}, srl : {1}",
                    tStorageItemMovementRet.m_nResult,
                    tStorageItemMovement.m_StorageSRL);
                goto SEND_RESULT;
            }

            tStorageItemMovementRet.m_InvenInfo.m_nContinueFlag = cParser.GetInt(1);
            tStorageItemMovementRet.m_InvenInfo.m_InvenSRL = cParser.GetLong(2);
            tStorageItemMovementRet.m_InvenInfo.m_szItemID = cParser.GetString(3);
            tStorageItemMovementRet.m_InvenInfo.m_szEndDate = cParser.GetString(4);
            tStorageItemMovementRet.m_InvenInfo.m_StorageSRL = cParser.GetLong(5);
            
            if (cContext.tStatInfo.nStorageItemCount > 0)
                cContext.tStatInfo.nStorageItemCount--;
            else
                cContext.tStatInfo.nStorageItemCount = 0;
            tStorageItemMovementRet.m_nStorageCount = cContext.tStatInfo.nStorageItemCount;
            
            var cItemInfo = CItemSystem.GetInstance().GetItemInfo(tStorageItemMovementRet.m_InvenInfo.m_szItemID, null);

            if (cItemInfo == null)
            {
                CServerLog.LogStorage("OnStorageItemInvenMovement GetItemInfo() Failed ");
                tStorageItemMovementRet.m_nResult = 5;
                goto SEND_RESULT;
            }

            var cSaleInfo = cItemInfo.GetSaleInfo(tStorageItemMovementRet.m_InvenInfo.m_szItemID);

            if (cSaleInfo == null)
            {
                CServerLog.LogStorage("OnStorageItemInvenMovement GetSaleInfo() Failed ");
                tStorageItemMovementRet.m_nResult = 5;
                goto SEND_RESULT;
            }
            
            // check if it is permenent char
            CItem cExistItem = null;
            
            if (cSaleInfo.wDayPeriod == 0 &&
                cSaleInfo.wMinutePeriod == 0 &&
                cItemInfo.eType == ITEM_TYPE.IT_CHAR)
            {
                cExistItem = cContext.cInven.GetItemByCode(ITEM_TYPE.IT_CHAR, cItemInfo.szItemCode);
                if (cExistItem != null)
                    tStorageItemMovementRet.m_InvenInfo.m_bExist = true;
            }

            var nItemIndex = cItemInfo.nIndex;
            if (cItemInfo.eType == ITEM_TYPE.IT_SACK)
            {
                tStorageItemMovementRet.m_InvenInfo.m_InvenSRL = nItemIndex - P_SZ.MAX_ITEM;
            }
            else if (cItemInfo.eType == ITEM_TYPE.IT_CHAR)
            {
                var nInvenSrl = GetDefaultDressInvenSrl(
                    cContext, nItemIndex, tStorageItemMovementRet.m_InvenInfo.m_szItemID,
                    ref tStorageItemMovementRet.m_InvenInfo.m_arrDefaultDressInvenSrl,
                    ref tStorageItemMovementRet.m_InvenInfo.m_arrDefaultFuncInvenSrl);
                tStorageItemMovementRet.m_InvenInfo.m_InvenSRL = nInvenSrl;
            }

            GetStorageItemTime(out var tItemTime, tStorageItemMovementRet.m_InvenInfo.m_szEndDate);

            var bPeriodItem = !cSaleInfo.bManualEquip;
            if ((cSaleInfo.wDayPeriod != 0 || cSaleInfo.wMinutePeriod != 0) && 
                 tStorageItemMovementRet.m_InvenInfo.m_nContinueFlag == 1)
            {
                cContext.cInven.StorageInvenMovement(
                    tStorageItemMovementRet.m_InvenInfo.m_szItemID,
                    tStorageItemMovementRet.m_InvenInfo.m_InvenSRL,
                    tStorageItemMovementRet.m_InvenInfo.m_arrDefaultDressInvenSrl,
                    tStorageItemMovementRet.m_InvenInfo.m_arrDefaultFuncInvenSrl,
                    nItemIndex,
                    0,
                    bPeriodItem,
                    &tItemTime);
            }
            else if (cExistItem == null)
            {
                cContext.cInven.BuyItem(
                    tStorageItemMovementRet.m_InvenInfo.m_szItemID,
                    tStorageItemMovementRet.m_InvenInfo.m_InvenSRL,
                    tStorageItemMovementRet.m_InvenInfo.m_arrDefaultDressInvenSrl,
                    tStorageItemMovementRet.m_InvenInfo.m_arrDefaultFuncInvenSrl,
                    nItemIndex,
                    0,
                    bPeriodItem);
            }

            var cItem = cContext.cInven.GetItemBySrl(
                cItemInfo.eType,
                tStorageItemMovementRet.m_InvenInfo.m_InvenSRL);

            if (cItem != null && tStorageItemMovementRet.m_InvenInfo.m_InvenSRL != 0)
            {
                tItemTime = cItem.GetItemTime().GetTime(0);
            }
            else
            {
                tItemTime = ConvertStorageItemTime(ref tItemTime);
            }

            tStorageItemMovementRet.m_InvenInfo.m_szEndDate = 
                string.Format("{0:0000}{1:00}{2:00}{3:00}{4:00}00",
                    tItemTime.wYear,
                    tItemTime.wMonth,
                    tItemTime.wDay,
                    tItemTime.wHour,
                    tItemTime.wMinute);

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_STORAGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_STORAGE_ITEM_MOVEMENT_RESULT);
            cPacket.CopyToUserDataArea(tStorageItemMovementRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static ITEM_TIME ConvertStorageItemTime(ref ITEM_TIME tItemTime)
        {
            if (tItemTime.wYear == 3000
                && tItemTime.wMonth == 12
                && tItemTime.wDay == 31
                && tItemTime.wHour == 23
                && tItemTime.wMinute == 59)
            {
                tItemTime.wYear = 2037;
                tItemTime.wMonth = 12;
                tItemTime.wDay = 31;
                tItemTime.wHour = 23;
                tItemTime.wMinute = 59;
            }
            
            if (tItemTime.wYear >= 2038)
            {
                tItemTime.wYear = 2037;
                tItemTime.wMonth = 12;
                tItemTime.wDay = 31;
                tItemTime.wHour = 23;
                tItemTime.wMinute = 59;
            }
            
            var date = new DateTime(
                tItemTime.wYear, tItemTime.wMonth, tItemTime.wDay,
                tItemTime.wHour, tItemTime.wMinute, 0);
            
            var tItemTimeOut = new ITEM_TIME();
            if (DateTime.Now < date)
            {
                var span = date - DateTime.Now;
                tItemTimeOut.wMinute = (ushort)span.Minutes;
                tItemTimeOut.wHour = (ushort)span.Hours;
                tItemTimeOut.wDay = (ushort)span.TotalDays;
            }

            return tItemTimeOut;
        }

        private static void GetStorageItemTime(out ITEM_TIME tItemTime, string szEndDate)
        {
            tItemTime = new ITEM_TIME();
            tItemTime.wYear = ushort.Parse(szEndDate.Substring(0, 4));
            tItemTime.wMonth = ushort.Parse(szEndDate.Substring(4, 2));
            tItemTime.wDay = ushort.Parse(szEndDate.Substring(6, 2));
            tItemTime.wHour = ushort.Parse(szEndDate.Substring(8, 2));
            tItemTime.wMinute = ushort.Parse(szEndDate.Substring(10, 2));
        }
         
        private static void OnStorageInvenMove(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_STORAGE_ITEM_MOVEMENT tStorageItemMovement = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tStorageItemMovement) );
            
            var tStorageInvenMovementRet = new PROTO_STORAGE_INVEN_MOVEMENT_RESULT();
            tStorageInvenMovementRet.m_InvenInfos = new StorageItemInven[P_SZ.MAX_STORAGE_MOVEMENT_NUM];
            
            if (!CheckStorageMovement(cContext, P_SZ.MAX_STORAGE_MOVEMENT_NUM))
            {
                tStorageInvenMovementRet.m_nResult = 2;
                CServerLog.LogStorage(
                    "OnStorageItemInvenMovement CheckStorageMovement Error : {0}, USN : {1}",
                    tStorageInvenMovementRet.m_nResult, cContext.tStatInfo.nUserID);
                goto SEND_RESULT;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_USER_STORAGE_INVENTORY_INSERT, out var cParser,
                cContext.tStatInfo.nUserID, P_SZ.MAX_STORAGE_MOVEMENT_NUM);

            if (!bSuccess)
            {
                tStorageInvenMovementRet.m_nResult = 1;
                CServerLog.LogStorage(
                    "[ExecuteQuery Failed][{0}]",
                    CServerDataManager.GetQueryString(STORE_USER_STORAGE_INVENTORY_INSERT));
                goto SEND_RESULT;
            }

            if (cParser.IsResultError())
            {
                CServerLog.LogStorage(
                    "[ExecuteQuery Failed dbqueryfailed][{0}], Error : {1}",
                    CServerDataManager.GetQueryString(STORE_USER_STORAGE_INVENTORY_INSERT),
                    cParser.Result);
                tStorageInvenMovementRet.m_nResult = 1;
                goto SEND_RESULT;
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_STORAGE_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_STORAGE_INVEN_MOVEMENT_RESULT);
            cPacket.CopyToUserDataArea(tStorageInvenMovementRet, tStorageInvenMovementRet.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static string OnStorageSystem(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_STORAGE_LIST:
                    OnStorageList(cContext, cPacket);
                    return "STORAGE_LIST"; 
                case PROTOCOL_STORAGE_ITEM_DELETE:
                    OnStorageItemDelete(cContext, cPacket);
                    return "STORAGE_ITEM_DELETE";
                case PROTOCOL_STORAGE_ITEM_MOVEMENT:
                    OnStorageItemMove(cContext, cPacket);
                    return "STORAGE_ITEM_MOVE";
                case PROTOCOL_STORAGE_INVEN_MOVEMENT:
                    OnStorageInvenMove(cContext, cPacket);
                    return "STORAGE_INVEN_MOVE";
                default:
                    return null;
            }
        }
    }
}