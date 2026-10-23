using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Profile
{
    [PacketImpl(0x0a, 0x30, 0x03)]
    public class VIEW_PROFILE_RANKING : IPacketImplement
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
            CServerLog.GetLogger().info($"[VIEW_PROFILE_RANKING] {token.tStatInfo.nUserID}");

            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x30, 0x04); // event ranking & real ranking
                packet.WriteInt(1); // or 3
                packet.WriteInt(0); // or 3 from now on
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteByte(1);
                packet.WriteByte(0);
                packet.WriteByte(5);
                packet.WriteByte(1);
                packet.WriteByte(0);
                packet.WriteByte(8);
                packet.WriteByte(1);
                packet.WriteByte(1);
                packet.WriteByte(0);
                packet.WriteByte(1);
                packet.WriteByte(1);
                packet.WriteByte(1);
                packet.WriteByte(1);
                packet.WriteByte(1);
                packet.WriteInt(2);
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