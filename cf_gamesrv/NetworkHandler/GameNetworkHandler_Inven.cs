using System;
using System.Runtime.InteropServices;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Packet.Logic.QuickJoin;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Commons.Native;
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

using static Network.Protocol.P_SZ;
using static DBGWMGR.E_GDBGW_DEFS;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static void OnEnterInvenReq(CMMUserContext cContext, CPacket cPacket)
        {
            var tExpireItems = new PROTO_EXPIRED_ITEMS();
            // todo...
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_ENTER_INVEN_REQ_RESULT);
            cPacket.CopyToUserDataArea(tExpireItems);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnUseFuncItemReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_USEFUNCITEM_REQ tProtoUseFuncItemReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoUseFuncItemReq) );
            
            UseFuncItem(cContext, tProtoUseFuncItemReq.nInvenSrl);
        }
        
        private static void OnSetFuncItemUseOnReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SETFUNCITEMUSEON_REQ tProtoSetFuncItemUseOnReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoSetFuncItemUseOnReq) );

            CServerLog.GetLogger().info("usn={0} set func item use on / nFuncItemIndex {1}, bUseOn {2}",
                cContext.tStatInfo.nUserID, tProtoSetFuncItemUseOnReq.nFuncItemIndex, tProtoSetFuncItemUseOnReq.bUseOn);

            var tProtoSetFuncItemUseOnRet = new PROTO_SETFUNCITEMUSEON_RET();
            tProtoSetFuncItemUseOnRet.bSuccess = SetFuncItemUseOn(
                cContext, tProtoSetFuncItemUseOnReq.nFuncItemIndex, tProtoSetFuncItemUseOnReq.bUseOn);
            tProtoSetFuncItemUseOnRet.nInfoIndex = tProtoSetFuncItemUseOnReq.nInfoIndex;
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_SETFUNCITEMUSEON_RET);
            cPacket.CopyToUserDataArea(tProtoSetFuncItemUseOnRet);
            CServer.SendMessage(cContext, cPacket);

            if (tProtoSetFuncItemUseOnReq.bUseOn && tProtoSetFuncItemUseOnRet.bSuccess)
            {
                CWaveMode.GetInstance().SetFuncItemUseOn(cContext, tProtoSetFuncItemUseOnReq.nFuncItemIndex);
            }
        }
        
        private static unsafe void OnInvenReq(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_INVEN_ITEM);

            // The two inventory structs put 8 bytes of count/type fields in front of a
            // LENGTH_SOCKET_BUFFER payload, so they are 8 bytes larger than that constant.
            // Allocating only LENGTH_SOCKET_BUFFER and memset()ing sizeof(struct) wrote past
            // the native block, and the resulting heap corruption ended the process without
            // a single log line.
            var ptPacketBuffer = Marshal.AllocHGlobal(sizeof(PROTO_INVEN_ITEM));
            NativeUtil.memset(ptPacketBuffer, 0, sizeof(PROTO_INVEN_ITEM));

            try
            {
                var ptProtoInvenItem = (PROTO_INVEN_ITEM*) ptPacketBuffer;

                var nItemType = 0;
                while (nItemType < (int)ITEM_TYPE.MAX_ITEM_TYPE)
                {
                    if (cContext.cInven.GetItemCount((ITEM_TYPE) nItemType) == 0)
                    {
                        nItemType++;
                        continue;
                    }

                    ptProtoInvenItem->eType = (ITEM_TYPE) nItemType;
                    ptProtoInvenItem->dwCount = cContext.cInven.GetItemCount((ITEM_TYPE) nItemType);

                    if (ptProtoInvenItem->GetSize() <= LENGTH_SOCKET_BUFFER - PROTOCOL_NON_USER_AREA_SIZE)
                    {
                        cContext.cInven.CopyItemInst((ITEM_TYPE) nItemType, ptProtoInvenItem->aInstBuffer, 0);

                        cPacket.CopyToUserDataArea((IntPtr) ptProtoInvenItem, ptProtoInvenItem->GetSize());
                        CServer.SendMessage(cContext, cPacket);
                    }
                    else
                    {
                        var dwTotalCount = ptProtoInvenItem->dwCount;
                        var dwRemainingCount = ptProtoInvenItem->dwCount;
                        var dwCountPerPacket = LENGTH_SOCKET_BUFFER / PROTO_INVEN_ITEM_SIZE_ARRAY[nItemType] - 5;

                        while (dwRemainingCount != 0)
                        {
                            var dwSendCount = dwRemainingCount < dwCountPerPacket ? dwRemainingCount : (uint)dwCountPerPacket;

                            ptProtoInvenItem->eType = (ITEM_TYPE) nItemType;
                            ptProtoInvenItem->dwCount = dwSendCount;
                            cContext.cInven.CopyItemInst(
                                dwTotalCount - dwRemainingCount, dwSendCount,
                                (ITEM_TYPE) nItemType, ptProtoInvenItem->aInstBuffer, 0);

                            cPacket.CopyToUserDataArea((IntPtr) ptProtoInvenItem, ptProtoInvenItem->GetSize());
                            CServer.SendMessage(cContext, cPacket);

                            dwRemainingCount -= dwSendCount;
                        }
                    }

                    nItemType++;
                }

                var ptProtoInvenSack = (PROTO_INVEN_SACK*) ptPacketBuffer;
                ptProtoInvenSack->nDummy = 0;
                // GetSackCount() is the selected bag set, so the copy has to use the same one or
                // the record count and the bytes put on the wire disagree.
                ptProtoInvenSack->dwCount = cContext.cInven.GetSackCount();
                cContext.cInven.CopySackInst(
                    ptProtoInvenSack->aSackInst, cContext.cInven.GetBagSet(), 0);

                cPacket.SetSecondClass(PROTOCOL_INVEN_SACK);
                cPacket.CopyToUserDataArea((IntPtr) ptProtoInvenSack, ptProtoInvenSack->GetSize());
                CServer.SendMessage(cContext, cPacket);

                cPacket.SetSecondClass(PROTOCOL_WEAPONBUYLIST);
                cPacket.SetThirdClass(PROTOCOL_WEAPONBUYLIST_RET);
                cPacket.CopyToUserDataArea(cContext.tStatInfo.tProtoWeaponBuyList);
                CServer.SendMessage(cContext, cPacket);
            }
            finally
            {
                Marshal.FreeHGlobal(ptPacketBuffer);
            }

            CMileageSystem.GetInstance().SendCalendar(cContext);
        }
        
        private static void OnGetMainCharReq(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GETMAINCHAR_RET);
            
            var tProtoGetMainCharRet = new PROTO_GETMAINCHAR_RET();

            var cMainChar = cContext.cInven.GetMainCharacter();
            if (cMainChar != null)
                tProtoGetMainCharRet.nCharItemIndex = cMainChar.GetIndex();
            else
                tProtoGetMainCharRet.nCharItemIndex = 0;

            cPacket.CopyToUserDataArea(tProtoGetMainCharRet);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static void OnGetMainSackReq(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_GETMAINSACK_RET);

            var tProtoGetMainSackRet = new PROTO_GETMAINSACK_RET();

            var cSack = cContext.cInven.GetMainSack();
            if (cSack != null)
                tProtoGetMainSackRet.nSackIndex = cSack.GetInvenIndex();
            else
                tProtoGetMainSackRet.nSackIndex = 0;
            
            cPacket.CopyToUserDataArea(tProtoGetMainSackRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnSetMainSackReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SETMAINSACK_REQ tProtoUpdateMainSackReq = default;
            PROTO_SETMAINSACK_RET tProtoUpdateMainSackRet;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoUpdateMainSackReq) );

            tProtoUpdateMainSackRet.bSuccess = cContext.cInven.SetMainSackBySRL(tProtoUpdateMainSackReq.nSackIndex);
            if (tProtoUpdateMainSackRet.bSuccess)
            {
                cContext.tStatInfo.nMainSackSrl = tProtoUpdateMainSackReq.nSackIndex;
                // ...
            }
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_SETMAINSACK_RET);
            cPacket.CopyToUserDataArea(tProtoUpdateMainSackRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnSetMainCharReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SETMAINCHAR_REQ tProtoUpdateMainCharReq = default;
            PROTO_SETMAINCHAR_RET tProtoSetMainCharRet;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoUpdateMainCharReq) );

            CServerLog.GetLogger().info("usn={0} / set main char item index {1}",
                cContext.tStatInfo.nUserID, tProtoUpdateMainCharReq.nCharItemIndex);
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_SETMAINCHAR_RET);
            
            tProtoSetMainCharRet.bSuccess = cContext.cInven.SetMainCharByItemIndex(tProtoUpdateMainCharReq.nCharItemIndex);
            
            if (tProtoSetMainCharRet.bSuccess)
            {
                var cMainCharacter = cContext.cInven.GetMainCharacter();
                if (cMainCharacter != null)
                {
                    cContext.tStatInfo.szDefaultCharId = cMainCharacter.GetItemID();
                }
            }
            
            cPacket.CopyToUserDataArea(tProtoSetMainCharRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnUpdateSackReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_UPDATESACK_REQ tProtoUpdateSackReq = default;
            PROTO_UPDATESACK_RET tProtoUpdateSackRet;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoUpdateSackReq) );

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_UPDATESACK_RET);

            var dwBefVVIPItemCount = cContext.cInven.GetVVIPItemCount();
            
            tProtoUpdateSackRet.bSuccess =
                cContext.cInven.UpdateSack(ref tProtoUpdateSackReq, cContext);
            
            cPacket.CopyToUserDataArea(tProtoUpdateSackRet);
            CServer.SendMessage(cContext, cPacket);
            
            ProcessUpdateVVIPItemInRoom(cContext, dwBefVVIPItemCount);
        }

        private static void OnUpdateCharItemReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_UPDATECHARITEM_REQ tProtoUpdateCharItemReq = default;
            PROTO_UPDATECHARITEM_RET tProtoUpdateCharItemRet;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoUpdateCharItemReq) );
            
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_UPDATECHARITEM_RET);
            
            tProtoUpdateCharItemRet.bSuccess =
                cContext.cInven.UpdateCharItem(ref tProtoUpdateCharItemReq, cContext.tStatInfo.nUserID);
            
            cPacket.CopyToUserDataArea(tProtoUpdateCharItemRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static bool SendProtoVVIPItemChange(short nChannelID, short nRoomID, 
            ref PROTO_ROOM_VVIP_ITEM_CHANGE ptProtoRoomVVIPItemChange)
        {
            return CMainServer.GetNetworkManager().BCastRoomLobbySend(-1,
                nChannelID, nRoomID,
                PROTOCOL_MM_FIRST, PROTOCOL_VVIP_SYSTEM, PROTOCOL_ROOM_VVIP_ITEM_CHANGE,
                ptProtoRoomVVIPItemChange);
        }
        
        private static bool SendProtoVVIPRoomUserChange(short nChannelID, 
            ref PROTO_VVIP_ROOM_USER_CHANGE ptProtoRoomVVIPItemChange)
        {
            return CMainServer.GetNetworkManager().BCastChannelSend(-1,
                nChannelID,
                PROTOCOL_MM_FIRST, PROTOCOL_VVIP_SYSTEM, PROTOCOL_VVIP_ROOM_USER_CHANGE,
                ptProtoRoomVVIPItemChange);
        }

        private static void ProcessUpdateVVIPItemInRoom(CMMUserContext cContext, uint dwBefVVIPItemCount)
        {
            if (cContext.tStatInfo.nChannelID == -1 || cContext.tStatInfo.nRoomID == -1) return;

            uint dwVVIPItemCount = 0;
            uint dwBefVVIPUserCount = 0;
            uint dwAftVVIPUserCount = 0;

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
            dwBefVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;

            var nTeamIndex = -1;
            var nSlotIndex = -1;
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey < 0 && 
                    cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey < 0) continue;

                if (cRoomInfo.m_aBlackListPlayers[i].nClientKey == cContext.nClientKey)
                {
                    cRoomInfo.m_aBlackListPlayers[i].dwVVIPItemCount = CVVIPItem.CopyToStruct(
                        cContext.cInven.GetVVIPItemList(), ref cRoomInfo.m_aBlackListPlayers[i].arrVVIPItemInfoIndex);

                    if (dwBefVVIPItemCount != 0 && dwVVIPItemCount == 0)
                    {
                        --cRoomInfo.m_dwVVIPUserCount;
                    }
                    else if (dwBefVVIPItemCount == 0 && dwVVIPItemCount != 0)
                    {
                        ++cRoomInfo.m_dwVVIPUserCount;
                    }

                    dwAftVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;

                    nTeamIndex = TEAM_INDEX_BLACK_LIST;
                    nSlotIndex = i;
                    
                    break;
                }

                if (cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey == cContext.nClientKey)
                {
                    cRoomInfo.m_aGlobalRiskPlayers[i].dwVVIPItemCount = CVVIPItem.CopyToStruct(
                        cContext.cInven.GetVVIPItemList(), ref cRoomInfo.m_aGlobalRiskPlayers[i].arrVVIPItemInfoIndex);

                    if (dwBefVVIPItemCount != 0 && dwVVIPItemCount == 0)
                    {
                        --cRoomInfo.m_dwVVIPUserCount;
                    }
                    else if (dwBefVVIPItemCount == 0 && dwVVIPItemCount != 0)
                    {
                        ++cRoomInfo.m_dwVVIPUserCount;
                    }

                    dwAftVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;

                    nTeamIndex = TEAM_INDEX_GLOBAL_RISK;
                    nSlotIndex = i;
                    
                    break;
                }
            }

            if (nTeamIndex != -1 && nSlotIndex != -1)
            {
                var tProtoRoomVVIPItemChange = new PROTO_ROOM_VVIP_ITEM_CHANGE();
                NativeUtil.strncpy(ref tProtoRoomVVIPItemChange.szCharacterName, 
                    cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                tProtoRoomVVIPItemChange.dwVVIPItemCount = dwVVIPItemCount;
                if (nTeamIndex == TEAM_INDEX_BLACK_LIST)
                    tProtoRoomVVIPItemChange.arrVVIPItemIndex = cRoomInfo.m_aBlackListPlayers[nSlotIndex].arrVVIPItemInfoIndex;
                else
                    tProtoRoomVVIPItemChange.arrVVIPItemIndex = cRoomInfo.m_aGlobalRiskPlayers[nSlotIndex].arrVVIPItemInfoIndex;

                SendProtoVVIPItemChange(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                    ref tProtoRoomVVIPItemChange);

                var tProtoVVIPRoomUserChange = new PROTO_VVIP_ROOM_USER_CHANGE();
                tProtoVVIPRoomUserChange.m_nRoomID = cContext.tStatInfo.nRoomID;
                tProtoVVIPRoomUserChange.m_dwVVIPUserCount = cRoomInfo.m_dwVVIPUserCount;

                if (dwBefVVIPUserCount != 0 && dwAftVVIPUserCount == 0)
                {
                    SendProtoVVIPRoomUserChange(cContext.tStatInfo.nChannelID, ref tProtoVVIPRoomUserChange);
                }
                else if (dwBefVVIPUserCount == 0 && dwAftVVIPUserCount != 0)
                {
                    SendProtoVVIPRoomUserChange(cContext.tStatInfo.nChannelID, ref tProtoVVIPRoomUserChange);
                }
            }
            
        }
    }
}