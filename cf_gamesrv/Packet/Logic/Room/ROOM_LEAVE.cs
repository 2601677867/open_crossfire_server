#define DESTROY_ROOM_ON_LEAVE

using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x40, 0x00)]
    public class ROOM_LEAVE : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }

        public void ProcessPacket(byte[] buff, CMMUserContext token)
        {
            //if (buff.Length != ?) { SetLastResult(EPacketError.INCORRECT_PACKET_LENGTH); return; }
            if (token.tStatInfo.nUserID == -1)
            {
                return;
            }

            try
            {
                __DoInternalProcessPacket(new CBufferReader(buff), token);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                //SendResultPacket(EResponse.ERROR);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext cContext)
        {
            if (cContext.tStatInfo.nRoomID == -1)
            {
                return;
            }
            
            var nRoomNumber = cContext.tStatInfo.nRoomID;

            CServerLog.GetLogger().info("[ROOM_LEAVE] USN {0}, before nRoomID {1}, nChannelID {2}",
                cContext.tStatInfo.nUserID, nRoomNumber, cContext.tStatInfo.nChannelID);

            SendLeaveInfo(cContext);
            
            var pRoomInfo = CRoomManager.GetRoomInfo(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);

            //pRoomInfo.gPlayers[token.iPlayer.nSlotIndex + token.iPlayer.nTeamIndex * 8] = null;
            CRoomManager.RemovePlayer(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                cContext.tStatInfo.nTeamIndex, cContext.tStatInfo.nSlotIndex);
            
            if (pRoomInfo.m_pHost != null && pRoomInfo.m_pHost.tStatInfo.nUserID == cContext.tStatInfo.nUserID)
            {
                CRoomManager.ReallocateHost(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
            }
            
            CRoomUtil.NotifyRoomPlayerQuit(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                cContext.tStatInfo.nUserID, cContext.tStatInfo.szCallName);
            
            // Remove player from the room

            var nPlayersInRoom = 0;
            
            lock (pRoomInfo.m_gPlayers)
            {
                foreach (var pPlayer in pRoomInfo.m_gPlayers)
                {
                    if (pPlayer != null && pPlayer.tStatInfo.nUserID >= 0)
                        nPlayersInRoom++;
                }
            }

            if (nPlayersInRoom <= 0)
            {
                // remove it since the player is the only one in the room
#if DESTROY_ROOM_ON_LEAVE
                CRoomManager.DestroyRoom(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);
#endif
                
                CServerLog.GetLogger().info("[ROOM_DESTROY] Finished! USN {0}, nRoomID {1}, nChannelID {2}",
                    cContext.tStatInfo.nUserID, nRoomNumber, cContext.tStatInfo.nChannelID);
                
                if (pRoomInfo.m_nGameServerManagerKey != -1)
                {
                    var tDestroyRoom = new GMS_PK.PROTO_GMGMT_DESTROY_ROOM();
                    tDestroyRoom.m_nChannelId = cContext.tStatInfo.nChannelID;
                    tDestroyRoom.m_nRoomId = cContext.tStatInfo.nRoomID;
                    tDestroyRoom.m_dwGSMKeyIP = pRoomInfo.m_dwGameMgmtKeyIP;
                    tDestroyRoom.m_nGSMKey = pRoomInfo.m_nGameServerManagerKey;
                
                    var cSirPacket = new CSirPacket();
                    cSirPacket.SetFirstClass(GMS_PK.PROTOCOL_MM);
                    cSirPacket.SetSecondClass(GMS_PK.PROTOCOL_GMGMT_DESTROY_ROOM);
                    cSirPacket.CopyToUserDataArea(tDestroyRoom);
                    CGMSConnHandlerList.GetInstance().Send(cSirPacket, out _);
                    
                    CServerLog.PrintGMGMTDestroyInfo(
                        "[GMGMT_DESTROY_ROOM][PROTOCOL_MM_ROOMLEAVE] CHANNEL : {0}, ROOM : {1}, USN : {2}, " +
                        "GMS_KEY_IP : {3}, GSM_KEY : {4}",
                        cContext.tStatInfo.nChannelID,
                        cContext.tStatInfo.nRoomID,
                        cContext.tStatInfo.nUserID,
                        pRoomInfo.m_dwGameMgmtKeyIP,
                        pRoomInfo.m_nGameServerManagerKey);
                }

                CRoomUtil.NotifyRoomDestroy(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, cContext.tStatInfo.nUserID);
            }
            else // notify channel players, room player -1
            {
                //CChannelUtil.NotifyRoomInfoChange(cContext.tStatInfo.nChannelID, nRoomNumber, cContext.tStatInfo.lUSN);
            }
            
            CServerLog.GetLogger().etcinfo(
                $"<<<iUserInChannelLobby>> PROTOCOL_MM_ROOMLEAVE : " +
                $"{cContext.tStatInfo.nRoomID} CHANNEL : {cContext.tStatInfo.nChannelID} ROOM " +
                $"======================== {cContext.tStatInfo.szCallName} , {cContext.nClientKey}");
            
            cContext.tStatInfo.nRoomID = -1;
            cContext.tStatInfo.nRoomMemberSeq = -1;
            cContext.tStatInfo.bPrepared = false;
            cContext.tStatInfo.bJoined = false;
            cContext.tStatInfo.bQuickJoin = false;
            CBuddyUtil.OnLocalUserLocationChanged(cContext);
        }
        
        #endregion

        #region Send Result

        private void SendLeaveInfo(CMMUserContext token)
        {
            try
            {
                // leave result
                var packet = new CPacketWriter(0x01, 0x41, 0x00);
                packet.WriteInt(0);
                CServer.SendMessage(token, packet);
                
                //CChannelManager.ReturnChannel(token);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}