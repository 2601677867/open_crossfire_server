using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.VVIP
{
    [PacketImpl(0x0a, 0x0e, 0x0c)]
    public class PRIS_COLOR_REQ : IPacketImplement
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
            CServerLog.GetLogger().info($"[PRIS_COLOR_REQ] USN {token.tStatInfo.nUserID}");
            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x0e, 0x0d); // iris color
                packet.WriteInt(0);
                packet.WriteShort(0);

                // by default 6 * 00s
                // preset no
                /*packet.WriteInt(8);
                // item index
                packet.WriteInt(0x2851);
                packet.WriteInt(0);
                //
                packet.WriteInt(0xff);
                packet.WriteInt(1);
                //
                packet.WriteInt(0x16db1d);
                packet.WriteInt(0x24);
                //
                packet.WriteInt(0xff0001);
                packet.WriteInt(0x40);
                //
                packet.WriteInt(0xbbff);
                packet.WriteInt(0x0f);
                
                packet.WriteInt(0xffffff);
                packet.WriteInt(7);
                
                packet.WriteInt(0);*/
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