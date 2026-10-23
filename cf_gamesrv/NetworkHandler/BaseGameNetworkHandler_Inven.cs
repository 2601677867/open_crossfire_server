using System;
using System.Collections.Generic;
using cf_gamesrv.Inventory;
using cf_gamesrv.Inventory.Common;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Inventory.Sack;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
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
    public partial class CBaseGameNetworkHandler
    {
        public static bool SetFuncItemUseOn(CMMUserContext cContext, int nFuncItemIndex, bool bUseOn)
        {
            var bSuccess = cContext.cInven.SetFuncItemUseOn(nFuncItemIndex, bUseOn, out var aItems, out var nItemCount);

            var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, nFuncItemIndex);
            if (cFuncItem != null && 
                cFuncItem.GetPropertyVal() == IP_WAVE_ENCHANT_STABILISER && 
                cFuncItem.GetUseOn()) 
                return bSuccess;

            var bNameCardUpdated = false;

            if (!bSuccess) return false;
            
            for (var i = 0; i < nItemCount; i++)
            {
                cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, aItems[i]);
                if (cFuncItem == null) continue;

                string szFunctionUseOn;
                if (cFuncItem.GetUseOn())
                    szFunctionUseOn = "Y";
                else
                    szFunctionUseOn = "N";

                if (cFuncItem.IsWeeklyWeapon())
                {
                    var cWeeklyWeapon = cContext.tStatInfo.lstWeeklyWeapons.Find(x => x.lClientInvenSrl == cFuncItem.GetInvenSRL());
                    if (cWeeklyWeapon != null)
                    {
                        CServerDataManager.ExecuteGameQuery(
                            QUERY_UPDATE_WEEKLY_ITEM_FUNCTIONAL_USE, out _,
                            szFunctionUseOn, cContext.tStatInfo.nUserID, cWeeklyWeapon.lSrl);
                    }
                    else
                    {
                        CServerLog.GetLogger().error("critical! setfuncitemuseon not weekly item = null!!!");
                    }
                }
                else
                {
                    CServerDataManager.ExecuteGameQuery(
                        QUERY_UPDATE_ITEM_FUNCTIONAL_USE, out _,
                        szFunctionUseOn, cContext.tStatInfo.nUserID, cFuncItem.GetInvenSRL());
                }
               

                if (cFuncItem.GetPropertyVal() == IP_NAMECARD &&
                    cFuncItem.GetUseOn())
                {
                    cContext.tStatInfo.m_nNameCardIndex1 = 0;
                    cContext.tStatInfo.m_nNameCardIndex2 = cFuncItem.GetExtraVal();
                    cContext.tStatInfo.szNameCardItemCode = cFuncItem.GetItemCode();
                    bNameCardUpdated = true;
                }
                else if (cFuncItem.GetPropertyVal() == IP_NAMECARD &&
                         !cFuncItem.GetUseOn() &&
                         i < 1)
                {
                    // only if player deactivate namecard (i<1, at the first of list), we remove user namecard info
                    cContext.tStatInfo.m_nNameCardIndex1 = -1;
                    cContext.tStatInfo.m_nNameCardIndex2 = -1;
                    bNameCardUpdated = true;
                }
            }

            if (bNameCardUpdated)
            {
                if (cContext.tStatInfo.nChannelID != -1 && cContext.tStatInfo.nRoomID == -1)
                {
                    SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_CHANGE_NAMECARD, cContext);
                }
                else if (cContext.tStatInfo.nChannelID != -1 && cContext.tStatInfo.nRoomID != -1)
                {
                    CServerLog.GetLogger().debug(
                        "user {0} is in room, sending proto change channel user list", 
                        cContext.tStatInfo.nUserID);
                    
                    // find user in room
                    // [ FAIL - FIND USN(%u) szName(%s) ]
                    
                    var tProtoSetRoomNameCard = new PROTO_SET_ROOMNAMECARD();
                    NativeUtil.strncpy(ref tProtoSetRoomNameCard.szCharacterName,
                        cContext.tStatInfo.szCallName, P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
                    tProtoSetRoomNameCard.nNameCardIndex1 = cContext.tStatInfo.m_nNameCardIndex1;
                    tProtoSetRoomNameCard.nNameCardIndex2 = cContext.tStatInfo.m_nNameCardIndex2;

                    CMainServer.GetNetworkManager().BCastRoomLobbySend(cContext.nClientKey,
                        cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                        PROTOCOL_MM_FIRST, PROTOCOL_ROOM_SECOND, PROTOCOL_SET_ROOMNAMECARD,
                        tProtoSetRoomNameCard);
                    
                    var cPacket = new CPacket();
                    cPacket.Assemble(PROTOCOL_MM_FIRST, PROTOCOL_ROOM_SECOND, PROTOCOL_SET_ROOMNAMECARD);
                    cPacket.CopyToUserDataArea(tProtoSetRoomNameCard);
                    CServer.SendMessage(cContext, cPacket);
                }
                
                // TODO: ClanSystem::SendUserInfoChanged
                // reserved
                
                // BuddySystem::OnLocalUserInfoChanged
                CLocalBuddySystem.GetInstance().OnLocalUserInfoChanged();
            }

            return true;
        }
        
        public static int UseFuncItem(CMMUserContext cContext, long lInvenSrl, bool bUpdateDB)
        {
            if (cContext == null) return -1;
            
            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, lInvenSrl);
            if (cFuncItem == null) return -2;

            return UseFuncItem(cContext, cFuncItem.m_nInvenIndex, bUpdateDB);
        }
        
        public static int UseFuncItem(CMMUserContext cContext, long lInvenSrl)
        {
            if (cContext == null) return -1;
            
            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, lInvenSrl);
            if (cFuncItem == null) return -1;

            return UseFuncItem(cContext, cFuncItem.m_nInvenIndex, true);
        }

        private static int UseFuncItem(CMMUserContext cContext, int nInvenIndex, bool bUpdateDB)
        {
            if (cContext == null) return -1;
            
            var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, nInvenIndex);
            if (cFuncItem == null) return -1;

            // Check if this item is uncountable
            if (cFuncItem.GetGauge() == P_SZ.MAX_ITEM_GAUGE) return -1;

            var nUseCount = 1;
            cFuncItem.UseItem(ref nUseCount);
            if (nUseCount == 0) return -1;
            
            var tProtoUseFuncItemRet = new PROTO_USEFUNCITEM_RET();
            tProtoUseFuncItemRet.nInvenSrl = cFuncItem.GetInvenSRL();
            tProtoUseFuncItemRet.wLeftCount = cFuncItem.GetGauge();
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_USEFUNCITEM_RET);
            cPacket.CopyToUserDataArea(tProtoUseFuncItemRet);
            CServer.SendMessage(cContext, cPacket);

            if (tProtoUseFuncItemRet.wLeftCount == 0)
                cContext.cInven.DeleteItem(ITEM_TYPE.IT_FUNC, nInvenIndex);

            if (bUpdateDB)
                CServerDataManager.UseItem_ExecuteQuery(cContext.tStatInfo.nUserID,
                    new [] { tProtoUseFuncItemRet.nInvenSrl }, new [] { nUseCount }, 1);

            return tProtoUseFuncItemRet.wLeftCount;
        }
        
        public static bool GetInvenDataFromDBServerToSepQuery(CMMUserContext cContext, 
            out MMCONNECT_UNKNOWNERROR_DETAIL_INFO eErrorDetailInfo)
        {
            eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_DEFAULT_VALUE;
            
            var iStartTick = NativeUtil.GetTickCount();
            var szDateNow = DateTime.Now.ToString("yyyyMMddHHmmss");
            
            if (!CServerDataManager.AExecuteGameQuery(QUERY_UPDATE_SACK_EXPIRED, null, null,
                cContext.tStatInfo.nUserID, szDateNow))
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_UPDATE_SACK_EXPIRED;
                return false;
            }

            var bHasNameCardItem = false;

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_USERINVEN_NOTINPCB, out var tInvenQuery,
                cContext.tStatInfo.nUserID, szDateNow,
                "", "", "", "", "", "", "", "", "", "");
            
            if (!bSuccess)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_USERINVEN_NOTINPCB;
                return false;
            }

            if (tInvenQuery.IsResultError())
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_USERINVEN_NOTINPCB_2;
                return false;
            }

            cContext.tStatInfo.m_eNameColor = UCCCOLOR.UCCCOLOR_EMPTY;
            cContext.tStatInfo.m_eChattingColor = UCCCOLOR.UCCCOLOR_EMPTY;
            
            while (tInvenQuery.Peek())
            {
                var lInvenSrl = tInvenQuery.GetLong(1);
                var szItemType = tInvenQuery.GetString(2);
                var szItemCode = tInvenQuery.GetString(3);
                
                switch (szItemType)
                {
                    case "W":
                        var cWeaponItem = new WEAPONITEM_INST();

                        cWeaponItem.szItemCode = szItemCode;
                        cWeaponItem.lInvenSrl = lInvenSrl;
                        CSharedMethod.CopyToItemTime(tInvenQuery.GetString(5), ref cWeaponItem.tItemTime);
                        cWeaponItem.nGaugeBar = tInvenQuery.GetInt(6);
                        cWeaponItem.nCurrentGauge = cWeaponItem.nGaugeBar;

                        CItem pcItem = null;
                        if (szItemCode != P_SZ.g_szDefaultKnifeCode) // Knife
                        {
                            pcItem = cContext.cInven.AddItem(cWeaponItem);
                        }

                        if (pcItem != null && pcItem.GetInfo().nItemCategory1 == (int) WEAPON_CATEGORY.WC_MAIN)
                        {
                            cContext.cInven.SetHasMainWeapon(true);
                        }

                        break;
                    case "D":
                        var cBasicItem = new DRESSITEM_INST();

                        cBasicItem.szItemCode = szItemCode;
                        cBasicItem.lInvenSrl = lInvenSrl;
                        CSharedMethod.CopyToItemTime(tInvenQuery.GetString(5), ref cBasicItem.tItemTime);
                        cBasicItem.nGaugeBar = tInvenQuery.GetInt(6);
                        cBasicItem.nCurrentGauge = cBasicItem.nGaugeBar;

                        var szFuncUseYN = tInvenQuery.GetString(8);
                        
                        if (!CItemSystem.GetInstance().IsCharacterBasicDressItem(cBasicItem.szItemCode))
                            cContext.cInven.AddItem(cBasicItem);
                        
                        break;
                    case "F":
                        var cFuncItem = new FUNCITEM_INST();

                        cFuncItem.szItemCode = szItemCode;
                        cFuncItem.lInvenSrl = lInvenSrl;
                        CSharedMethod.CopyToItemTime(tInvenQuery.GetString(5), ref cFuncItem.tItemTime);
                        cFuncItem.nGaugeBar = tInvenQuery.GetInt(6);
                        cFuncItem.nCurrentGauge = cFuncItem.nGaugeBar;
                        cFuncItem.bFuncUse = tInvenQuery.GetString(8) == "Y";

                        if (cFuncItem.nGaugeBar > 0)
                        {
                            cContext.cInven.AddItem(cFuncItem);
                        }
                        
                        tInvenQuery.GetString(9); // REG_DATE
                        var szCharItemId = tInvenQuery.GetString(10);

                        var cItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, cFuncItem.lInvenSrl);
                        if (tInvenQuery.GetString(8) == "Y" && cItem != null)
                        {
                            if (cItem.GetPropertyVal() == IP_NAMECARD) // namecard
                            {
                                bHasNameCardItem = true;
                                cContext.tStatInfo.m_nNameCardIndex1 = 0;
                                cContext.tStatInfo.m_nNameCardIndex2 = cItem.GetExtraVal();
                                cContext.tStatInfo.szNameCardItemCode = cItem.GetItemCode();
                            }

                            if (cItem.GetPropertyVal() == IP_COLOR_CALLNAME ||
                                cItem.GetPropertyVal() == IP_NEW_COLOR_CALLNAME)
                            {
                                if (szCharItemId != "-")
                                    cContext.tStatInfo.m_eNameColor = (UCCCOLOR) Convert.ToInt32(szCharItemId);
                                // set user item color
                            }
                            
                            if (cItem.GetPropertyVal() == IP_COLOR_CHATTING ||
                                cItem.GetPropertyVal() == IP_NEW_COLOR_CHATTING)
                            {
                                if (szCharItemId != "-")
                                    cContext.tStatInfo.m_eChattingColor = (UCCCOLOR) Convert.ToInt32(szCharItemId);
                                // set user item color
                            }
                        }

                        if (cItem != null && cItem.GetPropertyVal() == IP_UCC_SPRAY)
                        {
                            cItem.SetUCCText(cContext.tStatInfo.szUCCSprayText1, cContext.tStatInfo.szUCCSprayText2);
                            cItem.SetUCCBackGroundIndex(cContext.tStatInfo.nUCCBackGroudIndex);
                            cItem.SetUCCTextColorIndex(cContext.tStatInfo.nUCCTextColorIndex);
                        }

                        if (cItem != null && cItem.GetPropertyVal() == IP_HIDDEN2_SOUND_SETTING)
                        {
                            cContext.tStatInfo.bHasHidden2VolSetItem = true;

                            if (szCharItemId == "-")
                            {
                                cContext.tStatInfo.nHidden2HumanVol = 50;
                                cContext.tStatInfo.nHidden2GhostVol = 50;
                                cContext.tStatInfo.nHidden2EnvVol = 50;
                            }
                            else
                            {
                                var aHidden2VolSettings = szCharItemId.Split('/');

                                if (aHidden2VolSettings.Length == 3)
                                {
                                    if (aHidden2VolSettings[0] == "M")
                                        cContext.tStatInfo.nHidden2HumanVol = 100;
                                    else
                                        cContext.tStatInfo.nHidden2HumanVol = Convert.ToInt32(aHidden2VolSettings[0]);
                                
                                    if (aHidden2VolSettings[1] == "M")
                                        cContext.tStatInfo.nHidden2GhostVol = 100;
                                    else
                                        cContext.tStatInfo.nHidden2GhostVol = Convert.ToInt32(aHidden2VolSettings[1]);
                                
                                    if (aHidden2VolSettings[2] == "M")
                                        cContext.tStatInfo.nHidden2EnvVol = 100;
                                    else
                                        cContext.tStatInfo.nHidden2EnvVol = Convert.ToInt32(aHidden2VolSettings[2]);
                                }
                                else
                                {
                                    CServerLog.GetLogger().error(
                                        "GetInvenDataFromDBToSepQuery : HIDDEN2 Snd Set Vol Settings Length Error");
                                }
                            }
                            
                        }
                        
                        break;
                }

                var index = tInvenQuery.GetInt(11);
                if (index >= 0 && index < P_SZ.MAX_WEAPONBUYLIST_SIZE)
                {
                    if (cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[index] == -1)
                        cContext.tStatInfo.tProtoWeaponBuyList.aWeaponInvenSrl[index] = lInvenSrl;
                }
                else
                {
                    //if (szItemType == "W")
                    //    CServerLog.GetLogger().error(
                    //        "[CF_WEAPONBUYLIST_DB_ERROR(index >= 0 && index < MAX_WEAPONBUYLIST_SIZE)][index = {0}]",
                    //        index);
                }
            }

            CWaveMode.GetInstance().LoadInven(cContext.cInven, cContext.tStatInfo.nUserID);

            bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_EXPIRED_ITEM_INVEN, out var tExpiredItemQuery,
                cContext.tStatInfo.nUserID, szDateNow, "20110721235959");

            if (!bSuccess)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_EXPIRED_ITEM_INVEN;
                return false;
            }

            if (tExpiredItemQuery.RowCount < 0)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_EXPIRED_ITEM_INVEN_2;
                return false;
            }

            var tProtoExpiredItems = new PROTO_EXPIRED_ITEMS();
            tProtoExpiredItems.nSackSrl = new List<short>();
            tProtoExpiredItems.nItemSrl = new List<long>();
            tProtoExpiredItems.szCharCode = new List<string>();
            
            var tProtoExpiredItemsLogout = new PROTO_EXPIRED_ITEMS_LOGOUT();
            tProtoExpiredItemsLogout.aItemCodes = new EXPIRED_ITEM_LOGOUT[996];
            
            while (tExpiredItemQuery.Peek())
            {
                var lInvenSrl = tExpiredItemQuery.GetLong(1);
                tProtoExpiredItems.nItemCount++;
                tProtoExpiredItems.nItemSrl.Add(lInvenSrl);
                
                var szItemCode = tExpiredItemQuery.GetString(2);
                tProtoExpiredItemsLogout.nItemCount++;
                //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount].byDummy06 = 0;
                //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount].byDummy07 = 0;
                //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount].byDummy08 = 0;
                //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount].byDummy09 = 0;
                //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount++].szDisplayItemCode = szItemCode;
                tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount++].szItemCode = szItemCode;
            }

            var aExpiredParts = new long[P_SZ.MAX_DRESS_PART, P_SZ.MAX_DRESS_LAYER];
            
            bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_EXPIRED_CHARACTER, out var tExpiredCharQuery,
                cContext.tStatInfo.nUserID, szDateNow, "20090929235959");
            
            if (!bSuccess)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_EXIRED_CHARACTER;
                return false;
            }

            if (tExpiredCharQuery.IsResultError())
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_EXIRED_CHARACTER_2;
                return false;
            }
            
            while (tExpiredCharQuery.Peek())
            {
                var szCharItemId = tExpiredCharQuery.GetString(1);

                var nDressItemIndex = 0;
                if (cContext.tStatInfo.szDefaultCharId == szCharItemId)
                {
                    for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
                    for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j ++)
                    {
                        var lDressPartInvenSrl = tExpiredCharQuery.GetLong(2 + nDressItemIndex);
                        aExpiredParts[i, j] = lDressPartInvenSrl;
                        nDressItemIndex++;
                    }
                }
                else
                {
                    for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
                    for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j++)
                    {
                        tExpiredCharQuery.GetLong(2 + nDressItemIndex);
                        nDressItemIndex++;
                    }
                }

                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szCharItemId);
                if (cItemInfo != null)
                {
                    tProtoExpiredItems.nCharCount++;
                    tProtoExpiredItems.szCharCode.Add(cItemInfo.szItemCode);

                    //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount].byDummy = 1;
                    //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount++].szItemCode =
                    //    cItemInfo.szItemCode;
                }

            }

            if (!bHasNameCardItem)
            {
                cContext.tStatInfo.m_nNameCardIndex1 = -1;
                cContext.tStatInfo.m_nNameCardIndex2 = -1;
                cContext.tStatInfo.szNameCardItemCode = "";
            }
            
            bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_USERCHAR, out var tUserCharQuery,
                cContext.tStatInfo.nUserID, szDateNow);
            
            if (!bSuccess)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_USERCHAR;
                return false;
            }

            if (tUserCharQuery.IsResultError())
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_USERCHAR_2;
                return false;
            }

            while (tUserCharQuery.Peek())
            {
                var tCharItem = new CHARITEM_INST();

                tCharItem.szItemId = tUserCharQuery.GetString(1);
                
                var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tCharItem.szItemId);
                var cCharItemInfo = CItemSystem.GetInstance().GetCharItemInfo(cItemInfo.szItemCode);

                if (cCharItemInfo != null)
                {
                    for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
                    {
                        if (cItemInfo.aDressPartsItemId[i] == "-") continue;

                        var tDressItem = new DRESSITEM_INST();
                        tDressItem.szItemCode = cCharItemInfo.aCharPartsItemCode[i];
                        tDressItem.szItemId = cCharItemInfo.aCharPartsItemId[i];
                        tDressItem.lInvenSrl = cContext.CreateVirtualInvenSrl();
                        tDressItem.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
                        tDressItem.tItemTime.wYear = 3000;
                        tDressItem.tItemTime.wMonth = 12;
                        tDressItem.tItemTime.wDay = 31;
                        tDressItem.tItemTime.wHour = 23;
                        tDressItem.tItemTime.wMinute = 59;

                        var cDressItem = (CDressItem) cContext.cInven.AddItem(tDressItem);
                        if (cDressItem != null) cDressItem.SetDefaultFuncItem(true);
                    }
                }

                var szEffEndDate = tUserCharQuery.GetString(3);
                var bPeriodCharacter = szEffEndDate != "30001231235959";
                
                if (bPeriodCharacter)
                {
                    ushort.TryParse(szEffEndDate.Substring(0, 4), out tCharItem.tItemTime.wYear);
                    ushort.TryParse(szEffEndDate.Substring(4, 2), out tCharItem.tItemTime.wMonth);
                    int.TryParse(szEffEndDate.Substring(6, 2), out tCharItem.tItemTime.wDay);
                    ushort.TryParse(szEffEndDate.Substring(8, 2), out tCharItem.tItemTime.wHour);
                    ushort.TryParse(szEffEndDate.Substring(10, 2), out tCharItem.tItemTime.wMinute);
                }

                var nDressIndex = 0;
                for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
                for (var j = 0; j < P_SZ.MAX_DRESS_LAYER; j ++)
                {
                    tCharItem.nDefaultDressInvenSrl[i, j] = tUserCharQuery.GetLong(4 + nDressIndex);
                    nDressIndex++;
                }

                var cDefaultFuncItemInfo = CItemSystem.GetInstance().GetDefaultFuncItemInfo(cItemInfo.szItemCode);
                if (cDefaultFuncItemInfo != null)
                {
                    for (var i = 0; i < P_SZ.MAX_PERIOD_CHAR_FUNC; i++)
                    {
                        if (cDefaultFuncItemInfo.aDefaultFuncItemId[i] == null ||
                            cDefaultFuncItemInfo.aDefaultFuncItemId[i] == "-") continue;

                        var cFuncItemInfo = CItemSystem.GetInstance().GetInfoByID(cDefaultFuncItemInfo.aDefaultFuncItemId[i]);
                        if (cFuncItemInfo == null) continue;

                        var tFuncItem = new FUNCITEM_INST();
                        tFuncItem.szItemCode = cFuncItemInfo.szItemCode;
                        tFuncItem.szItemId = cFuncItemInfo.aPeriodItem[0].szItemId;
                        tFuncItem.lInvenSrl = cContext.CreateVirtualInvenSrl();
                        tFuncItem.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
                        tFuncItem.tItemTime.wYear = 3000;
                        tFuncItem.tItemTime.wMonth = 12;
                        tFuncItem.tItemTime.wDay = 31;
                        tFuncItem.tItemTime.wHour = 23;
                        tFuncItem.tItemTime.wMinute = 59;
                        tFuncItem.bFuncUse = false;
                        
                        tCharItem.nDefaultFuncInvenSrl[i] = tFuncItem.lInvenSrl;
                        var cFuncItem = (CFuncItem) cContext.cInven.AddItem(tFuncItem);
                        if (cFuncItem != null) cFuncItem.SetDefaultFuncItem(true);
                    }
                }
                
                var cCharItem = (CCharItem) cContext.cInven.AddItem(tCharItem);
                if (cCharItem != null) cCharItem.SetPeriodCharacter(bPeriodCharacter);
            }

            bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_SELECT_USERSACK, out var tSackQuery,
                cContext.tStatInfo.nUserID);
            
            if (!bSuccess)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_USERSACK;
                return false;
            }

            if (tSackQuery.RowCount < 0)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_QUERY_SELECT_USERSACK_2;
                return false;
            }

            var aUse = new bool[P_SZ.MAX_SACK_PER_USER];
            while (tSackQuery.Peek())
            {
                var tStartDate = new ITEM_TIME();
                var tSackInst = new SACK_INST();
                var tSackItem = new SACKITEM_INST();

                tSackInst.nSackSRL = tSackQuery.GetInt(1);
                var nSackIndex = tSackInst.nSackSRL + 1;
                
                tSackItem.szItemCode = "D" + nSackIndex.ToString("0000");
                aUse[tSackInst.nSackSRL] = true;

                var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(tSackItem.szItemCode);
                if (cItemInfo == null) break;

                tSackItem.lInvenSrl = cItemInfo.nIndex - P_SZ.MAX_ITEM_10;
                
                tSackInst.szCode = tSackItem.szItemCode;
                
                var szEffStartDate = tSackQuery.GetString(3);
                CSharedMethod.CopyToItemTime(szEffStartDate, ref tStartDate);
                
                var szEffEndDate = tSackQuery.GetString(4);
                CSharedMethod.CopyToItemTime(szEffEndDate, ref tSackInst.Time);
                tSackItem.tItemTime = tSackInst.Time;

                var tKnifeItem = new WEAPONITEM_INST();
                tKnifeItem.szItemCode = P_SZ.g_szDefaultKnifeCode;
                tKnifeItem.lInvenSrl = cContext.CreateVirtualInvenSrl();
                tKnifeItem.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
                tKnifeItem.tItemTime.wYear = 3000;
                tKnifeItem.tItemTime.wMonth = 12;
                tKnifeItem.tItemTime.wDay = 31;
                tKnifeItem.tItemTime.wHour = 23;
                tKnifeItem.tItemTime.wMinute = 59;
                
                var cKnifeItem = (CWeaponItem) cContext.cInven.AddItem(tKnifeItem);
                if (cKnifeItem != null) cKnifeItem.SetDefaultFuncItem(true);

                var nQueryIndex = 0;
                for (var i = 0; i < (int) WEAPON_CATEGORY.MAX_WEAPON_CATEGORY; i ++)
                for (var j = 0; j < P_SZ.g_aWeaponSlotCount[i]; j++)
                {
                    var lSlotInvenSrl = tSackQuery.GetLong(6 + nQueryIndex);
                    tSackInst.aaWeaponItemInvenSRL[i, j] = lSlotInvenSrl;
                    
                    nQueryIndex++;
                    if (i == (int) WEAPON_CATEGORY.WC_KNIFE && j == 0)
                    {
                        if (tSackInst.aaWeaponItemInvenSRL[i, 0] != 0)
                        {
                            if (cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON,
                                tSackInst.aaWeaponItemInvenSRL[i, 0]) == null)
                                tSackInst.aaWeaponItemInvenSRL[i, 0] = tKnifeItem.lInvenSrl;
                        }
                        else
                        {
                            tSackInst.aaWeaponItemInvenSRL[i, 0] = tKnifeItem.lInvenSrl;
                        }
                    }
                }

                cContext.cInven.AddSack(tSackInst);
                var cSack = cContext.cInven.GetSack(tSackInst.nSackSRL);
                if (cSack.IsEnabled())
                {
                    tSackItem.nGaugeBar = 0;
                    cContext.cInven.AddItem(tSackItem);
                }

                tSackQuery.GetString(12); // REG_DATE
                
                var szExpiredCheckDate = tSackQuery.GetString(13); // EXPIRED_CHECK_DATE
                if (string.CompareOrdinal(szEffEndDate, szDateNow) < 0 && // already expired
                    string.CompareOrdinal(szExpiredCheckDate, szEffEndDate) < 0 && // have not checked yet
                    string.CompareOrdinal(szExpiredCheckDate, "20110721235959") > 0)
                {
                    tProtoExpiredItems.nSackCount++;
                    tProtoExpiredItems.nSackSrl.Add((short)tSackInst.nSackSRL);
                    //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount].byDummy = 1;
                    //tProtoExpiredItemsLogout.aItemCodes[tProtoExpiredItemsLogout.nItemCount].szItemCode =
                    //    tSackInst.szCode;
                    //tProtoExpiredItemsLogout.nItemCount++;
                }
            }

            var bFlag = false;
            if (cContext.cInven.GetSackCount() < P_SZ.MAX_SACK_PER_USER && 
                cContext.cInven.GetSackCount() > 0)
            {
                for (var i = 4; i < P_SZ.MAX_SACK_PER_USER; i++)
                {
                    if (cContext.cInven.GetSackByBagIndex(i) != null)
                    {
                        bFlag = true;
                        continue;
                    }
                    
                    var tSackInst = new SACK_INST();
                    var tSackItem = new SACKITEM_INST();

                    tSackInst.nSackSRL = i;
                    var nSackIndex = i + 1;
                    tSackItem.szItemCode = "D" + nSackIndex.ToString("0000");

                    var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(tSackItem.szItemCode);
                    if (cItemInfo == null) continue;

                    tSackItem.lInvenSrl = cItemInfo.nIndex - P_SZ.MAX_ITEM_10;
                
                    tSackInst.szCode = tSackItem.szItemCode;
                    tSackInst.Time = new ITEM_TIME();

                    var tKnifeItem = new WEAPONITEM_INST();
                    tKnifeItem.szItemCode = P_SZ.g_szDefaultKnifeCode;
                    tKnifeItem.lInvenSrl = cContext.CreateVirtualInvenSrl();
                    tKnifeItem.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
                    tKnifeItem.tItemTime.wYear = 3000;
                    tKnifeItem.tItemTime.wMonth = 12;
                    tKnifeItem.tItemTime.wDay = 31;
                    tKnifeItem.tItemTime.wHour = 23;
                    tKnifeItem.tItemTime.wMinute = 59;
                
                    var cKnifeItem = (CWeaponItem) cContext.cInven.AddItem(tKnifeItem);
                    if (cKnifeItem != null) cKnifeItem.SetDefaultFuncItem(true);

                    tSackInst.aaWeaponItemInvenSRL[(int) WEAPON_CATEGORY.WC_KNIFE, 0] = tKnifeItem.lInvenSrl;
                    cContext.cInven.AddSack(tSackInst);
                }
            }

            if (bFlag) cContext.cInven.SortSack();
            
            /*
             * Multi-bag sets
             */

            for (var nset = 1; nset < P_SZ.MAX_BAG_SET_COUNT; nset++)
            {
                for (var i = 0; i < P_SZ.MAX_SACK_PER_USER; i++)
                {
                    if (cContext.cInven.GetSackByBagIndex(nset, i) != null)
                    {
                        continue;
                    }
                    
                    var tSackInst = new SACK_INST();
                    var tSackItem = new SACKITEM_INST();

                    tSackInst.nSackSRL = nset * 10 + i;
                    var nSackIndex = nset * 10 + i + 1;
                    tSackItem.szItemCode = "D" + nSackIndex.ToString("0000");

                    var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(tSackItem.szItemCode);
                    if (cItemInfo == null) continue;

                    tSackItem.lInvenSrl = cItemInfo.nIndex - P_SZ.MAX_ITEM_10;
                    
                    tSackInst.szCode = tSackItem.szItemCode;
                    tSackInst.Time = new ITEM_TIME();

                    var tKnifeItem = new WEAPONITEM_INST();
                    tKnifeItem.szItemCode = P_SZ.g_szDefaultKnifeCode;
                    tKnifeItem.lInvenSrl = cContext.CreateVirtualInvenSrl();
                    tKnifeItem.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
                    tKnifeItem.tItemTime.wYear = 3000;
                    tKnifeItem.tItemTime.wMonth = 12;
                    tKnifeItem.tItemTime.wDay = 31;
                    tKnifeItem.tItemTime.wHour = 23;
                    tKnifeItem.tItemTime.wMinute = 59;
                
                    var cKnifeItem = (CWeaponItem) cContext.cInven.AddItem(tKnifeItem);
                    if (cKnifeItem != null) cKnifeItem.SetDefaultFuncItem(true);

                    tSackInst.aaWeaponItemInvenSRL[(int) WEAPON_CATEGORY.WC_KNIFE, 0] = tKnifeItem.lInvenSrl;
                    cContext.cInven.AddSack(nset, tSackInst);
                }
            }
            
            /* Load WeaponUpgrade */
            CWeaponUpgrade.GetInstance().LoadUserWeaponUpgradeInfo(cContext);
            
            /* Load WeeklyWeapon */
            CWeeklyWeapon.GetInstance().LoadUserWeeklyWeaponInfo(cContext);
            
            if (tProtoExpiredItemsLogout.nItemCount > 0)
            {
                var cPacket = new CPacket();
                cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
                cPacket.SetSecondClass(PROTOCOL_EXPIRED_ITEMS);
                cPacket.SetThirdClass(PROTOCOL_EXPIRED_ITEMS_DURING_LOGOUT);
                cPacket.CopyToUserDataArea(tProtoExpiredItemsLogout, tProtoExpiredItemsLogout.GetSize());
                CServer.SendMessage(cContext, cPacket);

                ProcessExpire(cContext.tStatInfo.nUserID, cContext, ref tProtoExpiredItems);
            }

            for (var i = 0; i < tProtoExpiredItems.nCharCount; i++)
            {
                var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(tProtoExpiredItems.szCharCode[i]);

                if (cItemInfo.szItemId == cContext.tStatInfo.szDefaultCharId)
                {
                    AutoUpdateMainCharacter(cContext, cContext.tStatInfo.nUserID);
                    TranDressToMainCharacter(cContext, ref aExpiredParts);
                    break;
                }
            }

            var bHasMainCharacter = false;
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_CHAR); i++)
            {
                var cCharItem = (CCharItem) cContext.cInven.GetItem(ITEM_TYPE.IT_CHAR, i);
                if (cCharItem == null) continue;

                if (cContext.tStatInfo.szDefaultCharId == cCharItem.GetItemID())
                {
                    bHasMainCharacter = true;
                    break;
                }
            }
            
            if (!bHasMainCharacter) AutoUpdateMainCharacter(cContext, cContext.tStatInfo.nUserID);
            
            if (cContext.tStatInfo.szDefaultCharId != "-" &&
                !cContext.cInven.SetMainCharByID(cContext.tStatInfo.szDefaultCharId))
            {
                CServerLog.GetLogger().error("pSockContext->tStatInfo.szDefaultCharacterID != '-', SetMainCharByID() Failed");
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_DEFAULT_CHARACTER_ID;
                CServerDataManager.ExecuteGameQuery(QUERY_SET_MAIN_CHAR, out _, "-", cContext.tStatInfo.nUserID);
            }

            if (!cContext.cInven.SetMainSackBySRL(cContext.tStatInfo.nMainSackSrl))
            {
                CServerLog.GetLogger().error("SetMainSackBySRL() Failed");
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_MAIN_SACK;
            }
            
            // if coupon event applying, do this
            bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_USER_COUPON_EVENT, out var tCouponEvent,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                eErrorDetailInfo = MMCONNECT_UNKNOWNERROR_DETAIL_INFO.MMCONNECT_UNKNOWNERROR_COUPON_EVENT;
                return false;
            }

            while (tCouponEvent.Peek())
            {
                var nCouponSrl = tCouponEvent.GetInt(1);
                cContext.tStatInfo.bCouponEvents[nCouponSrl] = false;
            }
            
            var iEndTick = NativeUtil.GetTickCount();
            g_dwGetInvenDataNumber++;
            CServerLog.PrintTimeInfo("Run GetInvenDataFromDBServer() Time => {0}ms, NUMBER : {1}",
                iEndTick - iStartTick, g_dwGetInvenDataNumber);

            return true;
        }

        private static void AutoUpdateMainCharacter(CMMUserContext cContext, long lUSN)
        {
            string szNewMainCharId = null;
            for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_CHAR); i++)
            {
                var cCharItem = (CCharItem) cContext.cInven.GetItem(ITEM_TYPE.IT_CHAR, i);
                if (cCharItem != null && !cCharItem.IsPeriodCharacter())
                {
                    szNewMainCharId = cCharItem.GetItemID();
                    break;
                }
            }

            if (!string.IsNullOrEmpty(szNewMainCharId) && lUSN != -1)
            {
                CServerDataManager.ExecuteGameQuery(QUERY_SET_MAIN_CHAR, out _, szNewMainCharId, lUSN);

                if (cContext.cInven.SetMainCharByID(szNewMainCharId))
                    cContext.tStatInfo.szDefaultCharId = szNewMainCharId;
                else
                    CServerLog.GetLogger().error(" BaseGameNetworkHandler::AutoUpdateMainCharacter(, {0} ", lUSN);
            }
        }

        private static void TranDressToMainCharacter(CMMUserContext cContext, ref long[,] aExpiredParts)
        {
            var cMainChar = cContext.cInven.GetMainCharacter();
            if (cMainChar == null) return;

            for (var i = 0; i < P_SZ.MAX_DRESS_PART; i++)
            for (var layer = 0; layer < P_SZ.MAX_DRESS_LAYER; layer++)
            {
                if (aExpiredParts[i, layer] <= 0) continue;
                
                for (var j = 0; j < cContext.cInven.GetItemCount(ITEM_TYPE.IT_DRESS); j++)
                {
                    var cDressItem = (CDressItem) cContext.cInven.GetItem(ITEM_TYPE.IT_DRESS, j);
                    if (cDressItem == null || cDressItem.GetInvenSRL() != aExpiredParts[i, layer]) continue;
                    
                    if (!cDressItem.IsDefaultFuncItem())
                    {
                        var cItemInfo = cDressItem.GetInfo();
                        if (cItemInfo != null)
                        {
                            if (cItemInfo.szCharItemId == "-" || string.IsNullOrEmpty(cItemInfo.szCharItemId))
                                if (cMainChar.PutOnDress(cDressItem, out _))
                                    cContext.cInven.DBUpdateParts(cMainChar, cContext.tStatInfo.nUserID);
                        }
                        else
                        {
                            CServerLog.GetLogger().error(
                                "[CBaseGameNetworkHandler::TranDressToMainCharacter] Error, Fail to manage character's dress! " +
                                "\t\t\t\t\t\t\t\t\t\t\t\t\tUSN({0}), charCode({1}), dressItemCode({2})",
                                cContext.tStatInfo.nUserID, cMainChar.GetItemCode(), cDressItem.GetItemCode());
                        }
                    }

                    break;
                }
            }
        }
        
        private static void ProcessExpire(long lUSN, CMMUserContext cContext, 
            ref PROTO_EXPIRED_ITEMS tProtoExpiredItems)
        {
            if (tProtoExpiredItems.nItemCount > 0)
            {
                for (var i = 0; i < tProtoExpiredItems.nItemCount; i++)
                {
                    CServerDataManager.ExecuteGameSP(
                        STORE_USER_INVENTORY_EXPIRED, out _,
                        lUSN, tProtoExpiredItems.nItemSrl[i]);
                }
            }
            
            if (tProtoExpiredItems.nSackCount > 0)
            {
                for (var i = 0; i < tProtoExpiredItems.nSackCount; i++)
                {
                    CServerDataManager.ExecuteGameSP(
                        STORE_USER_SACK_EXPIRED, out _,
                        lUSN, tProtoExpiredItems.nSackSrl[i]);
                }
            }
            
            if (tProtoExpiredItems.nCharCount > 0)
            {
                for (var i = 0; i < tProtoExpiredItems.nCharCount; i++)
                {
                    CServerDataManager.ExecuteGameSP(
                        STORE_USER_CHARACTER_EXPIRED, out _,
                        lUSN, tProtoExpiredItems.szCharCode[i]);
                }
            }
        }
    }
}