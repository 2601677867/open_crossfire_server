using System;
using System.Runtime.InteropServices;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Server;

using static Network.Protocol.P_SZ;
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
        private static string OnNewBuddySecond(CMMUserContext cContext, CPacket cPacket)
        {
            if (cPacket.GetThirdClass() == PROTOCOL_NEW_BUDDY_THIRD_USER_LOGIN)
            {
                CLocalBuddySystem.GetInstance().OnLocalUserLogin(cContext);
                return "BD_THIRD_USER_LOGIN";
            }

            return null;
        }

        private static void OnWishListReq(CMMUserContext cContext, CPacket cPacket)
        {
            var tWishList = new PROTO_WISHLIST_RES();

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_WISH_ITEM_DETAIL, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess) return;

            NativeUtil.strncpy(ref tWishList.aszItemCode, cParser.GetString(1),
                MAX_WISHLIST_ITEM * MAX_ITEM_CODE);
            
            for (var i = 0; i < tWishList.aszItemCode.Length; i ++)
                if (tWishList.aszItemCode[i] == '-')
                    tWishList.aszItemCode[i] = 0;
            
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_WISHLIST_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_WISHLIST_RES);
            cPacket.CopyToUserDataArea(tWishList);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void OnWishListUpdateReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_WISHLIST_UPDATE_REQ tUpdateReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tUpdateReq) );
            
            tUpdateReq.aszItemCode[tUpdateReq.aszItemCode.Length - 1] = 0;

            var tUpdateRet = new PROTO_WISHLIST_UPDATE_RES();
            tUpdateRet.eResult = PROTO_WISHLIST_UPDATE_RES.RESULT.SUCCESS;

            var szAllItemCodes = "";
            var szItemCode = "";
            for (var i = 0; i < tUpdateReq.aszItemCode.Length; i++)
            {
                if (tUpdateReq.aszItemCode[i] == 0)
                {
                    var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(szItemCode);
                    if (cItemInfo == null)
                    {
                        tUpdateRet.eResult = PROTO_WISHLIST_UPDATE_RES.RESULT.FAIL_INVALID_CODE;
                        break;
                    }

                    if (szAllItemCodes != "") szAllItemCodes += "-";
                    szAllItemCodes += szItemCode;
                    szItemCode = "";
                }
                else if (tUpdateReq.aszItemCode[i] == '-')
                {
                    break;
                }
                else
                {
                    szItemCode += (char)tUpdateReq.aszItemCode[i];
                }
            }

            if (string.IsNullOrEmpty(szAllItemCodes)) szAllItemCodes = "-";

            if (tUpdateRet.eResult == PROTO_WISHLIST_UPDATE_RES.RESULT.SUCCESS)
            {
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    STORE_WISH_ITEM_UPDATE, out var cParser,
                    cContext.tStatInfo.nUserID, szAllItemCodes);
                
                if (!bSuccess || cParser.Result != 1)
                    tUpdateRet.eResult = PROTO_WISHLIST_UPDATE_RES.RESULT.FAIL_BY_DB;
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_WISHLIST_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_WISHLIST_UPDATE_RES);
            cPacket.CopyToUserDataArea(tUpdateRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static string OnWishListSystem(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_WISHLIST_REQ:
                    OnWishListReq(cContext, cPacket);
                    return "WISHLIST_REQ";
                case PROTOCOL_WISHLIST_UPDATE_REQ:
                    OnWishListUpdateReq(cContext, cPacket);
                    return "WISHLIST_UPDATE_REQ";
            }
            
            return null;
        }

        private static void OnReqChangeBagSet(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_CHANGE_BAG_SET tProtoChangeBagSet = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoChangeBagSet) );
            
            var tProtoChangeBagSetRet = new PROTO_CHANGE_BAG_SET_RESULT();
            
            if (tProtoChangeBagSet.nBagSet < MAX_BAG_SET_COUNT)
            {
                cContext.cInven.SetBagSet(tProtoChangeBagSet.nBagSet);
                tProtoChangeBagSetRet.nBagSet = tProtoChangeBagSet.nBagSet;
            }
            else
            {
                tProtoChangeBagSetRet.nBagSet = cContext.cInven.GetBagSet();
            }

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_BAG_SET);
            cPacket.SetThirdClass(PROTOCOL_REQUEST_CHANGE_BAG_SET_RESULT);
            cPacket.CopyToUserDataArea(tProtoChangeBagSetRet);
            CServer.SendMessage(cContext, cPacket);
        }

        private static unsafe void OnBagSetSackReq(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_REQUEST_BAG_SET_SACK tProtoRequestBagSetSack = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tProtoRequestBagSetSack) );

            // Sized for the struct, not for LENGTH_SOCKET_BUFFER: this record is 12 bytes of
            // header in front of a LENGTH_SOCKET_BUFFER payload, so clearing it into a
            // LENGTH_SOCKET_BUFFER block wrote past the native allocation and corrupted the
            // heap.
            var ptPacketBuffer = Marshal.AllocHGlobal(sizeof(PROTO_REQUEST_BAG_SET_SACK_RESULT));
            NativeUtil.memset(ptPacketBuffer, 0, sizeof(PROTO_REQUEST_BAG_SET_SACK_RESULT));

            try
            {
                var ptProtoInvenSack = (PROTO_REQUEST_BAG_SET_SACK_RESULT*) ptPacketBuffer;
                ptProtoInvenSack->nBagSet = tProtoRequestBagSetSack.nBagSet;
                ptProtoInvenSack->tInvenSack.nDummy = 0;
                ptProtoInvenSack->tInvenSack.dwCount = cContext.cInven.GetSackCount(tProtoRequestBagSetSack.nBagSet);
                cContext.cInven.CopySackInst(ptProtoInvenSack->tInvenSack.aSackInst, tProtoRequestBagSetSack.nBagSet, 0);

                cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
                cPacket.SetSecondClass(PROTOCOL_BAG_SET);
                cPacket.SetThirdClass(PROTOCOL_REQUEST_BAG_SET_SACK_RESULT);
                cPacket.CopyToUserDataArea((IntPtr) ptProtoInvenSack, ptProtoInvenSack->GetSize());
                CServer.SendMessage(cContext, cPacket);
            }
            finally
            {
                Marshal.FreeHGlobal(ptPacketBuffer);
            }
        }

        private static string OnBagSet(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_REQUEST_CHANGE_BAG_SET:
                    OnReqChangeBagSet(cContext, cPacket);
                    return "REQUEST_CHANGE_BAG_SET";
                case PROTOCOL_REQUEST_BAG_SET_SACK:
                    OnBagSetSackReq(cContext, cPacket);
                    return "REQUEST_BAG_SET_SACK";
            }
            
            return null;
        }

        private static void OnItemTabInfoReq(CMMUserContext cContext, CPacket cPacket)
        {
            var tItemTabInfoRes = new PROTO_ITEM_TAB_INFO_RES();
            // nTabNo
            // 1 - New Item
            // 2 - DM Reco
            // 3 - Nano Reco
            // 4 - Char Item
            // 5 - Elite Item?? (Not Working)
            
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_MISC_SECOND);
            cPacket.SetThirdClass(PROTOCOL_ITEM_TAB_INFO_RES);
            cPacket.CopyToUserDataArea(tItemTabInfoRes);
            CServer.SendMessage(cContext, cPacket);
        }
        
        private static string OnClanMatchSystemPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_CLAN_MATCH_INFO_REQUEST:
                    var cPacketWriter = new CPacketWriter();
                    cPacketWriter.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacketWriter.SetSecondClass(PROTOCOL_CLAN_MATCH_SYSTEM);
                    cPacketWriter.SetThirdClass(PROTOCOL_CLAN_MATCH_INFO_RESULT);
                    cPacketWriter.WriteByte(0x86);
                    cPacketWriter.WriteByte(0);
                    cPacketWriter.WriteByte(0);
                    cPacketWriter.WriteShort(0);
                    cPacketWriter.WriteShort(0);
                    cPacketWriter.WriteShort(0);
                    cPacketWriter.WriteShort(0);
                    cPacketWriter.WriteShort(0);
                    CServer.SendMessage(cContext, cPacketWriter);
                    return "CLAN_MATCH_INFO_REQUEST";
                default:
                    return null;
            }
        }

        private static string OnRingPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_RING_REENCHANT_DISCONN_INFO_REQUEST:
                    var tResult = new PROTO_RING_REENCHANT_DISCONN_INFO_RESULT();
                    tResult.eResult = 0;
                    tResult.tFlag = 0;
                    tResult.lInvenSrl = 0;
                    tResult.nEffectType = 0;

                    cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacket.SetSecondClass(PROTOCOL_RING);
                    cPacket.SetThirdClass(PROTOCOL_RING_REENCHANT_DISCONN_INFO_RESULT);
                    cPacket.CopyToUserDataArea(tResult);
                    CServer.SendMessage(cContext, cPacket);
                    
                    return "RING_REENCHANT_DISCONN_INFO_REQUEST";
                default:
                    return null;
            }
        }
        
        private static string OnUserProfileSystem(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_BATTLE_RECORD_INFO_REQ:
                    var cPacketWriter = new CPacketWriter();
                    cPacketWriter.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacketWriter.SetSecondClass(PROTOCOL_BATTLE_RECORD);
                    cPacketWriter.SetThirdClass(PROTOCOL_BATTLE_RECORD_INFO_RES);
                    cPacketWriter.WriteBytes(0, 126);
                    cPacketWriter.WriteBytes(0, 54);
                    cPacketWriter.WriteBytes(0, 108);
                    cPacketWriter.WriteString("20200611145150", 15);
                    cPacketWriter.WriteString("20200607000000", 15);
                    cPacketWriter.WriteString("20200512145150", 15);
                    CServer.SendMessage(cContext, cPacketWriter);
                    
                    return "BATTLE_RECORD_INFO_REQ";
                default:
                    return null;
            }
        }
        
        private static string OnFairMatchPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_FAIR_MATCH_INFO_REQ:
                    var cPacketWriter = new CPacketWriter();
                    cPacketWriter.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacketWriter.SetSecondClass(PROTOCOL_FAIR_MATCH);
                    cPacketWriter.SetThirdClass(PROTOCOL_FAIR_MATCH_STATUS);
                    cPacketWriter.WriteInt(1);
                    CServer.SendMessage(cContext, cPacketWriter);
                    cPacketWriter.Clear();
                    
                    cPacketWriter.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacketWriter.SetSecondClass(PROTOCOL_FAIR_MATCH);
                    cPacketWriter.SetThirdClass(PROTOCOL_FAIR_MATCH_INFO_RES);
                    cPacketWriter.WriteByte(1); // result
                    
                    cPacketWriter.WriteBytes(0, 20); // empty mode
                    cPacketWriter.WriteBytes(0, 20); // TM
                    
                    // TDM
                    cPacketWriter.WriteInt(0); // Win
                    cPacketWriter.WriteInt(0); // Lose
                    cPacketWriter.WriteInt(0); // 
                    cPacketWriter.WriteInt(0); // Kill
                    cPacketWriter.WriteInt(0); // Death

                    cPacketWriter.WriteBytes(0, 20); // DM
                    cPacketWriter.WriteBytes(0, 20); // Nano
                    
                    cPacketWriter.WriteInt(0); // DM playcnt
                    cPacketWriter.WriteInt(1); // 
                    cPacketWriter.WriteInt(0); // mission status
                    cPacketWriter.WriteInt(0); // NANO playcount
                    CServer.SendMessage(cContext, cPacketWriter);
                    
                    return "FAIR_MATCH_INFO_REQ";
                default:
                    return null;
            }
        }

        private static string OnMMConnectMsg(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetSecondClass())
            {
                case PROTOCOL_NEW_BUDDY_SECOND:
                    return OnNewBuddySecond(cContext, cPacket);
                case PROTOCOL_ROOM_SECOND:
                    RoomHandler.OnRoom(cContext, cPacket);
                    return "ROOM_SECOND";
                case PROTOCOL_GACHA_SECOND:
                    return CGachaHandler.OnMMPacket(cContext, cPacket);
                //case MM_PK.PROTOCOL_MISSION_SYSTEM:
                //    return "MISSION_SYSTEM";
                case PROTOCOL_BADGE_SYSTEM:
                    return CBadgeSystemHandler.OnPacket(cContext, cPacket);
                case PROTOCOL_WISHLIST_SYSTEM:
                    return OnWishListSystem(cContext, cPacket);
                case PROTOCOL_AI_SYSTEM:
                    return CAISystemHandler.OnPacket(cContext, cPacket);
                case PROTOCOL_MISC_SECOND:
                    if (cPacket.GetThirdClass() == PROTOCOL_ITEM_TAB_INFO_REQ)
                    {
                        OnItemTabInfoReq(cContext, cPacket);
                        return "ITEM_TAB_INFO_REQ";
                    }
                    return null;
                case PROTOCOL_FPOINT_SYSTEM:
                    return CSuggestFriend.GetInstance().OnPacket(cContext, cPacket);
                case PROTOCOL_STORAGE_SYSTEM:
                    return OnStorageSystem(cContext, cPacket);
                case PROTOCOL_VVIP_SYSTEM:
                    return OnVVIPSystemPacket(cContext, cPacket);
                case PROTOCOL_NEWBIE_MISSION_SYSTEM:
                    return "NEWBIE_MISSION_SYSTEM";
                case PROTOCOL_ACHIEVEMENT_SYSTEM:
                    return OnAchievementSystemPacket(cContext, cPacket);
                case PROTOCOL_CODE_HUNTER:
                    return "CODE_HUNTER";
                case PROTOCOL_HIDDEN2_SND_SET:
                    if (cPacket.GetThirdClass() == PROTOCOL_HIDDEN2_SND_SET_REQUEST)
                    {
                        OnHidden2SndSet(cContext, cPacket);
                        return "HIDDEN2_SND_SET_REQUEST";
                    }
                    return null;
                case PROTOCOL_IGN_NAME_CHANGE:
                    return "IGN_NAME_CHANGE";
                case PROTOCOL_RING:
                    return OnRingPacket(cContext, cPacket);
                case PROTOCOL_ATTENDANCE:
                    return CAttendanceSystem.GetInstance().OnPacket(cContext, cPacket);
                case PROTOCOL_BEGINNER_GUIDE:
                    return OnBeginnerGuidePacket(cContext, cPacket);
                case PROTOCOL_VVIP_KILL_COUNTER:
                    return OnVVIPKillCounterPacket(cContext, cPacket);
                case PROTOCOL_MILEAGE_SYSTEM:
                    return CMileageSystem.GetInstance().OnPacket(cContext, cPacket);
                case PROTOCOL_DUSTBIN:
                    return OnDustBinPacket(cContext, cPacket);
                case PROTOCOL_WEEKLY_WEAPON:
                    return CWeeklyWeapon.GetInstance().OnPacket(cContext, cPacket);
#if USE_WEAPON_TICKET_SYSTEM
                case MM_PK.PROTOCOL_WEAPON_TICKET:
                    return "WEAPON_TICKET";
#endif
                case PROTOCOL_ATTACH:
                    return OnVVIPAttachmentPacket(cContext, cPacket);
                case PROTOCOL_FAIR_MATCH:
                    return OnFairMatchPacket(cContext, cPacket);
                case PROTOCOL_INSTALMENT_SYSTEM:
                    return OnInstalmentPacket(cContext, cPacket);
                case PROTOCOL_BATTLE_RECORD:
                    return OnUserProfileSystem(cContext, cPacket);
                case PROTOCOL_CLAN_MATCH_SYSTEM:
                    return OnClanMatchSystemPacket(cContext, cPacket);
                case PROTOCOL_BAG_SET:
                    return OnBagSet(cContext, cPacket);
                default:
                    return null;
            }
        }
    }
}