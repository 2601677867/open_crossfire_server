using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Nominate
{
    [PacketImpl(0x0a, 0x0c, 0x04)]
    public class NOMINATE_NEW_REQ : IPacketImplement
    {
        #region Shared
        
        private enum FRIEND_REGISTER_RESULT
        {
            FRIEND_REGISTER_RESULT_SUCCESS,
            FRIEND_REGISTER_RESULT_NO_NICK,
            FRIEND_REGISTER_RESULT_CANT,
            FRIEND_REGISTER_RESULT_CANT_SELF,
            FRIEND_REGISTER_RESULT_LONG_REST,
            FRIEND_REGISTER_RESULT_GRADUATE,
            FRIEND_REGISTER_RESULT_BLOCK,
            FRIEND_REGISTER_RESULT_MAX
        }
        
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
                //SendResult(1, token);
            }
        }

        #endregion

        #region Internal Methods

        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            // PROTO_FPOINT_FIND_REQ
            var szToNickName = pPackage.ReadString(13);
            
            SendResult(FRIEND_REGISTER_RESULT.FRIEND_REGISTER_RESULT_SUCCESS, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(FRIEND_REGISTER_RESULT eResult, CMMUserContext token)
        {
            try
            {
                // PROTO_FPOINT_REGISTER_ACK
                var packet = new CPacketWriter(0x0a, 0x0c, 0x05);
                packet.WriteInt((int) eResult);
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