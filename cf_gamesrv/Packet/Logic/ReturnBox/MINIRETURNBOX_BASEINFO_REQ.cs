using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.ReturnBox
{
    [PacketImpl(0x0a, 0x25, 0x01)]
    public class MINIRETURNBOX_BASEINFO_REQ : IPacketImplement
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
            //SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x25, 0x02);
                packet.WriteShort(0);
                // 0 = Aquired, 1 = Click to aquire, 2 = Mission
                packet.WriteByte(1);
                
                packet.WriteShort(2020);
                packet.WriteShort(3);
                packet.WriteShort(22);
                packet.WriteShort(21);
                packet.WriteShort(54);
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