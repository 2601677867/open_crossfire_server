using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Ring
{
    [PacketImpl(0x0a, 0x18, 0x0e)]
    public class REQ_PLAYER_RING_INFO : IPacketImplement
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
                var packet = new CPacketWriter(0x0a, 0x18, 0x0f);
                packet.WriteInt((int) eResult);
                packet.WriteByte(0);
                packet.WriteLong(nSrl);
                packet.WriteInt(0x7e9);
                packet.WriteInt(1);
                packet.WriteByte(0);
                packet.WriteInt(4);
                packet.WriteInt(3);
                packet.WriteInt(3);
                packet.WriteInt(2);
                packet.WriteInt(2);
                packet.WriteInt(7);
                packet.WriteInt(4);
                packet.WriteInt(4);
                packet.WriteInt(1);
                packet.WriteByte(1);
                packet.WriteByte(1);
                packet.WriteByte(1);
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