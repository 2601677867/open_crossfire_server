using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;

namespace cf_gamesrv.Packet.Logic.Buddy.Basic
{
    [PacketImpl(0xbf, 0x03, 0x85)]
    public class BUDDY_SEARCH_USER_REQ : IPacketImplement
    {
        #region Shared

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
        }
        
        #endregion
    }
}