using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x3F)]
    public class CLANMGR_CANCEL_TRANSFER_MASTER : IPacketImplement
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
            var tCancelTransferMasterRet = new P_IGC.PROTO_CLANMGR_CANCLE_TRANSFER_MASTER_RESULT();
            tCancelTransferMasterRet.nResult = P_IGC.CANCLE_TRANSFER_MASTER_RESULT.CANCLE_MASTER_SUCCESS;
            //tCancelTransferMasterRet.lNextMasterUsn = 10003;

            SendData(token, tCancelTransferMasterRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CANCLE_TRANSFER_MASTER_RESULT tCancelTransferMasterRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x40);
                packet.CopyToUserDataArea( tCancelTransferMasterRet );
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