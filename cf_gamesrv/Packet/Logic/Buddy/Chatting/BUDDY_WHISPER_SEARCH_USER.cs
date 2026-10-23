using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Chatting
{
    [PacketImpl(0xbf, 0x02, 0x60)]
    public class BUDDY_WHISPER_SEARCH_USER : IPacketImplement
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
            pPackage.ReadInt(); // -1
            pPackage.ReadInt(); // -1
            var szName = pPackage.ReadString(13);

            SendResultPacket(token, szName);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, string szName)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x02, 0x61);
                packet.WriteInt(0);
                // 0: success
                // 1: offline
                // 2: not exist
                
                packet.WriteString(szName, 13);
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