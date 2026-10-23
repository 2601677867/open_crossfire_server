using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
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

using static DBGWMGR.E_GDBGW_DEFS;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler
    {
        private static void AIItemNotify(CMMUserContext cContext)
        {
            if (cContext.tStatInfo.m_dwTotalItemNum == 0) return;

            var nType = 1;
            if (cContext.tStatInfo.m_dwStorageItemNum != 0 &&
                cContext.tStatInfo.m_dwTotalItemNum == cContext.tStatInfo.m_dwStorageItemNum)
            {
                nType = 2;
            }
            else if (cContext.tStatInfo.m_dwStorageItemNum != 0 &&
                cContext.tStatInfo.m_dwTotalItemNum != cContext.tStatInfo.m_dwStorageItemNum)
            {
                nType = 3;
            }
            
            var bSuccess = CServerDataManager.AExecuteGameQuery(STORE_AI_ITEM_NOTIFY, 
                null, null, cContext.tStatInfo.nUserID, nType);
            if (!bSuccess)
                CServerLog.LogAIGachaError("[ExecuteQuery Failed][{0}]", STORE_AI_ITEM_NOTIFY);
        }

        private static bool LogUserLogoutInfo(CMMUserContext cContext)
        {
            CServerDataManager.UpdateDBFeverSystemInfo(cContext, true);

            if (cContext.tStatInfo.szDefaultCharId != cContext.tStatInfo.szOldDefaultCharId)
            {
                CServerDataManager.AExecuteGameQuery(QUERY_UPDATE_MAIN_CHARACTER, null, null,
                    0, cContext.tStatInfo.szDefaultCharId, cContext.tStatInfo.nUserID);
            }

            return true;
        }
        
        public void ProcessFinishedClient(CMMUserContext cContext)
        {
            if (cContext.tStatInfo.nUserID == -1) return;
            
            CServerLog.GetLogger().etcinfo($"[CBaseGameNetworkHandler::ProcessFinishedClient] usn : {cContext.tStatInfo.nUserID}");

            var nClientKey = cContext.nClientKey;
            var nChannelID = cContext.tStatInfo.nChannelID;
            var nRoomID = cContext.tStatInfo.nRoomID;
            if (cContext.tStatInfo.iUserInChannelLobby == 2)
            {
                g_pChannelMgmt.LeaveChannel(cContext, nChannelID);
                SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_REMOVE, cContext);
            }
            
            if (cContext.tStatInfo.iUserInChannelLobby >= 3)
            {
                var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
                var bHost = nClientKey == g_pChannelMgmt.GetHostKey(nChannelID, nRoomID);
                var bBoss = nClientKey == g_pChannelMgmt.GetBossClientKey(nChannelID, nRoomID);
                var nLeaveRoomResult = g_pChannelMgmt.LeaveRoom(nChannelID, nRoomID, nClientKey, 
                    out var bForceFinishedGame, out var tGameServerInfo);

                AIItemNotify(cContext);

                if (nLeaveRoomResult < 0)
                {
                    CServerLog.GetLogger().etcinfo(
                        "<<<iUserInChannelLobby>> ProcessFinishedClient : usn:{0}, result:{1}, {2} CHANNEL : {3} ROOM ======================== {4} ",
                        cContext.tStatInfo.nUserID, nLeaveRoomResult, nChannelID, nRoomID, cContext.tStatInfo.szCallName);
                }
                // code hunter here
                g_pChannelMgmt.LeaveChannel(cContext, nChannelID);

                if (bHost && nLeaveRoomResult >= 0)
                {
                    // elect new host...
                }

                if (bBoss && nLeaveRoomResult >= 0)
                {
                    SendRoomBossChange(nChannelID, nRoomID);
                }

                if (nLeaveRoomResult != -1 && nLeaveRoomResult != -3)
                {
                    SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_REMOVE, nClientKey);
                    SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_CHANGE, -1, nChannelID, nRoomID, -1);
                    
                    if (CheckAIModeHostMove(nChannelID, nRoomID, out var nMoveClientKey))
                        SendChangeUserList(CHANGEUSERLIST.CHANGEUSERLIST_MOVE, nMoveClientKey);
                    SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_ADD, cContext);
                }
                else
                {
                    // last player in the room
                    SendChangeChannelRoomList(CHANNELROOM.CHANNELROOM_REMOVE, -1, nChannelID, nRoomID, -1);

                    if (tGameServerInfo.nGameServerManagerKey != -1)
                    {
                        var tDestroyRoom = new PROTO_GMGMT_DESTROY_ROOM();
                        tDestroyRoom.m_nChannelId = nChannelID;
                        tDestroyRoom.m_nRoomId = nRoomID;
                        tDestroyRoom.m_dwGSMKeyIP = tGameServerInfo.dwGameServerManagerKeyIP;
                        tDestroyRoom.m_nGSMKey = tGameServerInfo.nGameServerManagerKey;
                    
                        var cSirPacket = new CSirPacket();
                        cSirPacket.SetFirstClass(PROTOCOL_MM);
                        cSirPacket.SetSecondClass(PROTOCOL_GMGMT_DESTROY_ROOM);
                        cSirPacket.CopyToUserDataArea(tDestroyRoom);
                        if (cSirPacket.CheckValidPacket())
                        {
                            CGMSConnHandlerList.GetInstance().Send(cSirPacket);
                            
                            CServerLog.PrintGMGMTDestroyInfo(
                                "[GMGMT_DESTROY_ROOM][ProcessFinishedClient] CHANNEL : {0}, ROOM : {1}, USN : {2}, " +
                                "GMS_KEY_IP : {3}, GSM_KEY_NUM : {4}",
                                nChannelID,
                                nRoomID,
                                cContext.tStatInfo.nUserID,
                                tGameServerInfo.dwGameServerManagerKeyIP,
                                tGameServerInfo.nGameServerManagerKey);
                        }
                    }
                }

                if (bForceFinishedGame)
                    SetForceFinishedGame(nChannelID, nRoomID);
            }
            
            CBuddyUtil.OnLocalClientClosed(cContext);
            CMileageSystem.GetInstance().RemoveUserCoolTimeInfo(cContext.tStatInfo.nUserID);

            var bSuccess = LogUserLogoutInfo(cContext);
            if (!bSuccess)
            {
                CServerLog.GetLogger().info(
                    "usn({0})의 로그를 남기지 못했습니다.",
                    cContext.tStatInfo.nUserID);
            }

            CGameNetworkHandler.DBUpdateUserSetting(cContext);
            CMainServer.GetLoginMgmtClient().SendUserInfoUpdateMsg(
                LMS_PK.PROTO_MGMT_USERINFO_UPDATE.ACTION.LOGOUTUSER,
                cContext.tStatInfo.nUserID, cContext.tStatInfo.iLoginTime, cContext.tStatInfo.dConnectTime, 
                cContext.nClientKey, 0, 0, cContext.IPAddress.ToString());
            
            // CSuggestFriend::onLogout
            // ClanServer::Logout
            
            cContext.tStatInfo.nUserID = -1;
        }
    }
}