using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x42, 0x00)]
    public class REQ_START_GAME : IPacketImplement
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
            if (token.tStatInfo.nRoomID == -1)
            {
                return;
            }
            
            var map = pPackage.ReadUShort();
            var bUnknown = pPackage.ReadByte();
            var bAI2AddFuel = pPackage.ReadByte();
            var bAI2AddFuelCount = pPackage.ReadByte();
            var bUnknow2 = pPackage.ReadByte();

            var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            
            // ensure it's host doing
            if (pRoomInfo.m_pHost.tStatInfo.nUserID != token.tStatInfo.nUserID)
            {
                return;
            }

            lock (pRoomInfo.m_gStartPendingPlayers)
            {
                if (pRoomInfo.m_gStartPendingPlayers.Count > 0) // starting!!!
                {
                    return;
                }
            }

            if (pRoomInfo.m_bStarted)
            {
                SendResult(1, token);
                return;
            }
            
            if (pRoomInfo.m_nBotCount > 0 &&
                (pRoomInfo.m_bPassword || pRoomInfo.m_nAllowIntrusion == 0))
            {
                //SendResult(4, token);
                //return;
            }
            
            // BAN: 大桥-战神开房, CF 点爆炸
            if (pRoomInfo.m_nMapIndex == 111)
            {
                //SendResult(4, token);
                //return;
            }

            var nPreparedPlayers = 0;
            foreach (var pPlayer in pRoomInfo.m_gPlayers)
            {
                if (pPlayer == null) continue;
                
                if (pPlayer.tStatInfo.bPrepared || pRoomInfo.m_pHost.tStatInfo.nUserID == pPlayer.tStatInfo.nUserID)
                {
                    nPreparedPlayers++;
                }
                else if (pPlayer.tStatInfo.nUserID == -1) // BOT
                {
                    //if (!CRoomManager.IsRealSimMode(token.iPlayer.nChannelID, token.iPlayer.nRoomID))
                    {
                        nPreparedPlayers++;
                    }
                }
            }

            if (nPreparedPlayers < 2)
            {
                CServerLog.GetLogger().info($"[PROTOCOL_REQ_START_GAME] NOT ENOUGH PLAYERS / Host = {token.tStatInfo.nUserID}");
                //SendResult(2, token); // not enough players
                // 1 : game already started
                // 2 : not ready
                // 3 : room is not balanced
                // 4 : select host failed
                // 5 : host start fail
                // 6 : not enough players
                // 7 : unknown error
                // 9 : ???
                // 0c: cannot start a game (pop up first when sim)
                //return;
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
                                pRoomInfo.m_pHost.tStatInfo.nUserID == pRoomInfo.m_gPlayers[i].tStatInfo.nUserID ||
                                pRoomInfo.m_gPlayers[i].tStatInfo.bPrepared ||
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
                                pRoomInfo.m_pHost.tStatInfo.nUserID == pRoomInfo.m_gPlayers[8 + i].tStatInfo.nUserID ||
                                pRoomInfo.m_gPlayers[8 + i].tStatInfo.bPrepared ||
                            pRoomInfo.m_gPlayers[8 + i].tStatInfo.nUserID == -1))
                        {
                            nGRPlayersCount++;
                        }
                    }
                    
                    if (Math.Abs(nBLPlayersCount - nGRPlayersCount) >= 2)
                    {
                        CServerLog.GetLogger().info($"[PROTOCOL_REQ_START_GAME] ROOM NOT BALANCED / Host = {token.tStatInfo.nUserID}");
                        SendResult(3, token); // not balanced
                        return;
                    }
                }
            }
            
            if (!CGMSConnHandlerList.GetInstance().IsConnected(-1))
            {
                SendResult(5, token); // server's currently full
                return;
            }

            //CRoomManager.SetRoomInfo(token.iPlayer.nChannelID, token.iPlayer.nRoomID, pRoomInfo);
            CServerLog.GetLogger().info($"[PROTOCOL_REQ_START_GAME] STARTING ROOM!!! / Host = {token.tStatInfo.nUserID}");

            lock (pRoomInfo.m_gPlayers)
            {
                for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
                {
                    var nTeamIndex = (byte) (i / (pRoomInfo.m_nRoomMaxPlayer / 2));
                    var nSlotIndex = (byte) (i >= (pRoomInfo.m_nRoomMaxPlayer / 2) ? i - (pRoomInfo.m_nRoomMaxPlayer / 2) : i);

                    var pPlayer = new CRoom.EStartUserInstance
                    {
                        cContext = pRoomInfo.m_gPlayers[i],
                        m_nTeamIndex = nTeamIndex,
                        m_nSlotIndex = nSlotIndex
                    };
                    
                    if (pRoomInfo.m_gPlayers[i] != null 
                        && !pRoomInfo.m_gPlayers[i].tStatInfo.bPrepared
                        && pRoomInfo.m_gPlayers[i].tStatInfo.nUserID != -1
                        && pRoomInfo.m_gPlayers[i].tStatInfo.nUserID != pRoomInfo.m_pHost.tStatInfo.nUserID)
                    {
                        pPlayer.cContext = null; // do not add this player
                    }
                    
                    pRoomInfo.m_gStartPendingPlayers.Add(pPlayer);

                    if (pRoomInfo.m_gPlayers[i] != null &&
                        (pRoomInfo.m_gPlayers[i].tStatInfo.bPrepared
                         || pRoomInfo.m_gPlayers[i].tStatInfo.nUserID == pRoomInfo.m_pHost.tStatInfo.nUserID
                         || pRoomInfo.m_gPlayers[i].tStatInfo.nUserID == -1))
                    {
                        pRoomInfo.m_iStartPlayerCount ++;
                        
                        if (pRoomInfo.m_gPlayers[i].tStatInfo.nUserID != -1)
                        {
                            pRoomInfo.m_gPlayers[i].tStatInfo.bJoined = true;
                            
                            var UserStatusChangePacket = new CPacketWriter(0x01, 0x58, 0x00); // PROTO_CHANGE_PLAY
                            UserStatusChangePacket.WriteString(pRoomInfo.m_gPlayers[i].tStatInfo.szCallName, 13); // NickName
                            UserStatusChangePacket.WriteByte(1);
                            
                            for (var j = 0; j < pRoomInfo.m_nRoomMaxPlayer; j++)
                            {
                                var pPlayerToken = pRoomInfo.m_gPlayers[j];
                                if (pPlayerToken != null && pPlayerToken.tStatInfo.nUserID != -1 &&
                                    pPlayerToken.tStatInfo.nUserID != pRoomInfo.m_gPlayers[i].tStatInfo.nUserID)
                                {
                                    CServerLog.GetLogger().debug($"Notify {pRoomInfo.m_gPlayers[i].tStatInfo.szCallName} Join Game Packet to {pPlayerToken.tStatInfo.szCallName}");
                                    
                                    CServer.SendMessage(pPlayerToken, UserStatusChangePacket);
                                }
                            }
                            
                            
                        }
                    }
                }
            } // put all ready players to pending array */

            // after host info
            // For Jump Mode... Fastest Server Record
            var Packet_ModeRecord = new CPacketWriter(0x01, 0x2b, 0x01);
            Packet_ModeRecord.WriteString("[DEV]Red_K", 13);
            Packet_ModeRecord.WriteFloat(122.69f);
            Packet_ModeRecord.WriteInt(0); // 1=It's My Record?
            //CServer.SendMessage(token, Packet_ModeRecord);

            //return;
            
            //CBaseGameNetworkHandler.SendStartHost(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);

            //SendResult(0, token);

            CRoomUtil.NotifyStartGamePending(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
        }
        
        #endregion

        #region Send Result
        
        private void SendResult(int nResult, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x43, 0x00);
                packet.WriteInt(nResult);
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