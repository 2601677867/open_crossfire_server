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
    [PacketImpl(0x01, 0x38, 0x00)]
    public class ROOM_BOTS_ADD : IPacketImplement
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
                var pBotToken = new CMMUserContext();
                pBotToken.tStatInfo.nUserID = -1;
                var (nResTeamIndex, nResSlotIndex) = CRoomManager.InsertPlayer(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, 
                    pBotToken, nTeamIndex, nSlotIndex, true);

                SendResultPacket(EResponse.NORMAL, token, nResTeamIndex, nResSlotIndex);
            }
            else if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX ||
                     pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIM_MODE)
            {
                var pBotToken = new CMMUserContext();
                pBotToken.tStatInfo.nUserID = -1;
                var (nResTeamIndex, nResSlotIndex) = CRoomManager.InsertPlayer(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, 
                    pBotToken, 0, nSlotIndex, true);
                var (nResTeamIndex2, nResSlotIndex2) = CRoomManager.InsertPlayer(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, 
                    pBotToken, 1, nSlotIndex, true);

                SendResultPacket(EResponse.NORMAL, token, nResTeamIndex, nResSlotIndex);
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
                var packet = new CPacketWriter(0x01, 0x39, 0x00);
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