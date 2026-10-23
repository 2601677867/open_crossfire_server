using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x09)]
    public class AL_TEAMLIST_REQ : IPacketImplement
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
            SendData(token, dwLeagueIndex);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, uint dwLeagueIndex)
        {
            try
            {
                // PROTO_AUTOLEAGUE_TEAMLIST_RES
                var tLeagueInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_TEAMLIST_RES();
                tLeagueInfoRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tLeagueInfoRet.m_dwLeagueIndex = dwLeagueIndex;
                tLeagueInfoRet.m_TeamCount = 1;
                tLeagueInfoRet.m_dwJoinedTeamIndex = 0;
                tLeagueInfoRet.m_arrTeamInfo = new P_ATNM.Team_Info[48];
                
                tLeagueInfoRet.m_arrTeamInfo[0].m_dwLeagueIndex = dwLeagueIndex;
                tLeagueInfoRet.m_arrTeamInfo[0].m_dwTeamIndex = 767;
                tLeagueInfoRet.m_arrTeamInfo[0].m_TeamMasterUsn = 0;
                tLeagueInfoRet.m_arrTeamInfo[0].m_szTeamName = "GameMaster Team";
                tLeagueInfoRet.m_arrTeamInfo[0].m_szTeamPW = "123";
                // 0, Assembling, 1 Confirmed, 2 Waiting
                tLeagueInfoRet.m_arrTeamInfo[0].m_dwStatus = 0;
                tLeagueInfoRet.m_arrTeamInfo[0].m_dwRecord = 0;
                tLeagueInfoRet.m_arrTeamInfo[0].m_dwTeamUserCount = 1;
                tLeagueInfoRet.m_arrTeamInfo[0].m_dwWaitingNo = 0;

                var packet = new CPacketWriter(0x0a, 0x11, 0x0a);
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