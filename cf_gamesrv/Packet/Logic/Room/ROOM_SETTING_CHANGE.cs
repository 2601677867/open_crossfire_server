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
    [PacketImpl(0x01, 0x3e, 0x00)]
    public class ROOM_SETTING_CHANGE : IPacketImplement
    {
        #region Shared
        
        private enum ROOMSETTING
        {
            ROOMSETTING_SUCCESS,
            ROOMSETTING_FAIL,
            ROOMSETTING_UNKNOWNERROR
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
                SendResult(token, ROOMSETTING.ROOMSETTING_UNKNOWNERROR);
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
            
            var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            
            // ensure it's host doing
            if (pRoomInfo.m_pHost.tStatInfo.nUserID != token.tStatInfo.nUserID)
            {
                return;
            }
            
            pPackage.ReadInt();
            var nView = pPackage.ReadByte(); // 0 = 1st person, 1 = 3rd person bIsFreeCamera
            //
            var nMaxPlayerCount = pPackage.ReadShort(); // nRoomMaxUser
            var nObservers = pPackage.ReadShort(); // nRoomObserverMaxUser
            pPackage.ReadByte(); // 0x10
            var nMapIndex = pPackage.ReadShort(); // Map // nMapType
            var eMode = (ROUNDTYPE) pPackage.ReadInt();
            /*
             * 0: ALL
             * 1: Malee (Assassination, Bazooka Knife, Grenade Knife)
             * 2: Pistols
             * 3: Snipers
             * 4: Headshot
             * 5: Shotgun
             */
            var nMatchType = pPackage.ReadByte(); // Weapon Allowed (MatchType) eWeaponType
            var nRestriction = pPackage.ReadByte(); // 1 = No Flash/Smoke, 0 = No Restriction eItemDropType
            pPackage.ReadByte(); // eItemDropType / cn new
            
            pPackage.ReadByte(); // 0x01 (Current Player?)
            
            var nObjective = pPackage.ReadInt(); // Objective eWinCondition

            var nMatchGoal = pPackage.ReadInt(); // nWinGoal
            pPackage.ReadByte(); // bEliteMode
            var nAllowIntrusion = pPackage.ReadByte(); // 0 = No, 1 = Yes (Able to Join) bIsPlayingEnter
            pPackage.ReadShort(); // new?
            var fRespawnTime = pPackage.ReadFloat(); // Respawn Time fTimeToRespawn
            pPackage.ReadShort(); // wInitialTP
            pPackage.ReadByte(); // bFriendlyFire
            pPackage.ReadByte(); // cRound

            var sRoomName = pPackage.ReadString(27);
            var nBalance = pPackage.ReadByte(); // 0 = OFF, 1 = ON (For wave mode)
            var nTagOption = pPackage.ReadByte(); // 0 = OFF, 1 = ON
            pPackage.ReadByte(); // 0xFF
            /*
             * 0xFFFF: Not applicable
             * 1: Greenhorn
             * 2: Rookie
             * 3: Soldier
             * 4: Veteran
             * 5: Legend
             */
            
            var szHash = pPackage.ReadString(99, true);
            
            var nBotDifficulty = pPackage.ReadShort();
            /*
             * -2: Not applicable
             * -1: All
             * 0: Rifle
             * 1: Snipers
             * 2: Shotgun
             * 3: SMG
             * 4: Machine Gun
             * 5: Pistols
             * 6: Malee
             */
            var nBotWeapon = pPackage.ReadShort();
            pPackage.Skip(81); // ???
            var nC4InstallationOption = pPackage.ReadByte(); // 0 = Regular, 1 = C4 Wire
            var nExtensionPack = pPackage.ReadByte(); // 0 = Regular, 1 = Extension Pack
            var nAutoSwap = pPackage.ReadByte(); // 0 = OFF, 1 = ON
            var nTigMatch = pPackage.ReadByte();

            if (eMode == ROUNDTYPE.ROUNDTYPE_NANO4)
            {
                nRestriction = 0;
            }

            if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_LIGHT_TEAMMATCH ||
                pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING)
            {
                if (!(eMode == ROUNDTYPE.ROUNDTYPE_LIGHT_TEAMMATCH ||
                      eMode == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                      eMode == ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING))
                {
                    CServerLog.GetLogger().warn($"[ROOM_INFO_CHANGE] FAIL (Player is trying to switch other modes from SIM!!!) host = {token.tStatInfo.szCallName}");
                    SendResult(token, ROOMSETTING.ROOMSETTING_FAIL);
                    return;
                }
            }
            
            /*if (!CMapManager.CheckValidate(nMapIndex, eMode, nMatchType) ||
                 !CModeManager.CheckValidate(eMode, nMapIndex, 
                     nObjective, nMatchGoal, fRespawnTime, nAllowIntrusion, nView, nAutoSwap))
            {
                CServerLog.GetLogger().info($"[ROOM_INFO_CHANGE] FAIL host = {token.tStatInfo.szCallName}");
                SendResult(token, ROOMSETTING.ROOMSETTING_FAIL);
                return;
            }*/
            
            // check special setting
            if (nBotDifficulty != -1 && nBotDifficulty != 1 && nBotDifficulty != 2 && nBotDifficulty != 3
                && nBotDifficulty != 4 && nBotDifficulty != 5)
            {
                CServerLog.GetLogger().info($"[ROOM_INFO_CHANGE] nBotDifficulty {nBotDifficulty} FAIL host = {token.tStatInfo.szCallName}");
                SendResult(token, ROOMSETTING.ROOMSETTING_FAIL);
                return;
            }
            
            if ((eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH || eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH)
                && nMaxPlayerCount != 4 && nMaxPlayerCount != 5 && nMaxPlayerCount != 6
                && nMaxPlayerCount != 7 && nMaxPlayerCount != 8)
            {
                CServerLog.GetLogger().info($"[ROOM_INFO_CHANGE] SIM nMaxPlayerCount {nMaxPlayerCount} FAIL host = {token.tStatInfo.szCallName}");
                SendResult(token, ROOMSETTING.ROOMSETTING_FAIL);
                return;
            }
            
            if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX
                && nMaxPlayerCount != 4 && nMaxPlayerCount != 6 && nMaxPlayerCount != 8)
            {
                CServerLog.GetLogger().info($"[ROOM_INFO_CHANGE] SIM_MIXED nMaxPlayerCount {nMaxPlayerCount} FAIL host = {token.tStatInfo.szCallName}");
                SendResult(token, ROOMSETTING.ROOMSETTING_FAIL);
                return;
            }
            
            if (eMode == ROUNDTYPE.ROUNDTYPE_LIGHT_TEAMMATCH ||
                eMode == ROUNDTYPE.ROUNDTYPE_TEAMMATCH ||
                eMode == ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING)
            {
                if (nAutoSwap != 0 && nAutoSwap != 1) // check auto swap
                {
                    CServerLog.GetLogger().info($"[ROOM_INFO_CHANGE] nAutoSwap {nAutoSwap} FAIL host = {token.tStatInfo.szCallName}");
                    return;
                }
            }
            else // not specific teammatch, no auto swap
            {
                nAutoSwap = 0;
            }

            //nMatchGoal = 1;
            if (pRoomInfo.m_eRoundType != eMode) // mode has changed, check new
            {
                var bSimMode = false;
                if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH)
                {
                    bSimMode = true;
                    lock (pRoomInfo.m_gPlayers)
                    {
                        for (short i = 0; i < 16; i++) // remove all bots first
                        {
                            if (pRoomInfo.m_gPlayers[i] == null) continue;
                            
                            if (pRoomInfo.m_gPlayers[i].tStatInfo.nUserID == -1)
                            {
                                pRoomInfo.m_gPlayers[i] = null;
                            }
                        }

                        var nBotTeamIndex = 1;
                        if (token.tStatInfo.nTeamIndex == 1) nBotTeamIndex = 0;
                        
                        for (short i = 0; i < 4; i++)
                        {
                            var pBotToken = new CMMUserContext {tStatInfo = {nUserID = -1}};

                            pRoomInfo.m_gPlayers[nBotTeamIndex * 8 + i] = pBotToken;
                            //pRoomInfo.m_nCurrentPlayerCount++;
                            pRoomInfo.m_nBotCount++;
                        }
                    }
                }
                else if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH)
                {
                    bSimMode = true;
                    lock (pRoomInfo.m_gPlayers)
                    {
                        for (short i = 0; i < 16; i++) // remove all bots first
                        {
                            if (pRoomInfo.m_gPlayers[i] == null) continue;
                            
                            if (pRoomInfo.m_gPlayers[i].tStatInfo.nUserID == -1)
                            {
                                pRoomInfo.m_gPlayers[i] = null;
                            }
                        }
                        
                        var nBotTeamIndex = 1;
                        if (token.tStatInfo.nTeamIndex == 1) nBotTeamIndex = 0;
                        
                        for (short i = 0; i < 5; i++)
                        {
                            var pBotToken = new CMMUserContext {tStatInfo = {nUserID = -1}};

                            pRoomInfo.m_gPlayers[nBotTeamIndex * 8 + i] = pBotToken;
                            //pRoomInfo.m_nCurrentPlayerCount++;
                            pRoomInfo.m_nBotCount++;
                        }
                    }
                }
                else if (eMode == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX)
                {
                    bSimMode = true;

                    lock (pRoomInfo.m_gPlayers)
                    {
                        for (short i = 0; i < 16; i++) // remove all bots first
                        {
                            if (pRoomInfo.m_gPlayers[i] == null) continue;
                            
                            if (pRoomInfo.m_gPlayers[i].tStatInfo.nUserID == -1)
                            {
                                pRoomInfo.m_gPlayers[i] = null;
                            }
                        }
                        
                        for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
                        {
                            var nTeamIndex = (byte) (i / 8);
                            var nSlotIndex = (byte) (i >= 8 ? i - 8 : i);

                            if (!(nSlotIndex >= 4)) continue;

                            var pBotToken = new CMMUserContext {tStatInfo = {nUserID = -1}};

                            pRoomInfo.m_gPlayers[nTeamIndex * 8 + nSlotIndex] = pBotToken;
                            //pRoomInfo.m_nCurrentPlayerCount++;
                            pRoomInfo.m_nBotCount++;
                        }
                    }
                }
                else if (eMode == ROUNDTYPE.ROUNDTYPE_AIMOD3)
                {
                    lock (pRoomInfo.m_gPlayers)
                    {
                        var aiPacket = new CPacketWriter(0x0a, 0x08, 0x1d);
                        aiPacket.WriteByte((byte) pRoomInfo.m_nCurrentPlayerCount);
                        // if room mode changed to AI3, this will be the actual room player count

                        for (var i = 0; i < pRoomInfo.m_nRoomMaxPlayer; i++)
                        {
                            var userToken = pRoomInfo.m_gPlayers[i];
                            if (userToken != null)
                            {
                                aiPacket.WriteLong(userToken.tStatInfo.nUserID);
                                aiPacket.WriteByte(4); // SelectedCard?
                                aiPacket.WriteByte(1); // iLevel?
                                aiPacket.WriteBytes(0, 21); // Attributes
                            }
                        }

                        CRoomUtil.BroadcastToRoomPlayers(aiPacket, token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
                    }
                }

                if (bSimMode)
                {
                    // send to same room player
                    var packet = new CPacketWriter(0x01, 0x70, 0x00);
                    packet.WriteInt(0); // result
                    
                    lock (pRoomInfo.m_gPlayers)
                    {
                        for (var i = 0; i < 16; i++)
                        {
                            var nTeamIndex = (byte)(i / 8);
                            var userToken = pRoomInfo.m_gPlayers[i];
                            if (userToken == null)
                            {
                                CSharedMethod.AddEmptyPlayerRoomInfo(ref packet);
                            }
                            else if (pRoomInfo.m_pHost.tStatInfo.nUserID == userToken.tStatInfo.nUserID)
                            {
                                CSharedMethod.AddPlayerRoomInfo(ref packet, userToken, nTeamIndex, 1);
                            }
                            else if (userToken.tStatInfo.nUserID == -1)
                            {
                                CSharedMethod.AddBotRoomInfo(ref packet, nTeamIndex);
                            }
                            else
                            {
                                CSharedMethod.AddPlayerRoomInfo(ref packet, userToken, nTeamIndex, 0);
                            }
                        }
                    }
                    
                    CServer.SendMessage(token, packet);
                }
            }
            
            pRoomInfo.m_eRoundType = eMode;
            pRoomInfo.m_nWeaponType = nMatchType;
            pRoomInfo.m_nRestriction = nRestriction;
            pRoomInfo.m_nObjective = nObjective;
            pRoomInfo.m_nMatchGoal = nMatchGoal;
            pRoomInfo.m_nAllowIntrusion = nAllowIntrusion;
            pRoomInfo.m_fRespawnTime = fRespawnTime;
            pRoomInfo.m_nMaxPlayerCount = nMaxPlayerCount;
            pRoomInfo.m_nObservers = nObservers;
            pRoomInfo.m_nView = nView;
            pRoomInfo.m_nMapIndex = nMapIndex;
            pRoomInfo.m_sRoomName = sRoomName;
            pRoomInfo.m_nBotDifficulty = nBotDifficulty;
            pRoomInfo.m_nC4InstallationOption = nC4InstallationOption;
            pRoomInfo.m_nExtensionPack = nExtensionPack;
            pRoomInfo.m_nAutoSwap = nAutoSwap;
            pRoomInfo.m_nBalance = nBalance;
            pRoomInfo.m_nTagOption = nTagOption;
            pRoomInfo.m_nBotWeapon = nBotWeapon;
            
            CServerLog.GetLogger().info("[ROOM_INFO_CHANGE] changed! host = {0}," +
                                        " sRoomName '{16}', eMode {1}, nMatchType {2}, nRestriction {3}, nObjective {4}," +
                                        " nMatchGoal {5}, nAllowIntrusion {6}, fRespawnTime {7}," +
                                        " nMaxPlayerCount {8}, nObservers {9}, nView {10}, nMapIndex {11}," +
                                        " nBotDifficulty {12}," +
                                        " nC4InstallationOption {13}, nExtensionPack {14}, nAutoSwap {15}," +
                                        " nBalance {17}, nTagOption {18}, nBotWeapon {19}",
                token.tStatInfo.nUserID, eMode, nMatchType, nRestriction, nObjective,
                nMatchGoal, nAllowIntrusion, fRespawnTime, nMaxPlayerCount, nObservers, nView,
                nMapIndex, nBotDifficulty,
                nC4InstallationOption, nExtensionPack, nAutoSwap, sRoomName, nBalance, nTagOption, nBotWeapon);

            //CRoomManager.SetRoomInfo(token.iPlayer.nChannelID, token.iPlayer.nRoomID, pRoomInfo);
            //CChannelUtil.NotifyRoomInfoChange(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, token.tStatInfo.lUSN);
            CRoomUtil.NotifyRoomInfoChange(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, token.tStatInfo.nUserID, pPackage.GetData());
            
            SendResult(token, ROOMSETTING.ROOMSETTING_SUCCESS);
        }
        
        #endregion

        #region Send Result

        private void SendResult(CMMUserContext token, ROOMSETTING eResult)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x3f, 0x00);
                packet.WriteInt((int) eResult); // error 1,2,4
                packet.WriteInt(0); ;// m_dwTeamEffectCount
                packet.WriteBytes(0, 451);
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