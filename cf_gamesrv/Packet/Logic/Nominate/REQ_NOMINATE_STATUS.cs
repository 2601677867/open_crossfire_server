using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Nominate
{
    [PacketImpl(0x0a, 0x0c, 0x00)]
    public class REQ_NOMINATE_STATUS : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }
        
        private enum MY_SUGGEST_STATUS
        {
            MY_SUGGEST_STATUS_CAN,
            MY_SUGGEST_STATUS_ALREADY,
            MY_SUGGEST_STATUS_OLD_CANT,
            MY_SUGGEST_STATUS_GRADUATE
        }

        private enum SUGGEST_ME_STATUS
        {
            SUGGEST_ME_STATUS_NONE,
            SUGGEST_ME_STATUS_ALREADY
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
            // PROTO_FPOINT_CHECK_REQ
            CServerLog.GetLogger().info($"[PROTO_FPOINT_CHECK_REQ/REQ_NOMINATE_STATUS] USN {token.tStatInfo.nUserID}");
            SendResult(1, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(int result, CMMUserContext token)
        {
            try
            {
                // PROTO_FPOINT_CHECK_ACK
                var packet = new CPacketWriter(0x0a, 0x0c, 0x01);
                packet.WriteInt((int) MY_SUGGEST_STATUS.MY_SUGGEST_STATUS_CAN); // mySuggestStatus, MM_PK.MY_SUGGEST_STATUS
                packet.WriteInt((int) SUGGEST_ME_STATUS.SUGGEST_ME_STATUS_NONE); // suggestMeStatus, MM_PK.SUGGEST_ME_STATUS
                packet.WriteString("", 13); // sleepNickName
                packet.WriteInt(0); // sleepCount, if > 0, nickname is the exception
                packet.WriteInt(0); // bSleep
                packet.WriteInt(0); // totalFriend
                packet.WriteInt(0); // unknown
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