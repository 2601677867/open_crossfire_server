using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x22)]
    public class AL_LEAVETEAMROOMUSER_REQ : IPacketImplement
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
            var dwLeagueIndex = pPackage.ReadUInt();
            var dwTeamIndex = pPackage.ReadUInt();
            SendData(token, dwLeagueIndex, dwTeamIndex);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, uint dwLeagueIndex, uint dwTeamIndex)
        {
            try
            {
                // PROTO_AUTOLEAGUE_LEAVETEAMROOMUSER_RES
                var tLeagueInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_LEAVETEAMROOMUSER_RES();
                tLeagueInfoRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tLeagueInfoRet.m_dwLeagueIndex = dwLeagueIndex;
                tLeagueInfoRet.m_dwTeamIndex = dwTeamIndex;
                tLeagueInfoRet.m_bIsTournamentOpen = 0;
                
                var packet = new CPacketWriter(0x0a, 0x11, 0x23);
                packet.CopyToUserDataArea(tLeagueInfoRet);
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