using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x29, 0x00)]
    public class CHANGE_OBSERVER : IPacketImplement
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
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            // PROTO_CHANGE_OBSERVER
            pPackage.ReadShort(); // nTeamIndex
            pPackage.ReadShort(); // nSlotIndex
            pPackage.ReadShort(); // nNewSlotIndex

            //SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        public static void SendResultPacket(CMMUserContext token)
        {
            try
            {
                // PROTO_USER_BADGE_INFO_RES
                var packet = new CPacketWriter(0x01, 0x28, 0x00);
                packet.WriteInt((int) ROOMOBSERVER.ROOM_OBSERVER_CHANGE_SUCCESS); // eResult
                packet.WriteShort(0); // nTeamIndex
                packet.WriteShort(0); // nSlotIndex

                //packet.FinishBuffer();
                CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}