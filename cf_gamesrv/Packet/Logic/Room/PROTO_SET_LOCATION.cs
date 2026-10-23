using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x0a, 0x01, 0x01)]
    public class PROTO_SET_LOCATION : IPacketImplement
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
            
            var eNewState = (ENewState)pPackage.ReadByte();
            //CLogger.GetLogger().info($"[PROTO_SET_LOCATION] USN {token.iPlayer.nUSN} {eNewState}");

            SendResultPacket(eNewState, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(ENewState eNewState, CMMUserContext token)
        {
            try
            {
                // Update player's state...
                token.tStatInfo.nState = (byte)eNewState;
                
                // PROTO_SET_LOCATION_RESULT
                var packet = new CPacketWriter(0x0a, 0x01, 0x02);
                packet.WriteByte(0); // cResult
                packet.WriteInt(0x12c); // dwRemainSec
                packet.WriteByte((byte)eNewState); // eRoomLocation
                CServer.SendMessage(token, packet);
                
                // send to same room player
                // PROTO_USER_LOCATION_NOTI
                packet = new CPacketWriter(0x0a, 0x01, 0x04);
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteByte((byte)eNewState);

                CRoomUtil.BroadcastToRoomPlayers(packet, token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, token.tStatInfo.nUserID);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}