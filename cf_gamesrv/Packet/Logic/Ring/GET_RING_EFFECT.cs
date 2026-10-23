using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Ring
{
    [PacketImpl(0x0a, 0x18, 0x04)]
    public class GET_RING_EFFECT : IPacketImplement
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
            // TODO
            var nSrl = pPackage.ReadLong();
            SendResultPacket(EResponse.NORMAL, nSrl, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse eResult, long nSrl, CMMUserContext token)
        {
            try
            {
                var ring_packet = new CPacketWriter(0x0a, 0x18, 0x03);
                ring_packet.WriteInt(0);
                            
                ring_packet.WriteByte(0);
                ring_packet.WriteLong(nSrl);
                ring_packet.WriteInt(2417);
                            
                ring_packet.WriteByte(1);
                
                ring_packet.WriteInt(2); // BUFF 1 TYPE
                ring_packet.WriteInt(0); // RARITY 1 (THE BIGGER THE LOWER) FROM 0~4
                ring_packet.WriteInt(10); // BUFF 1 VALUE
                
                ring_packet.WriteInt(3); // BUFF 2 TYPE
                ring_packet.WriteInt(0); // RARITY 1 (THE BIGGER THE LOWER) FROM 0~4
                ring_packet.WriteInt(5); // BUFF 2 VALUE
                
                ring_packet.WriteInt(4); // BUFF 3 TYPE
                ring_packet.WriteInt(0); // RARITY 2 (THE BIGGER THE LOWER) FROM 0~4
                ring_packet.WriteInt(10); // BUFF 3 VALUE
                           
                ring_packet.WriteByte(0);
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