using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Group
{
    [PacketImpl(0xc4, 0x04, 0xb2)]
    public class BUDDY_CHANGE_VIEW_OFFLINE_REQ : IPacketImplement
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
            var bView = pPackage.ReadByte();

            //SendResultPacket(token, bView);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, byte bView)
        {
            try
            {
                var packet = new CPacketWriter(0xc4, 0x04, 0xb3);
                packet.WriteInt(0); // result
                packet.WriteInt(bView);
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