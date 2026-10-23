using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Basic
{
    [PacketImpl(0xbf, 0x01, 0x97)]
    public class BUDDY_DELETE_REQ : IPacketImplement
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
            var lUSN = pPackage.ReadLong();

            SendResultPacket(token, lUSN);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long lUSN)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x01, 0x98);
                packet.WriteInt(0);
                packet.WriteLong(lUSN);
                CServer.SendMessage(token, packet);
                
                // To Others
                packet = new CPacketWriter(0xc0, 0x01, 0x99);
                packet.WriteLong(lUSN);
                packet.WriteString("[V]Alex", 13);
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