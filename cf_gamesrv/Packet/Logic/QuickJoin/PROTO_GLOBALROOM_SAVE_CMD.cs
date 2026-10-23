using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.QuickJoin
{
    [PacketImpl(0x01, 0x13, 0x06)]
    public class PROTO_GLOBALROOM_SAVE_CMD : IPacketImplement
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
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] PROTO_GLOBALROOM_SAVE_CMD");

            SendData(token, 4);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, int result)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x13, 0x04);
                packet.WriteInt(result); // 4 = no room, 0 = normal
                packet.WriteInt(0); // no room = 0, or 21 d0 00 00
                packet.WriteShort(2); // server id? or 3
                packet.WriteShort(6); // ???
                packet.WriteInt(0);
                packet.WriteInt(2);
                packet.WriteInt(0xaf); // or d9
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