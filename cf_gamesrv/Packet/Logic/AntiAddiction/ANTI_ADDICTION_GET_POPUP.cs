using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AntiAddiction
{
    [PacketImpl(0x01, 0xFD, 0x00)]
    public class ANTI_ADDICTION_GET_POPUP : IPacketImplement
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
            //SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                // Anti-addiction System
                // 01 FD 00, reply 01 FE 00, struct size 1028 (MUST!!!)
                // sub_1040A5E0
                // 1 = MSG, 2 = FORCE LEAVE GAME
                var packetn = new CPacketWriter(0x01, 0xFE, 0x00);
                packetn.WriteInt(1); // eType
                packetn.WriteString("", 1024);
                CServer.SendMessage(token, packetn);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}