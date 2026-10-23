using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.ProtocolStruct;
using Network.SharedFolder;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x3A, 0x00)]
    public class ROOM_BOTS_REMOVE : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }
        
        private enum ENewState
        {
            InRoom = 1,
            Shop = 2,
            Storage = 3,
            BlackMarket = 4,
            Mileage = 5,
            Clan = 7,
            Trade = 10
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
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            if (token.tStatInfo.nRoomID == -1)
            {
                return;
            }
            
            var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            
            // ensure it's host doing
            if (pRoomInfo.m_pHost.tStatInfo.nUserID != token.tStatInfo.nUserID)
            {
                return;
            }

            var nTeamIndex = pPackage.ReadShort();
            var nSlotIndex = pPackage.ReadShort();

            if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH ||
                pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH)
            {
                var nResult = CRoomManager.RemovePlayer(token.tStatInfo.nChannelID,
                    token.tStatInfo.nRoomID, nTeamIndex, nSlotIndex, true);
                
                SendResultPacket(nResult == -1 ? EResponse.ERROR : EResponse.NORMAL, token, nTeamIndex, nSlotIndex);
            }
            else if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
            {
                var nResult = CRoomManager.RemovePlayer(token.tStatInfo.nChannelID,
                    token.tStatInfo.nRoomID, 0, nSlotIndex, true);
                var nResult2 = CRoomManager.RemovePlayer(token.tStatInfo.nChannelID,
                    token.tStatInfo.nRoomID, 1, nSlotIndex, true);
                
                SendResultPacket(nResult == -1 ? EResponse.ERROR : EResponse.NORMAL, token, nTeamIndex, nSlotIndex);
            }
            else
            {
                return;
            }
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse eResult, CMMUserContext token, short nTeamIndex, short nSlotIndex)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x3B, 0x00);
                packet.WriteInt((int) eResult);
                packet.WriteShort(nTeamIndex);
                packet.WriteShort(nSlotIndex);
                
                CRoomUtil.BroadcastToRoomPlayers(packet, token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}