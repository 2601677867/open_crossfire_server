using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AIMode
{
    [PacketImpl(0x0a, 0x08, 0x0f)]
    public class AI3_UPGRADE_ATTRIBUTE : IPacketImplement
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
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] AI3_UPGRADE_ATTRIBUTE");

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x08, 0x10);
                
                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(3);
                packet.WriteByte(4);
                packet.WriteByte(5);
                packet.WriteByte(6);
                packet.WriteByte(7);
                packet.WriteByte(8);
                packet.WriteByte(0);
                packet.WriteByte(1);
                packet.WriteByte(2);
                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(0);
                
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