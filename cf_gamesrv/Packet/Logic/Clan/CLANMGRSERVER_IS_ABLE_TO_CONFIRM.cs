using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x51)]
    public class CLANMGRSERVER_IS_ABLE_TO_CONFIRM : IPacketImplement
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
            var tIsAbleToConfirmRet = new P_IGC.PROTO_CLANMGRSERVER_IS_ABLE_TO_CONFIRM_RESULT();
            tIsAbleToConfirmRet.nResult = P_IGC.IS_ABLE_TO_CONFIRM_RESULT.IS_ABLE_TO_CONFIRM_SUCCESS;
            tIsAbleToConfirmRet.bIsProgress = 1;
            tIsAbleToConfirmRet.bIsAbleConfirm = 1;
            tIsAbleToConfirmRet.szTransferMasterNick = "[DEV]Red_K";
            tIsAbleToConfirmRet.szConfirmDate = "20200226143721";

            SendData(token, tIsAbleToConfirmRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGRSERVER_IS_ABLE_TO_CONFIRM_RESULT tIsAbleToConfirmRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x52);
                packet.CopyToUserDataArea( tIsAbleToConfirmRet );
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