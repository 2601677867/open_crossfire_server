using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x3C)]
    public class CLANMGR_REQUEST_TRANSFER_MASTER : IPacketImplement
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
            var lNextMasterUsn = pPackage.ReadULong();
            
            var tReqTransferMasterRet = new P_IGC.PROTO_CLANMGR_REQUEST_TRANSFER_MASTER_RESULT();
            tReqTransferMasterRet.nResult = P_IGC.REQUEST_TRANSFER_MASTER_RESULT.TRANSFER_MASTER_SUCCESS;
            tReqTransferMasterRet.lNextMasterUsn = lNextMasterUsn;
            
            SendData(token, tReqTransferMasterRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_REQUEST_TRANSFER_MASTER_RESULT tReqTransferMasterRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x3D);
                packet.CopyToUserDataArea( tReqTransferMasterRet );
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