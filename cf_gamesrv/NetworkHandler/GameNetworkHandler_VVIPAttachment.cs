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
using static Network.ProtocolStruct.ITEM_PROPERTY;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static void OnReqVVIPAttachmentInfo(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ATTACH);
            cPacket.SetThirdClass(PROTOCOL_ATTACH_USERINFO_RESULT);

            var tResult = new PROTO_VVIP_ATTACHMENT_INFO();
            tResult.aItemInfo = new PROTO_VVIP_ATTACHMENT_ITEM_INFO[P_SZ.MAX_LIST_ITEM];

            for (var i = 0; i < (int) E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_MAX; i++)
            {
                tResult.eType = (E_VVIP_ATTACHMENT_TYPE) i;

                for (var j = 0; j < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); j++)
                {
                    var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, j);
                    if (cFuncItem == null) continue;
                    if (cFuncItem.GetSpecialData().GetTargetInvenSRL() == -1) continue;

                    if (tResult.eType == E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_DOLL &&
                        cFuncItem.GetPropertyVal() != IP_DOLL) continue;
                    
                    if (tResult.eType == E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_VFX &&
                        cFuncItem.GetPropertyVal() != IP_VFX) continue;
                    
                    if (tResult.eType == E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_SKIN &&
                        cFuncItem.GetPropertyVal() != IP_VVIP_SKIN) continue;
                    
                    if (tResult.eType == E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_SOUND &&
                        cFuncItem.GetPropertyVal() != IP_REALITY_SOUND) continue;

                    tResult.aItemInfo[tResult.nCount].lAttachmentInvenSrl = cFuncItem.GetInvenSRL();
                    tResult.aItemInfo[tResult.nCount].lTargetInvenSrl = cFuncItem.GetSpecialData().GetTargetInvenSRL();

                    tResult.nCount++;
                }
                
                cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
                CServer.SendMessage(cContext, cPacket);
                
                tResult.nCount = 0;
            }
        }

        private static void OnVVIPAttachmentSave(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_VVIP_ATTACHMENT_SAVE tSave = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tSave) );
            
            var tResult = new PROTO_VVIP_ATTACHMENT_SAVE_RESULT();

            tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_SUCCESS;

            var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, tSave.lAttachmentInvenSRL);
            if (cFuncItem == null)
            {
                tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_NOT_FOUND_ATTACH;
                goto SEND_RESULT;
            }

            if (cFuncItem.GetPropertyVal() == IP_DOLL)
            {
                tResult.eType = E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_DOLL;
            }
            else if (cFuncItem.GetPropertyVal() == IP_VFX)
            {
                tResult.eType = E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_VFX;
            }
            else if (cFuncItem.GetPropertyVal() == IP_VVIP_SKIN)
            {
                tResult.eType = E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_SKIN;
            }
            else if (cFuncItem.GetPropertyVal() == IP_REALITY_SOUND)
            {
                tResult.eType = E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_SOUND;
            }
            else
            {
                tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_INVALID_TYPE;
                goto SEND_RESULT;
            }

            if (tSave.bAttach)
            {
                // attach
                
                var cWeaponItem = (CWeaponItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, tSave.lTargetInvenSRL);
                if (cWeaponItem == null)
                {
                    tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_NOT_FOUND_TARGET;
                    goto SEND_RESULT;
                }
                
                if (!cWeaponItem.GetItemTime().IsEternal())
                {
                    tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_NOT_ETERNAL;
                    goto SEND_RESULT;
                }
                
                if (cFuncItem.GetSpecialData().GetTargetInvenSRL() != -1)
                {
                    tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_ALREADY_EQUIP;
                    goto SEND_RESULT;
                }
                
                // check if is the correct weapon to attach on
                if (tResult.eType != E_VVIP_ATTACHMENT_TYPE.ATTACHMENT_TYPE_DOLL &&
                    cFuncItem.GetExtraVal() != cWeaponItem.GetIndex())
                {
                    tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_NOT_EQUIP_INFO;
                    goto SEND_RESULT;
                }
                
                // unequip from other items
                for (var i = 0; i < cContext.cInven.GetItemCount(ITEM_TYPE.IT_FUNC); i++)
                {
                    var cOtherFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, i);
                    if (cOtherFuncItem == null) continue;
                    if (cOtherFuncItem.GetSpecialData().GetTargetInvenSRL() == -1) continue;

                    if (cOtherFuncItem.GetSpecialData().GetTargetInvenSRL() == tSave.lTargetInvenSRL &&
                        cOtherFuncItem.GetPropertyVal() == cFuncItem.GetPropertyVal()) // make sure it is the same type
                    {
                        CServerDataManager.AExecuteGameSP(STORE_VVIP_DETACH_ITEM, null, null,
                            cContext.tStatInfo.nUserID, cOtherFuncItem.GetInvenSRL());
                        
                        cOtherFuncItem.GetSpecialData().DetachFromTarget();
                        tResult.tDetachInfo.lAttachmentInvenSrl = cOtherFuncItem.GetInvenSRL();
                        tResult.tDetachInfo.lTargetInvenSrl = tSave.lTargetInvenSRL;
                    }
                }
                
                CServerDataManager.AExecuteGameSP(STORE_VVIP_ATTACH_ITEM, null, null,
                    cContext.tStatInfo.nUserID, cFuncItem.GetInvenSRL(), cWeaponItem.GetInvenSRL());

                cFuncItem.GetSpecialData().AttachToTarget(cWeaponItem.GetInvenSRL());
                tResult.tAttachInfo.lAttachmentInvenSrl = cFuncItem.GetInvenSRL();
                tResult.tAttachInfo.lTargetInvenSrl = cWeaponItem.GetInvenSRL();
            }
            else
            {
                // detach
                
                if (cFuncItem.GetSpecialData().GetTargetInvenSRL() == -1)
                {
                    tResult.eResult = PROTO_VVIP_ATTACHMENT_SAVE_RESULT.RESULT.ITEM_ATTACH_NOT_EQUIP_ITEM;
                    goto SEND_RESULT;
                }

                CServerDataManager.AExecuteGameSP(STORE_VVIP_DETACH_ITEM, null, null,
                    cContext.tStatInfo.nUserID, cFuncItem.GetInvenSRL());

                cFuncItem.GetSpecialData().DetachFromTarget();
                tResult.tDetachInfo.lAttachmentInvenSrl = cFuncItem.GetInvenSRL();
                tResult.tDetachInfo.lTargetInvenSrl = 0;
            }

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ATTACH);
            cPacket.SetThirdClass(PROTOCOL_ATTACH_USE_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static string OnVVIPAttachmentPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_ATTACH_USERINFO_REQUEST:
                    OnReqVVIPAttachmentInfo(cContext, cPacket);
                    return "ATTACH_USERINFO_REQUEST";
                case PROTOCOL_ATTACH_USE:
                    OnVVIPAttachmentSave(cContext, cPacket);
                    return "ATTACH_USE";
                default:
                    return null;
            }
        }
    }
}