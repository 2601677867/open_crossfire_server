using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Group
{
    [PacketImpl(0xc4, 0x04, 0x58)]
    public class BUDDY_GROUP_CHANGE_NOTIFY_SETTING : IPacketImplement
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
            var iGroupIndex = pPackage.ReadInt();
            var bIsNotify = pPackage.ReadByte();
            
            SendResultPacket(token, bIsNotify);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, int bIsNotify)
        {
            try
            {
                var packet = new CPacketWriter(0xc4, 0x04, 0x59);
                packet.WriteInt(0); // result
                packet.WriteInt(bIsNotify);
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