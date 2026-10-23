using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x03)]
    public class AL_LEAGUELIST_REQ : IPacketImplement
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
                // PROTOCOL_AUTOLEAGUE_LEAGUELIST_RES_START
                var packet = new CPacketWriter(0x0a, 0x11, 0x04);
                CServer.SendMessage(token, packet);
                
                // PROTO_AUTOLEAGUE_LEAGUELIST_RES
                var tLeagueListRet = new P_ATNM.PROTO_AUTOLEAGUE_LEAGUELIST_RES();
                tLeagueListRet.eResult = eResult;
                tLeagueListRet.m_dwCount = 1;
                tLeagueListRet.m_arrLeagueList = new P_ATNM.LeagueList[10];

                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_dwLeagueIndex = 122;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_MasterUsn = token.tStatInfo.nUserID;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_szMasterNickName = token.tStatInfo.szCallName;
                // 0 Continous, 1 Daily
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_dwLeagueScheduleType = 0;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_dwLeagueMatchType = P_ATNM.MatchType.MATCH_8_TYPE;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_dwMap = 0x71;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_dwMode = ROUNDTYPE.ROUNDTYPE_TEAMMATCH;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_bVisit = 1;
                
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime = new SYSTEMTIME();
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wYear = 2020;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wMonth = 4;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wDayOfWeek = 6;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wDay = 7;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wHour = 12;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wMinute = 9;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wSecond = 44;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_tStartTime.wMilliseconds = 101;
                
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_szLeagueName = "IPGra CF - Official League";
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_szLeaguePW = "";
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_szLeagueDesc =
                    "Join our reward-attracting official league right now!";
                // 0 Recruiting, 1 Running, 2 Running (Greyed out), 3 End
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_dwLeagueStatus = 0;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_bEnableCancel = 1;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueInfo.m_szLeagueItemID = "9000030301";

                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_dwLeagueIndex = 122;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_dwRewardCount = 0;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_arrRewardItem = new P_ATNM.Reward_Item[8];
                
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_arrRewardItem[0].m_szItemID = "2010044701";
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_arrRewardItem[0].m_dwRewardType = 1;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_arrRewardItem[0].m_bBaseItem = 1;
                
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_arrRewardItem[1].m_szItemID = "2010044801";
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_arrRewardItem[1].m_dwRewardType = 2;
                tLeagueListRet.m_arrLeagueList[0].m_stLeagueReward.m_arrRewardItem[1].m_bBaseItem = 1;

                tLeagueListRet.m_arrLeagueList[0].m_dwCurrentTeamCount = 12;
                tLeagueListRet.m_arrLeagueList[0].m_dwMaxTeamCount = 8;
                tLeagueListRet.m_arrLeagueList[0].m_isJoinedLeague = 0;
                
                packet = new CPacketWriter(0x0a, 0x11, 0x05);
                packet.CopyToUserDataArea(tLeagueListRet);
                CServer.SendMessage(token, packet);
                
                // PROTOCOL_AUTOLEAGUE_LEAGUELIST_RES_END
                packet = new CPacketWriter(0x0a, 0x11, 0x06);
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