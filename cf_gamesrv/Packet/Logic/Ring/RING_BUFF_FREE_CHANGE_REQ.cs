using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Ring
{
    [PacketImpl(0x0a, 0x18, 0x06)]
    public class RING_BUFF_FREE_CHANGE_REQ : IPacketImplement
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
            SendResultPacket(EResponse.NORMAL, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse eResult, CMMUserContext token)
        {
            try
            {
                var ring_packet = new CPacketWriter(0x0a, 0x18, 0x07);
                ring_packet.WriteInt(0);
                ring_packet.WriteInt(0);
                ring_packet.WriteShort(0);
                ring_packet.WriteInt(3);
                ring_packet.WriteByte(0);
                CServer.SendMessage(token, ring_packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}