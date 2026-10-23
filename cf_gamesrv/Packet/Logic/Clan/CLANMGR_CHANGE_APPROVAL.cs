using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x25)]
    public class CLANMGR_CHANGE_APPROVAL : IPacketImplement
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
            var bApproval = pPackage.ReadByte();
            
            var tChangeApprovalRet = new P_IGC.PROTO_CLANMGR_CHANGE_APPROVAL_RESULT();
            tChangeApprovalRet.nResult = P_IGC.CHANGE_APPROVAL_RESULT.CHANGE_APPROVAL_SUCCESS;
            tChangeApprovalRet.bApproval = bApproval;
            
            SendData(token, tChangeApprovalRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHANGE_APPROVAL_RESULT tChangeApprovalRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x26);
                packet.CopyToUserDataArea( tChangeApprovalRet );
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