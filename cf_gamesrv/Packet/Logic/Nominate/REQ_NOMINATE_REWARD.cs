using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Nominate
{
    [PacketImpl(0x0a, 0x0c, 0x0e)]
    public class REQ_NOMINATE_REWARD : IPacketImplement
    {
        #region Shared
        
        private enum FRIEND_REWARD_RESULT
        {
            FRIEND_REWARD_RESULT_SUCCESS = 1,
            FRIEND_REWARD_RESULT_ERROR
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
                SendResult(1, token);
            }
        }

        #endregion

        #region Internal Methods

        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            // PROTO_FPOINT_REWARD_REQ
            SendResult(1, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(int result, CMMUserContext token)
        {
            try
            {
                // PROTO_FPOINT_REWARD_ACK
                var packet = new CPacketWriter(0x0a, 0x0c, 0x0f);
                packet.WriteInt((int) FRIEND_REWARD_RESULT.FRIEND_REWARD_RESULT_SUCCESS);
                
                // rewardItem_Levels
                packet.WriteLong(5);
                packet.WriteLong(9);
                packet.WriteLong(9);
                
                // rewardItem_Types
                packet.WriteLong(71);
                packet.WriteLong(71);
                packet.WriteLong(0);
                
                // rewardItem_Ids
                packet.WriteLong(9000023201);
                packet.WriteLong(9000023301);
                packet.WriteLong(0);
                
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