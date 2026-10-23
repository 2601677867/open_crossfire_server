using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Ring
{
    [PacketImpl(0x0a, 0x18, 0x0a)]
    public class RING_REENCHANT_REQ : IPacketImplement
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
            var lSrl = pPackage.ReadLong();
            var nBuffIndex = pPackage.ReadInt();
            var nSelection = pPackage.ReadShort(); // 0 = didn't choose, refresh a new one
            SendResultPacket(lSrl, EResponse.NORMAL, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(long lSrl, EResponse eResult, CMMUserContext token)
        {
            try
            {
                var ring_packet = new CPacketWriter(0x0a, 0x18, 0x0b);
                ring_packet.WriteByte(0);
                ring_packet.WriteLong(lSrl);
                ring_packet.WriteInt(1); // Buff Index, 1..3
                ring_packet.WriteInt(2); // Buff Type
                ring_packet.WriteInt(2); // Rarity
                ring_packet.WriteInt(7); // Buff Value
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