using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Ring
{
    [PacketImpl(0x0a, 0x18, 0x08)]
    public class RING_GET_NEW_BUFF_REQ : IPacketImplement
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
            pPackage.ReadInt(); // 1
            pPackage.ReadInt();
            pPackage.ReadByte();
            var lSrl = pPackage.ReadLong();
            pPackage.ReadInt(); // 1
            pPackage.ReadByte(); // 1
            SendResultPacket(EResponse.NORMAL, lSrl, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse eResult, long nSrl, CMMUserContext token)
        {
            try
            {
                var ring_packet = new CPacketWriter(0x0a, 0x18, 0x09);
                ring_packet.WriteByte(0);
                ring_packet.WriteByte(1);
                ring_packet.WriteLong(nSrl);
                ring_packet.WriteInt(10000); // GP remained?
                ring_packet.WriteInt(1);
                
                ring_packet.WriteByte(1);
                ring_packet.WriteInt(2);
                ring_packet.WriteInt(2);
                ring_packet.WriteInt(7);
               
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