using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x49)]
    public class CLANMGRSERVER_GET_TOTAL_UNIT_INFO : IPacketImplement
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
            var tGetTotalUnitRet = new P_IGC.PROTO_CLANMGRSERVER_GET_TOTAL_UNIT_RESULT();
            tGetTotalUnitRet.nResult = P_IGC.GET_TOTAL_UNIT_RESULT.TOTAL_UNIT_INFO_SUCCESS;
            tGetTotalUnitRet.wCountOfList = 1;
            tGetTotalUnitRet.TotalUnitInfo = new P_IGC.CLAN_TOTAL_UNIT_INFO[tGetTotalUnitRet.wCountOfList];
            tGetTotalUnitRet.TotalUnitInfo[0].GradeInfo = new P_IGC.CLAN_GRADE_INFO();
            tGetTotalUnitRet.TotalUnitInfo[0].UnitInfo = new CLAN_UNIT_INFO();

            tGetTotalUnitRet.TotalUnitInfo[0].GradeInfo.byLevel = 41;
            tGetTotalUnitRet.TotalUnitInfo[0].GradeInfo.Grade = P_IGC.CLAN_GRADE.E_CLAN_GRADE_STAFF_01;
            tGetTotalUnitRet.TotalUnitInfo[0].GradeInfo.lUsn = 10004;
            tGetTotalUnitRet.TotalUnitInfo[0].GradeInfo.szMemberNick = "[V]Alex";

            SendData(token, tGetTotalUnitRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGRSERVER_GET_TOTAL_UNIT_RESULT tGetTotalUnitRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x4a);
                packet.CopyToUserDataArea( tGetTotalUnitRet );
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