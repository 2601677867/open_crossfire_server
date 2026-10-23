using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct.Room;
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
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public class RoomHandler : CBaseGameNetworkHandler
    {
        private static void SetLocation(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_SET_LOCATION stReq = default;
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref stReq) );
            
            if (stReq.eRoomLocation >= ROOMLOCATION.RL_MAX || stReq.eRoomLocation <= ROOMLOCATION.RL_NONE)
            {
                AutoLog.LogError("[ INVALID LOCATION : stReq.eRoomLocation({0}) ]", (int) stReq.eRoomLocation);
                return;
            }

            if (cContext.tStatInfo.eRoomLocation == stReq.eRoomLocation)
            {
                AutoLog.LogError("[ SAME LOCATION : stReq.eRoomLocation({0}) ]", (int) stReq.eRoomLocation);
                return;
            }

            var stResult = new PROTO_SET_LOCATION_RESULT();
            stResult.cResult = PROTO_SET_LOCATION_RESULT.E_RESULT.SUCCESS;

            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ROOM_SECOND);
            cPacket.SetThirdClass(PROTOCOL_SET_LOCATION_RESULT);

            if (nChannelID == -1 || nRoomID == -1 || cContext.tStatInfo.iUserInChannelLobby != 3)
            {
                stResult.cResult = PROTO_SET_LOCATION_RESULT.E_RESULT.ALREADY_LEFT;
                cPacket.CopyToUserDataArea(stResult);
                CServer.SendMessage(cContext, cPacket);
                return;
            }

            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            ref var tSlotInfo = ref g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, cContext.nClientKey);
            if (tSlotInfo.bReady)
            {
                AutoLog.LogError("[ INVALID USER STATE : iUSN({0}) szCharacter({1}) ]",
                    cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName);
                return;
            }

            stResult.eRoomLocation = stReq.eRoomLocation;
            cContext.tStatInfo.eRoomLocation = stReq.eRoomLocation;

            if (stResult.eRoomLocation == ROOMLOCATION.RL_ROOM)
            {
                cContext.tStatInfo.nRoomActionTick = NativeUtil.GetTickCount();
            }
            else
            {
                cContext.tStatInfo.nRoomLocationLimitTick = NativeUtil.GetTickCount();
                stResult.dwRemainSec = P_SZ.MAX_ROOM_LOCATION_LIMIT_TIME;
            }
            
            cPacket.CopyToUserDataArea(stResult);
            CServer.SendMessage(cContext, cPacket);

            var tProtoUserLocationNoti = new PROTO_USER_LOCATION_NOTI();
            tProtoUserLocationNoti.szCharacterName = cContext.tStatInfo.szCallName;
            tProtoUserLocationNoti.eRoomLocation = cContext.tStatInfo.eRoomLocation;
            
            cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ROOM_SECOND);
            cPacket.SetThirdClass(PROTOCOL_USER_LOCATION_NOTI);
            cPacket.CopyToUserDataArea(tProtoUserLocationNoti);
            CServer.SendMessage(cContext, cPacket);
                
            CMainServer.GetNetworkManager().BCastRoomLobbySend(
                cContext.nClientKey, nChannelID, nRoomID,
                PROTOCOL_MM_FIRST, PROTOCOL_ROOM_SECOND, PROTOCOL_USER_LOCATION_NOTI,
                tProtoUserLocationNoti);
        }

        private static void CheckKick(CMMUserContext cContext, CPacket cPacket)
        {
            var nLimitTime = cContext.tStatInfo.nRoomLocationLimitTick +
                             (P_SZ.MAX_ROOM_LOCATION_LIMIT_TIME - P_SZ.MAX_ROOM_PERMISSION_TIME_SEC) * 1000;

            if (cContext.tStatInfo.nRoomLocationLimitTick + P_SZ.MAX_ROOM_LOCATION_LIMIT_TIME * 1000 >= nLimitTime)
            {
                LeaveRoomNSend(cContext, true);
            }
            else
            {
                AutoLog.LogError(
                    "[ INVALID TIMING : PERMISSION_SEC({0}) LimitTime({1}) Curr({2}) ]",
                    P_SZ.MAX_ROOM_PERMISSION_TIME_SEC * 1000,
                    nLimitTime,
                    NativeUtil.GetTickCount());
            }
        }

        public static void OnRoom(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case PROTOCOL_SET_LOCATION:
                    using (new cProfile("SET_LOCATION")) SetLocation(cContext, cPacket);
                    break;
                case PROTOCOL_KICK:
                    using (new cProfile("KICK")) CheckKick(cContext, cPacket);
                    break;
                case PROTOCOL_ROOM_INVITE:
                    using (new cProfile("ROOM_INVITE")) SetLocation(cContext, cPacket);
                    break;
                default: 
                    AutoLog.LogError("[ Name({0}), cThird({1}) ]",
                        cContext.tStatInfo.szCallName, cPacket.GetThirdClass());
                    break;
            }
        }
    }
}