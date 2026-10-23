using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x4d, 0x00)]
    public class REQ_JOIN_GAME : IPacketImplement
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
        
        private void __DoInternalProcessPacket(CBufferReader pReader, CMMUserContext token)
        {
            // PROTOCOL_JOIN_GAME
            if (token.tStatInfo.nRoomID == -1)
            {
                return;
            }

            var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            
            if (token.tStatInfo.bJoined)
            {
                SendResult(pRoomInfo, JOINGAME_RESULT.JOINGAME_NOEMPTYSPACE, token);
                return;
            }

            if (pRoomInfo.AmIBanned(token.tStatInfo.nUserID))
            {
                SendResult(pRoomInfo, JOINGAME_RESULT.JOINGAME_BANNED, token);
                return;
            }

            if (pRoomInfo.m_iStartPlayerCount != 0)
            {
                SendResult(pRoomInfo, JOINGAME_RESULT.JOINGAME_WAITING_START, token);
                return;
            }

            if (!pRoomInfo.m_bStarted)
            {
                SendResult(pRoomInfo, JOINGAME_RESULT.JOINGAME_NOTSTART, token);
                return;
            }

            if (CRoomManager.RequireCheckBalance(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID))
            {
                lock (pRoomInfo.m_gPlayers)
                {
                    // check balance
                    // find BL players count
                    var nBLPlayersCount = 0;
                    for (var i = 0; i < 8; i++)
                    {
                        if (pRoomInfo.m_gPlayers[i] != null && (
                                pRoomInfo.m_gPlayers[i].tStatInfo.bJoined ||
                                pRoomInfo.m_gPlayers[i].tStatInfo.nUserID == -1))
                        {
                            nBLPlayersCount++;
                        }
                    }

                    // find GR players count
                    var nGRPlayersCount = 0;
                    for (var i = 0; i < 8; i++)
                    {
                        if (pRoomInfo.m_gPlayers[8 + i] != null && (
                                pRoomInfo.m_gPlayers[8 + i].tStatInfo.bJoined ||
                                pRoomInfo.m_gPlayers[8 + i].tStatInfo.nUserID == -1))
                        {
                            nGRPlayersCount++;
                        }
                    }

                    if (token.tStatInfo.nTeamIndex == 0)
                    {
                        nBLPlayersCount++;
                    }
                    else
                    {
                        nGRPlayersCount++;
                    }

                    if (Math.Abs(nBLPlayersCount - nGRPlayersCount) >= 2)
                    {
                        CServerLog.GetLogger()
                            .info($"[PROTOCOL_REQ_JOIN_GAME] Not BALANCED / Intruder = {token.tStatInfo.nUserID}");
                        SendResult(pRoomInfo, JOINGAME_RESULT.JOINGAME_NOBALANCE, token); // not balanced
                        return;
                    }
                }
            }

            // 1: preparing
            // 2: 对方已满员
            // 3: 双方人数不平衡

            // 3 * 0x00
            CRoomUtil.NotifyJoinGamePending(token);
            
            SendToGMS(pRoomInfo, token);
            SendResult(pRoomInfo, JOINGAME_RESULT.JOINGAME_SUCCESS, token);
        }
        
        #endregion

        #region Send Result
        
        private void SendResult(CRoom pRoomInfo, JOINGAME_RESULT eResult, CMMUserContext token)
        {
            var tResult = new MM_PK.PROTO_JOINGAME_RESULT();
            tResult.gamePort = pRoomInfo.m_nAppPort;
            tResult.gameAddr = pRoomInfo.m_dwAppAddrInet;
            tResult.sHostTeam = -1;
            tResult.sHostIndex = -1;
            tResult.eResult = eResult;
            
            var CPacketWriter = new CPacketWriter();
            CPacketWriter.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
            CPacketWriter.SetSecondClass(MM_PK.PROTOCOL_JOINGAME_RESULT);
            CPacketWriter.CopyToUserDataArea(tResult);
            CServer.SendMessage(token, CPacketWriter);
        }

        private void SendToGMS(CRoom pRoomInfo, CMMUserContext cContext)
        {
            var tResult = new GMS_PK.PROTO_GMGMT_GAMEJOIN();
            tResult.nGameServerManagerKey = pRoomInfo.m_nGameServerManagerKey;
            //tResult.nServerNumber = cContext.tStatInfo.nServerID;
            tResult.nChannelNumber = cContext.tStatInfo.nChannelID;
            tResult.nRoomNumber = cContext.tStatInfo.nRoomID;

            //CBaseGameNetworkHandler.CopyUserInfo(cContext, ref tResult.tProtoMgmtGameStartUserInfo,
            //    pRoomInfo.m_eRoundType, cContext.tStatInfo.nTeamIndex, cContext.tStatInfo.nSlotIndex, false);
            
            var CPacketWriter = new CPacketWriter();
            CPacketWriter.SetFirstClass(GMS_PK.PROTOCOL_MM);
            CPacketWriter.SetSecondClass(GMS_PK.PROTOCOL_GMGMT_GAMEJOIN);
            CPacketWriter.CopyToUserDataArea(tResult);                    
            CGMSConnHandlerList.GetInstance().SendPacket(pRoomInfo.m_nGameMgmtServerKey, CPacketWriter);
        }

        #endregion
    }
}