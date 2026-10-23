using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Group
{
    [PacketImpl(0xc4, 0x04, 0x52)]
    public class BUDDY_GROUP_CHANGE_NAME_REQ : IPacketImplement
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
            var szGroupName = pPackage.ReadString(13);
            
            SendResultPacket(token, szGroupName, iGroupIndex);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, string szGroupName, int iGroupIndex)
        {
            try
            {
                var packet = new CPacketWriter(0xc4, 0x04, 0x53);
                packet.WriteInt(0); // result
                packet.WriteInt(iGroupIndex);
                packet.WriteString(szGroupName, 13);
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