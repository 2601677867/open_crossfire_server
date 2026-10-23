using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x20)]
    public class CLANMGR_CHANGE_GRADE : IPacketImplement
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
            var ucBeforeGrade = (P_IGC.CLAN_GRADE) pPackage.ReadByte();
            var ucAfterGrade = (P_IGC.CLAN_GRADE) pPackage.ReadByte();
            
            var tChangeGradeRet = new P_IGC.PROTO_CLANMGR_CHANGE_GRADE_RESULT();
            tChangeGradeRet.nResult = P_IGC.CHANGE_GRADE_RESULT.CHANGE_GRADE_SUCCESS;
            tChangeGradeRet.lMemberUsn = lMemberUsn;
            tChangeGradeRet.ucBeforeGrade = ucBeforeGrade;
            tChangeGradeRet.ucAfterGrade = ucAfterGrade;
            
            SendData(token, tChangeGradeRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHANGE_GRADE_RESULT tChangeGradeRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x21);
                packet.CopyToUserDataArea( tChangeGradeRet );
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