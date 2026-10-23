using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x19)]
    public class AL_LEAVETEAMUSER_REQ : IPacketImplement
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
                // PROTO_AUTOLEAGUE_LEAVETEAMUSER_RES
                var tLeagueInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_LEAVETEAMUSER_RES();
                tLeagueInfoRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tLeagueInfoRet.m_dwLeagueIndex = dwLeagueIndex;
                tLeagueInfoRet.m_dwTeamIndex = dwTeamIndex;
                tLeagueInfoRet.m_dwTeamStatus = 0;
                tLeagueInfoRet.m_bTeamDestroy = 0;
                
                var packet = new CPacketWriter(0x0a, 0x11, 0x1a);
                packet.CopyToUserDataArea(tLeagueInfoRet);
                CServer.SendMessage(token, packet);
                
                var tDeleteUserTeamRoomRet = new P_ATNM.PROTO_AUTOLEAGUE_DELETEUSER_TEAMROOM_CMD();
                tDeleteUserTeamRoomRet.m_dwLeagueIndex = dwLeagueIndex;
                tDeleteUserTeamRoomRet.m_dwTeamIndex = dwTeamIndex;
                tDeleteUserTeamRoomRet.m_dwTeamStatus = 0;
                tDeleteUserTeamRoomRet.m_DeleteUSN = token.tStatInfo.nUserID;
                // 2 = quit?
                tDeleteUserTeamRoomRet.m_dwDeleteReason = 2;
                tDeleteUserTeamRoomRet.m_dwTeamUserIndex = 231;
                tDeleteUserTeamRoomRet.m_bTeamDestory = 0;
                tDeleteUserTeamRoomRet.m_TeamMasterUSN = token.tStatInfo.nUserID;
                
                // PROTO_AUTOLEAGUE_JOINUSER_TEAMROOM_CMD
                packet = new CPacketWriter(0x0a, 0x11, 0x30);
                packet.CopyToUserDataArea(tDeleteUserTeamRoomRet);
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