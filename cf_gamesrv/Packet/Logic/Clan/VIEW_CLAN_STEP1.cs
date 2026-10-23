using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x01, 0xfa, 0x1c)]
    public class VIEW_CLAN_STEP1 : IPacketImplement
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

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0xfa, 0x1d);
                packet.WriteRaw("040800ffffffffffffffff0000000000000000000000000000ffffffffffffffff00000000000000000000000000b8ffffffffffffffff0000000000000000000000000050ffffffffffffffff00000000000000000000000000b8ffffffffffffffff0000000000000000000000000044");
                //CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}