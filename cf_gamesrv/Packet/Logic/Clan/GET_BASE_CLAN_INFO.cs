using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x5d)]
    public class GET_BASE_CLAN_INFO : IPacketImplement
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

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var tGetBaseClanInfoResult = new P_IGC.PROTO_GET_BASE_CLAN_INFO_RESULT();
                tGetBaseClanInfoResult.nResult = P_IGC.GET_CLAN_BASE_INFO_RESULT.GET_BASE_INFO_IS_NOT_CLAN_MEMBER;
                tGetBaseClanInfoResult.ClanKey = 0;
                tGetBaseClanInfoResult.ClanGrade = P_IGC.CLAN_GRADE.E_CLAN_GRADE_END;
                tGetBaseClanInfoResult.UnitInfo.byUnitLevel01 = 0;
                tGetBaseClanInfoResult.UnitInfo.byUnitLevel02 = 0;
                tGetBaseClanInfoResult.UnitInfo.byUnitLevel03 = 0;
                tGetBaseClanInfoResult.UnitInfo.byUnitLevel04 = 0;

                var packet = new CPacketWriter(0x10, 0x01, 0x5e);
                packet.CopyToUserDataArea( tGetBaseClanInfoResult );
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