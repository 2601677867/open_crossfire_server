using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Special
{
    [PacketImpl(0x01, 0xF9, 0x01)]
    public class UCC_SPRAY_SAVE_REQ : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }
        
        private enum EUCCSPRAY_RET
        {
            UCCSPRAY_SUCCESS,
            UCCSPRAY_DB_SAVE_FAIL,
            UCCSPRAY_ABUSE_WORDS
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
            var szCSprayText1 = pPackage.ReadString(13);
            var szCSprayText2 = pPackage.ReadString(13);
            var nCTextColorIndex = pPackage.ReadByte();
            var nCBackGroudIndex = pPackage.ReadByte();
            var nInvenSRL = pPackage.ReadLong();
            
            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0xF9, 0x02);
                packet.WriteInt((int) EUCCSPRAY_RET.UCCSPRAY_SUCCESS);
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