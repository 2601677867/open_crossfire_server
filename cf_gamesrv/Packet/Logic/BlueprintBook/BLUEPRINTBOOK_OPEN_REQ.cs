using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.BlueprintBook
{
    [PacketImpl(0x0a, 0x1e, 0x03)]
    public class BLUEPRINTBOOK_OPEN_REQ : IPacketImplement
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
            var szItemId = pPackage.ReadString(10, true);
            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x1e, 0x04);
                packet.WriteRaw("000900f9257218020000000a000000015d267218020000000a00000001c1267218020000000a0000000179327218020000000a0000000141337218020000000a000000019d457218020000000a0000000171447218020000001400000001d544721802000000140000000139457218020000001e00000001");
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