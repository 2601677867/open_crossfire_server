using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x4B)]
    public class CLANMGRSERVER_GET_STAFF_INFO
        : IPacketImplement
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
            var tGetStaffInfoRet = new P_IGC.PROTO_CLANMGRSERVER_GET_STAFF_INFO_RESULT();
            tGetStaffInfoRet.nResult = P_IGC.GET_STAFF_INFO_RESULT.GET_STAFF_INFO_SUCCESS;
            tGetStaffInfoRet.wCountOfList = 1;
            tGetStaffInfoRet.GradeInfo = new P_IGC.CLAN_GRADE_INFO[tGetStaffInfoRet.wCountOfList];
            tGetStaffInfoRet.GradeInfo[0].lUsn = 10004;
            tGetStaffInfoRet.GradeInfo[0].byLevel = 10;
            tGetStaffInfoRet.GradeInfo[0].Grade = P_IGC.CLAN_GRADE.E_CLAN_GRADE_STAFF_01;
            tGetStaffInfoRet.GradeInfo[0].szMemberNick = "[V]Alex";
            
            SendData(token, tGetStaffInfoRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGRSERVER_GET_STAFF_INFO_RESULT tGetStaffInfoRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x4C);
                packet.CopyToUserDataArea( tGetStaffInfoRet );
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