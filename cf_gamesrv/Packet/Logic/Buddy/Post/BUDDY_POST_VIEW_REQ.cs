using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Post
{
    [PacketImpl(0xbf, 0x03, 0x27)]
    public class BUDDY_POST_VIEW_REQ : IPacketImplement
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
            var lMsgSrl = pPackage.ReadLong();
            
            SendResultPacket(token, lMsgSrl);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long lMsgSrl)
        {
            try
            {
                // if have message, send this packet
                var packet = new CPacketWriter(0xc0, 0x03, 0x28);
                packet.WriteInt(0); // result
                packet.WriteLong(lMsgSrl); // lMsgSrl
                packet.WriteByte(89);
                packet.WriteString("Hello.", 100);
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