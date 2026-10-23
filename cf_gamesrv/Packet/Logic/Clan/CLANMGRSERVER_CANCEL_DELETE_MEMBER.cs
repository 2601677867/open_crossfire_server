using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x30)]
    public class CLANMGRSERVER_CANCEL_DELETE_MEMBER : IPacketImplement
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
            var lMemberUsn = pPackage.ReadULong();
            
            var tCancelDeleteRet = new P_IGC.PROTO_CLANMGRSERVER_CANCEL_DELETE_MEMBER_RESULT();
            tCancelDeleteRet.nResult = P_IGC.CANCLE_DELETE_MEMBER_RESULT.CANCLE_DELETE_SUCCESS;
            tCancelDeleteRet.lMemberUsn = lMemberUsn;
            
            SendData(token, tCancelDeleteRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGRSERVER_CANCEL_DELETE_MEMBER_RESULT tCancelDeleteRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x31);
                packet.CopyToUserDataArea( tCancelDeleteRet );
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