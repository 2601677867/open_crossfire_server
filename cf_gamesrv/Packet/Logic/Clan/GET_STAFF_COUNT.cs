using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x59)]
    public class GET_STAFF_COUNT : IPacketImplement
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
            var tGetStaffCountRet = new P_IGC.PROTO_GET_STAFF_COUNT_RESULT();
            tGetStaffCountRet.nResult = P_IGC.REQUEST_CLAN_COUNT_INFO_RESULT.REQUEST_CLAN_COUNT_INFO_SUCCESS;
            tGetStaffCountRet.ucSubMasterCount = 0;
            tGetStaffCountRet.ucStaff01Count = 0;
            tGetStaffCountRet.ucStaff02Count = 0;
            tGetStaffCountRet.ucStaff03Count = 0;
            tGetStaffCountRet.ucStaff04Count = 0;
            
            SendData(token, tGetStaffCountRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_GET_STAFF_COUNT_RESULT tGetStaffCountRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x5a);
                packet.CopyToUserDataArea( tGetStaffCountRet );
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