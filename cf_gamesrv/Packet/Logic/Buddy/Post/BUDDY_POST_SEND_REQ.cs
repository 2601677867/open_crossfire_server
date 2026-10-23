using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Post
{
    [PacketImpl(0xbf, 0x03, 0x23)]
    public class BUDDY_POST_SEND_REQ : IPacketImplement
    {
        public void ProcessPacket(byte[] buff, CMMUserContext cContext)
        {
            //if (buff.Length != ?) { SetLastResult(EPacketError.INCORRECT_PACKET_LENGTH); return; }
            if (cContext.tStatInfo.nUserID == -1) return;

            try
            {
                __DoInternalProcessPacket(new CBufferReader(buff), cContext);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                //SendResultPacket(EResponse.ERROR);
            }
        }

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            CServerLog.GetLogger().info($"BUDDY_POST_SEND_REQ USN {token.tStatInfo.nUserID}");

            var szName = pPackage.ReadString(13);
            var szContents = pPackage.ReadString(100);
            pPackage.ReadByte(); // 0x4d (77)? Type??
            
            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x03, 0x24);
                packet.WriteInt(0);
                packet.WriteByte(1);
                packet.WriteByte(1);
                CServer.SendMessage(token, packet);
                
                // send to others
                packet = new CPacketWriter(0xc0, 0x03, 0x2c);
                packet.WriteLong(NativeUtil.GetTimestamp()); // lMsgSrl
                packet.WriteLong(token.tStatInfo.nUserID); // FromUSN
                packet.WriteString(token.tStatInfo.szCallName, 13); // FromNick
                packet.WriteByte(77);
                packet.WriteByte(78); // Type
                packet.WriteInt(NativeUtil.GetTimestamp());
                packet.WriteString("szContents...", 100);
                packet.WriteByte(0); // Border type? 73 = Special Red, 72 = Normal
                packet.WriteInt(0); // Icon type,
                packet.WriteInt(0); // Server Process Type
                packet.WriteByte(0);
                
                packet.WriteBytes(0, 8);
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