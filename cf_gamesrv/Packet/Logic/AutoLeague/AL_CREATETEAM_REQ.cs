using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x13)]
    public class AL_CREATETEAM_REQ : IPacketImplement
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
            var szName = pPackage.ReadString(33);
            var szPW = pPackage.ReadString(6);
            SendData(token, dwLeagueIndex);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, uint dwLeagueIndex)
        {
            try
            {
                // PROTO_AUTOLEAGUE_CREATETEAM_RES
                var tLeagueInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_CREATETEAM_RES();
                tLeagueInfoRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tLeagueInfoRet.m_dwLeagueIndex = dwLeagueIndex;
                tLeagueInfoRet.m_dwTeamIndex = 300;

                var packet = new CPacketWriter(0x0a, 0x11, 0x14);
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