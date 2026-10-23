using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x33)]
    public class AL_LEAGUEBASEREWARD_REQ : IPacketImplement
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
                SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SERVER_ERROR, token);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            //SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SERVER_NOT_CONNECTED, token);
            SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE eResult, CMMUserContext token)
        {
            try
            {
                // P_ATNM.PROTO_AUTOLEAGUE_LEAGUEBASEREWARD_RES
                var tBaseRewardRet = new P_ATNM.PROTO_AUTOLEAGUE_LEAGUEBASEREWARD_RES();
                
                tBaseRewardRet.m_arrLeagueRewardItem = new P_ATNM.League_Reward_Item[3];
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_dwLeagueIndex = 0;
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_dwRewardCount = 2;
                
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_arrRewardItem = new P_ATNM.Reward_Item[8];
                
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_arrRewardItem[0].m_szItemID = "2010044701";
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_arrRewardItem[0].m_dwRewardType = 1;
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_arrRewardItem[0].m_bBaseItem = 1;
                
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_arrRewardItem[1].m_szItemID = "2010044801";
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_arrRewardItem[1].m_dwRewardType = 2;
                tBaseRewardRet.m_arrLeagueRewardItem[0].m_arrRewardItem[1].m_bBaseItem = 1;

                var packet = new CPacketWriter(0x0a, 0x11, 0x34);
                packet.CopyToUserDataArea(tBaseRewardRet);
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