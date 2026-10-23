using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x0f)]
    public class AL_UPDATELEAGUE_REQ : IPacketImplement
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
            var bVisit = pPackage.ReadInt();
            var szLeagueName = pPackage.ReadString(31);
            var szLeaguePW = pPackage.ReadString(5);
            var szLeagueDesc = pPackage.ReadString(251);
            SendData(token, dwLeagueIndex, bVisit, szLeagueName , szLeaguePW, szLeagueDesc);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, uint dwLeagueIndex, int bVisit,
            string szLeagueName, string szLeaguePW, string szLeagueDesc)
        {
            try
            {
                // PROTO_AUTOLEAGUE_UPDATELEAGUE_RES
                var tLeagueInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_UPDATELEAGUE_RES();
                tLeagueInfoRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tLeagueInfoRet.m_dwLeagueIndex = dwLeagueIndex;
                tLeagueInfoRet.m_bVisit = bVisit;
                tLeagueInfoRet.m_szLeagueName = szLeagueName;
                tLeagueInfoRet.m_szLeaguePW = szLeaguePW;
                tLeagueInfoRet.m_szLeagueDesc = szLeagueDesc;

                var packet = new CPacketWriter(0x0a, 0x11, 0x10);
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