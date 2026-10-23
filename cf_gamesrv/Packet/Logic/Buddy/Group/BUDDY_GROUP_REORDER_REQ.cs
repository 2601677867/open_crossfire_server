using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Group
{
    [PacketImpl(0xc4, 0x04, 0x56)]
    public class BUDDY_GROUP_REORDER_REQ : IPacketImplement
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
            // 0 : Move Down, 1 : Move Up
            var iCommand = pPackage.ReadByte();
            var iGroupIndex = pPackage.ReadInt();
            
            SendResultPacket(token, iCommand, iGroupIndex);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, byte iCommand, int iGroupIndex)
        {
            try
            {
                var packet = new CPacketWriter(0xc4, 0x04, 0x57);
                packet.WriteInt(0); // result
                packet.WriteByte(iCommand);
                packet.WriteInt(1); // new group index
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