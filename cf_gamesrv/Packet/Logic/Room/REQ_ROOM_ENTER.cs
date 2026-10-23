using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x36, 0x00)]
    public class REQ_ROOM_ENTER : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }
        
        private enum ROOMENTER_RESULT
        {
	        ROOMENTER_SUCCESS,
	        ROOMENTER_FULL,
	        ROOMENTER_WRONGROOM,
	        ROOMENTER_WRONGPASSWORD,
	        ROOMENTER_UNKNOWNERROR,
	        ROOMENTER_PLAYING,
	        ROOMENTER_CLAN_MISSMATCH,
	        ROOMENTER_BANNED,
	        ROOMENTER_MY_CLAN_FULL,
	        ROOMENTER_NOT_CONNECTABLE_TEAM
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
                SendResult(2, token);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackageReader, CMMUserContext token)
		{
			if (token.tStatInfo.nRoomID != -1)
			{
				return;
			}
			
			pPackageReader.ReadShort(); // not used
			var nRoomID = pPackageReader.ReadShort(); // nRoomID
			var szPassword = pPackageReader.ReadString(20); // szRoomPassword
			pPackageReader.ReadInt();
			pPackageReader.ReadByte();
			pPackageReader.ReadByte();
			pPackageReader.ReadByte();
			pPackageReader.ReadInt(); // ATNM_League
			pPackageReader.ReadInt(); // ATNM_Team
			pPackageReader.ReadByte();
			pPackageReader.ReadByte();
			pPackageReader.ReadByte();
			
			var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, nRoomID);
			
			if (pRoomInfo.m_pHost == null)
			{
				CServerLog.GetLogger().info(
					$"Room does not exist req id {token.tStatInfo.nChannelID} {nRoomID} nUSN {token.tStatInfo.nUserID}");
				SendResult(2, token);
				return;
			}

			if (pRoomInfo.m_szPassword != szPassword)
			{
				CServerLog.GetLogger().info(
					$"ROOM Password Wrong try {szPassword} correct {pRoomInfo.m_szPassword} {token.tStatInfo.nChannelID} {nRoomID} nUSN {token.tStatInfo.nUserID}");
				SendResult(3, token);
				return;
			}

			if (pRoomInfo.m_bStarted && pRoomInfo.m_nAllowIntrusion != 1)
			{
				CServerLog.GetLogger().info(
					$"ROOM not allowed intrusion {token.tStatInfo.nChannelID} {nRoomID} nUSN {token.tStatInfo.nUserID}");
				SendResult(2, token);
				return;
			}
			
			if (pRoomInfo.m_nCurrentPlayerCount >= pRoomInfo.m_nMaxPlayerCount)
			{
				CServerLog.GetLogger().info(
					$"ROOM is full {token.tStatInfo.nChannelID} {nRoomID} nUSN {token.tStatInfo.nUserID}");
				SendResult(1, token);
				return;
			}

			if (pRoomInfo.AmIBanned(token.tStatInfo.nUserID))
			{
				CServerLog.GetLogger().info(
					$"ROOM kicked user {token.tStatInfo.nChannelID} {nRoomID} nUSN {token.tStatInfo.nUserID}");
				SendResult(7, token);
				return;
			}

			token.tStatInfo.nRoomID = nRoomID;
			
			var (nTeamIndex, nSlotIndex) = CRoomManager.InsertPlayer(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, token);
			token.tStatInfo.nTeamIndex = (byte)nTeamIndex;
			token.tStatInfo.nSlotIndex = (byte)nSlotIndex;
			
			var newPacket = new CPacketWriter(0x01, 0x51, 0x00);
			newPacket.WriteInt(1);
			CSharedMethod.AddPlayerInfo(ref newPacket, token);
			//CServer.SendMessage(token, newPacket);
			//CChannelUtil.BroadcastChannelPlayers(newPacket, token.tStatInfo.nChannelID, token.tStatInfo.lUSN);

			lock (CSharedVariable.Channels[token.tStatInfo.nChannelID].Players)
			{
				CSharedVariable.Channels[token.tStatInfo.nChannelID].Players.Remove(token);
			}

			// Reset user status
			token.tStatInfo.bJoined = false;
			token.tStatInfo.bPrepared = false;
			
			CServerLog.GetLogger().etcinfo(
				$"<<<iUserInChannelLobby>> PROTOCOL_MM_ROOMENTER : " +
				$"{nRoomID} CHANNEL : {token.tStatInfo.nChannelID} ROOM " +
				$"======================== {token.tStatInfo.szCallName}");
			
			CBuddyUtil.OnLocalUserLocationChanged(token);
			
			SendRoomPlayers(token, nRoomID, pRoomInfo);
			SendToAnother(token, pRoomInfo);
		}
        
        #endregion

        #region Send Result

        private void SendResult(int result, CMMUserContext token)
		{
			try
			{
				// PROTO_MM_ROOMENTER_RESULT
				var newPacket = new CPacketWriter(0x01, 0x37, 0x00);
				newPacket.WriteInt(result);
				CServer.SendMessage(token, newPacket);
			}
			catch (Exception ex)
			{
				CServerLog.GetLogger().error(ex);
			}
		}

        private void CreateRoomHeader(ref CPacketWriter CPacketWriter, short nRoomNum, CRoom pRoomInfo)
        {
	        CPacketWriter.Clear();
	        CPacketWriter.WriteInt((int) ROOMENTER_RESULT.ROOMENTER_SUCCESS);
	        CPacketWriter.WriteBytes(0, 41);
	        CPacketWriter.WriteInt(0); // unknown, 5
	        CPacketWriter.WriteInt(0);
	        CPacketWriter.WriteShort(nRoomNum);
	        CPacketWriter.WriteShort(pRoomInfo.m_nRoomMaxPlayer); // nRoomMaxUser
	        CPacketWriter.WriteShort(pRoomInfo.m_nObservers);
	        CPacketWriter.WriteShort(pRoomInfo.m_nMapIndex);
	        CPacketWriter.WriteByte(pRoomInfo.m_nView); // third = 1?
	        CPacketWriter.WriteInt((int) pRoomInfo.m_eRoundType);
	        CPacketWriter.WriteByte(pRoomInfo.m_nWeaponType);
	        CPacketWriter.WriteByte(pRoomInfo.m_nRestriction);
	        CPacketWriter.WriteByte(0); // 0
	        CPacketWriter.WriteByte(0); // 0
	        CPacketWriter.WriteInt(pRoomInfo.m_nObjective);
	        CPacketWriter.WriteInt(pRoomInfo.m_nMatchGoal);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(pRoomInfo.m_nAllowIntrusion);
	        CPacketWriter.WriteFloat(pRoomInfo.m_fRespawnTime);

	        /*
	        newPacket.WriteBytes(0, 12);
	        newPacket.WriteBytes(0, 16);
	        newPacket.WriteBytes(0, 16); // tournament
	        newPacket.WriteBytes(0, 16);
	        newPacket.WriteBytes(0, 16);
	        newPacket.WriteBytes(0, 16);
	        newPacket.WriteBytes(0, 10);
	        newPacket.WriteByte(0);

	        newPacket.WriteByte(0); // 胜利基准??
	        newPacket.WriteBytes(0, 32);
	        newPacket.WriteBytes(0, 16);
	        newPacket.WriteBytes(0, 4);
	        newPacket.WriteByte(pRoomInfo.m_nExtensionPack);
	        newPacket.WriteBytes(0, 1);
	        newPacket.WriteBytes(0, 2);
	        newPacket.WriteBytes(0, 40);
	        // 200 bytes
	        */

	        CPacketWriter.WriteBytes(0, 23);
	        CPacketWriter.WriteByte(1);
	        CPacketWriter.WriteInt(0);
	        CPacketWriter.WriteByte(1);
	        CPacketWriter.WriteBytes(0, 110);

	        CPacketWriter.WriteByte(1);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(0xFF);

	        CPacketWriter.WriteByte(1);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(0xFF);
	        CPacketWriter.WriteByte(0xFF);

	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteByte(0);
	        CPacketWriter.WriteBytes(0, 170);

	        CPacketWriter.WriteInt(pRoomInfo.m_nCurrentPlayerCount);
        }

        private void SendRoomPlayers(CMMUserContext token, short nRoomNum, CRoom pRoomInfo)
		{
			try
			{
				// PROTO_MM_ROOMENTER_RESULT

				var CPacketWriter = new CPacketWriter(0x01, 0x37, 0x00);
				lock (pRoomInfo.m_gPlayers)
				{
					CreateRoomHeader(ref CPacketWriter, nRoomNum, pRoomInfo);

					var nValidUser = 0;
					var bLargeVar = false;
					for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
					{
						//var nTeamIndex = (byte)(i / (pRoomInfo.m_nRoomMaxPlayer / 2)); // CHANGED
						var userToken = pRoomInfo.m_gPlayers[i];
						
						if (userToken != null)
						{
							//CServerLog.GetLogger().info("usn {0} ({1}, {2})",
							//	userToken.tStatInfo.lUSN, userToken.tStatInfo.nTeamIndex,
							//	userToken.tStatInfo.nSlotIndex);
							nValidUser++;
						}
						
						if (userToken == null)
						{
							//CSharedMethod.AddEmptyPlayerRoomInfo(ref newPacket);
						}
						else if (pRoomInfo.m_pHost.tStatInfo.nUserID == userToken.tStatInfo.nUserID)
						{
							CSharedMethod.AddPlayerRoomInfo(ref CPacketWriter, userToken, userToken.tStatInfo.nTeamIndex, 1);
						}
						else if (userToken.tStatInfo.nUserID == -1)
						{
							CSharedMethod.AddBotRoomInfo(ref CPacketWriter, userToken.tStatInfo.nTeamIndex, 
								 userToken.tStatInfo.nSlotIndex);
						}
						else
						{
							CSharedMethod.AddPlayerRoomInfo(ref CPacketWriter, userToken, userToken.tStatInfo.nTeamIndex, 0);
						}

						if (nValidUser >= 20)
						{
							if (!bLargeVar)
							{
								CPacketWriter.SetExtensionPacketCount(2);
								CPacketWriter.SetExtensionPacketCurCount(1);
								bLargeVar = true;
							}
							CServer.SendMessage(token, CPacketWriter);

							nValidUser = 0;
							
							CPacketWriter.Clear();
							CPacketWriter.SetExtensionPacketCount(2);
							CPacketWriter.SetExtensionPacketCurCount(2);
						}
					}

					if (nValidUser != 0)
					{
						CServer.SendMessage(token, CPacketWriter);
					}

					// if AI3 mode, send level info to player
					if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIMOD3)
					{
						var aiPacket = new CPacketWriter(0x0a, 0x08, 0x1d);
						aiPacket.WriteByte((byte) (pRoomInfo.m_nCurrentPlayerCount - 1)); // deduct one as we don't need info of ourself
						// if room mode changed to AI3, this will be the actual room player count

						for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
						{
							var userToken = pRoomInfo.m_gPlayers[i];
							if (userToken != null && userToken.tStatInfo.nUserID != token.tStatInfo.nUserID)
							{
								aiPacket.WriteLong(userToken.tStatInfo.nUserID);
								aiPacket.WriteByte(4); // SelectedCard?
								aiPacket.WriteByte(1); // iLevel?
								aiPacket.WriteBytes(0, 21); // Attributes
							}
						}

						CServer.SendMessage(token, aiPacket);
					}
					
					if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TD
					|| pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TM 
					|| pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_WAVE)
					{
						var superSoldierPacket = new CPacketWriter(0x0e, 0x04, 0x01);
						superSoldierPacket.WriteByte((byte) (pRoomInfo.m_nCurrentPlayerCount - 1)); // deduct one as we don't need info of ourself
						
						for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
						{
							var userToken = pRoomInfo.m_gPlayers[i];
							if (userToken != null && userToken.tStatInfo.nUserID != token.tStatInfo.nUserID)
							{
								superSoldierPacket.WriteLong(userToken.tStatInfo.nUserID);
								superSoldierPacket.WriteByte(20); // iLevel?
								superSoldierPacket.WriteByte(2); // SelectedCard
								superSoldierPacket.WriteBytes(0, 22);
							}
						}
						
						CServer.SendMessage(token, superSoldierPacket);
					}

					// gives the client all the current player's state
					// PROTO_USER_LOCATION_NOTI
					for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
					{
						var userToken = pRoomInfo.m_gPlayers[i];
						if (userToken != null && userToken.tStatInfo.nUserID != -1)
						{
							var statePacket = new CPacketWriter(0x0a, 0x01, 0x04);
							statePacket.WriteString(token.tStatInfo.szCallName, 13);
							statePacket.WriteByte(token.tStatInfo.nState);
							
							CServer.SendMessage(token, statePacket);
						}
					}
				}
			}
			catch (Exception ex)
			{
				CServerLog.GetLogger().error(ex);
			}
		}

		private void SendToAnother(CMMUserContext token, CRoom pRoomInfo)
		{
			try
			{
				// PROTO_CHANGE_USERLIST
				var newPacket = new CPacketWriter(0x01, 0x56, 0x00);
				newPacket.WriteInt((int) CHANGEUSERLIST.CHANGEUSERLIST_ADD);
				newPacket.WriteString("", 13);
				CSharedMethod.AddPlayerRoomInfo(ref newPacket, token, token.tStatInfo.nTeamIndex, 0);

				foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
				{
					var current = (CMMUserContext) userTokenBase;
					if (current.tStatInfo.nChannelID == token.tStatInfo.nChannelID && 
					    current.tStatInfo.nRoomID == token.tStatInfo.nRoomID &&
					    current.tStatInfo.nUserID != token.tStatInfo.nUserID)
					{
						CServer.SendMessage(current, newPacket);
					}
				}
				
				if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIMOD3)
				{
					var aiPacket_toOther = new CPacketWriter(0x0a, 0x08, 0x1e);
					aiPacket_toOther.WriteLong(token.tStatInfo.nUserID);
					aiPacket_toOther.WriteByte(4); // SelectedCard?
					aiPacket_toOther.WriteByte(1); // iLevel?
					aiPacket_toOther.WriteBytes(0, 21); // Attributes

					CRoomUtil.BroadcastToRoomPlayers(aiPacket_toOther, token);
				}
				
				if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TD
				    || pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TM 
				    || pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_WAVE)
				{
					var superSoldierPacket_toOther = new CPacketWriter(0x0e, 0x04, 0x02);
					superSoldierPacket_toOther.WriteLong(token.tStatInfo.nUserID);
					superSoldierPacket_toOther.WriteByte(20); // iLevel?

					CRoomUtil.BroadcastToRoomPlayers(superSoldierPacket_toOther, token);
				}
			}
			catch (Exception ex)
			{
				CServerLog.GetLogger().error(ex);
			}
		}

        #endregion
    }
}