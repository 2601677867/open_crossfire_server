//#define USE_LOCAL_ROOM_INFO

using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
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
    [PacketImpl(0x01, 0x34, 0x00)]
    public class MM_ROOMCREATE : IPacketImplement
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
            if (!COperationGap.CheckGap(token.nClientKey, COperationGap.EOpCode.ROOM_CREATE, 1))
            {
                return;
            }
            
            if (token.tStatInfo.nRoomID != -1)
            {
                return;
            }
            
            var szPassword = pPackage.ReadString(20); // szRoomPW
            var bPassword = pPackage.ReadByte() == 0; // 0 = password, 1 = no / IsOpen
            var nView = pPackage.ReadByte(); // 0 = 1st person, 1 = 3rd person / bIsFreeCamera
            var nMaxPlayerCount = pPackage.ReadShort(); // nRoomMaxUser
            var nRoomMaxPlayer = pPackage.ReadByte(); // 16 
            var nObservers = pPackage.ReadShort(); // nRoomObserverMaxUser
            var nMapIndex = pPackage.ReadShort(); // Map
            var eMode = (ROUNDTYPE) pPackage.ReadInt(); // eGameRule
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
            pPackage.ReadByte(); // bFriendlyFire
            var nAllowIntrusion = pPackage.ReadByte(); // 0 = No, 1 = Yes (Able to Join)  bIsPlayingEnter
            
            var sRoomName = pPackage.ReadString(27);

            var fRespawnTime = pPackage.ReadFloat(); // Respawn Time
            pPackage.ReadByte(); // m_bLeagueGame
            pPackage.ReadInt(); // m_dwLeagueIndex
            pPackage.ReadInt(); // m_dwTeamIndex
            pPackage.ReadInt(); // m_nLeagueRoomID

            //var nBalance = p.ReadByte(); // 0 = OFF, 1 = ON (For wave mode)
            //var nTagOption = p.ReadByte(); // 0 = OFF, 1 = ON
            pPackage.ReadShort(); // 0x01
            pPackage.ReadByte(); // 0xFF
            var szHash = pPackage.ReadString(99, true);
            /*
             * 1: Greenhorn
             * 2: Rookie
             * 3: Soldier
             * 4: Veteran
             * 5: Legend
             * 0xFFFF: Unavailable
             */
            var nBotDifficulty = pPackage.ReadShort();

            var nC4InstallationOption = pPackage.ReadByte(); // 0 = Regular, 1 = C4 Wire
            var nExtensionPack = pPackage.ReadByte(); // 0 = Regular, 1 = Extension Pack
            var nAutoSwap = pPackage.ReadByte(); // 0 = OFF, 1 = ON, 4 = Not Available
            var nTagMatch = pPackage.ReadByte();

            if (eMode == ROUNDTYPE.ROUNDTYPE_NANO4)
            {
                nRestriction = 0;
            }

            var pToupleResult = CRoomManager.CreateRoom(token, eMode, nMatchType, nRestriction, nObjective,
                nMatchGoal, nAllowIntrusion, fRespawnTime, nRoomMaxPlayer, nMaxPlayerCount, nObservers, nView,
                nMapIndex, bPassword, szPassword, sRoomName, nBotDifficulty,
                nC4InstallationOption, nExtensionPack, nAutoSwap);

            // test for mode types
            /*for (var nn = 55; nn < 79; nn++)
            {
                CRoomManager.CreateRoom(token, (ROUNDTYPE) nn, nMatchType, nRestriction, nObjective,
                    nMatchGoal, nAllowIntrusion, fRespawnTime, nRoomMaxPlayer, nMaxPlayerCount, nObservers, nView,
                    (short) nMapIndex, bPassword, sPassword, sRoomName, nBotDifficulty,
                    nC4InstallationOption, nExtensionPack, nAutoSwap);
            }*/

            if (pToupleResult.eResult == 0)
            {
                //token.iPlayer.nTeamIndex = 0;
                //token.iPlayer.nSlotIndex = 0;
                
                CServerLog.GetLogger().info("[ROOM_CREATE] Success! host = {0}," +
                                         "\n (sRoomName '{15}', eMode {1}, nMatchType {2}, nRestriction {3}, nObjective {4}," +
                                         "\n nMatchGoal {5}, nAllowIntrusion {6}, fRespawnTime {7:N1}, nRoomMaxPlayer {8}," +
                                         "\n nMaxPlayerCount {9}, nObservers {10}, nView {11}, nMapIndex {12}," +
                                         "\n bPassword {13}, sPassword '{14}', nBotDifficulty {16}," +
                                         "\n nC4InstallationOption {17}, nExtensionPack {18}, nAutoSwap {19})",
                    token.tStatInfo.nUserID, eMode, nMatchType, nRestriction, nObjective,
                    nMatchGoal, nAllowIntrusion, fRespawnTime, nRoomMaxPlayer, nMaxPlayerCount, nObservers, nView,
                    nMapIndex, bPassword, szPassword, sRoomName, nBotDifficulty,
                    nC4InstallationOption, nExtensionPack, nAutoSwap);
                CServerLog.GetLogger().etcinfo(
                    $"<<<iUserInChannelLobby>> PROTOCOL_MM_ROOMCREATE : " +
                    $"{pToupleResult.nRoomID} CHANNEL : {token.tStatInfo.nChannelID} ROOM " +
                    $"======================== {token.tStatInfo.szCallName}");
                
                CBuddyUtil.OnLocalUserLocationChanged(token);
                SendHostInfo(token, pToupleResult.nRoomID, nMapIndex);
                return;
            }

            if (pToupleResult.eResult < 0)
            {
                CServerLog.GetLogger().info("[ROOM_CREATE] Failed!!! host = {0}, unknown error {1}",
                    token.tStatInfo.nUserID, pToupleResult);

                return;
            }
            else if (pToupleResult.eResult == 1)
            {
                CServerLog.GetLogger().info("[ROOM_CREATE] Failed!!! host = {0}, there is no enough free room to create!",
                    token.tStatInfo.nUserID);

                return;
            }
            else if (pToupleResult.eResult == 2)
            {
                CServerLog.GetLogger().info("[ROOM_CREATE] Failed!!! host = {0}, validation check fail",
                    token.tStatInfo.nUserID);

                return;
            }
            
            SendHostInfo(token);
        }
        
        #endregion

        #region Send Result
        
        private enum ROOMCREATE_RESULT
        {
            ROOMCREATE_SUCCESS = -100,
            ROOMCREATE_ROOMFULL,
            ROOMCREATE_SERVERFULL,
            ROOMCREATE_ROOMINFO_FAIL,
            ROOMCREATE_AUTOLEAGUE_ERROR,
            ROOMCREATE_UNKNOWNERROR
        }

        private void SendHostInfo(CMMUserContext cContext, short nRoomNumber = -1, short nMapID = -1)
        {
            try
            {
                var cRoomInfo = CRoomManager.GetRoomInfo(cContext.tStatInfo.nChannelID, nRoomNumber);
               
                var dwVVIPItemCount = CVVIPItem.CopyToStruct(
                    cContext.cInven.GetVVIPItemList(), ref cRoomInfo.m_aUserVVIPItems[0]);
                cRoomInfo.m_dwVVIPUserCount = (uint) (dwVVIPItemCount > 0 ? 1 : 0);

                var tProto = new MM_PK.PROTO_MM_ROOMCREATE_RESULT();
                tProto.eResult = Network.ProtocolStruct.ROOMCREATE_RESULT.ROOMCREATE_SUCCESS;
                tProto.nID = nRoomNumber;
                
                tProto.arrVVIPItemInfoIndex = new VVIP_ITEM[P_SZ.MAX_VVIP_ITEM_NUM];
                tProto.m_dwTeamEffectCount = dwVVIPItemCount;
                tProto.m_dwVVIPUserCount = dwVVIPItemCount > 0 ? (uint) 1 : 0;
                tProto.dwVVIPItemCount = dwVVIPItemCount;

                tProto.nMapType = nMapID;
                tProto.eGameRule = cRoomInfo.m_eRoundType;
                tProto.newDummy = 1;
                
                var CPacketWriter = new CPacketWriter(0x01, 0x35, 0x00);
                CPacketWriter.CopyToUserDataArea(tProto);
                CServer.SendMessage(cContext, CPacketWriter);

                // PROTO_MM_ROOMCREATE_RESULT
                CPacketWriter = new CPacketWriter(0x01, 0x35, 0x00);
                CPacketWriter.WriteInt((int) ROOMCREATE_RESULT.ROOMCREATE_SUCCESS); // -100
                CPacketWriter.WriteShort(nRoomNumber); // Room Num, 0 = 1, 1 = 2
                
                // 514 bytes in total

                CPacketWriter.WriteUInt(dwVVIPItemCount); // m_dwTeamEffectCount
                CPacketWriter.WriteUInt(cRoomInfo.m_dwVVIPUserCount); // m_dwVVIPUserCount    
                CPacketWriter.WriteUInt(dwVVIPItemCount); // dwVVIPItemCount
                CPacketWriter.WriteInt(0);
                
                //CPacketWriter.CopyToUserDataArea(aItems);
                
                for (var j = 0; j < 32; j++)
                {
                    if (dwVVIPItemCount > j)
                    {
                        CPacketWriter.WriteInt(cRoomInfo.m_aUserVVIPItems[0][j].m_nItemIndex); // VVIP Item Index // 3561
                        CPacketWriter.WriteByte(1); // levels, max = 10, nonavailble weapon = 1
                        CPacketWriter.WriteByte(1);
                        CPacketWriter.WriteByte(1);
                        CPacketWriter.WriteByte(0);
                        // 34, 35: add refresh mission chance %d times
                        // 33: add 1 ammo each
                        // 32: 0.5 secs
                        // 31: 1 secs
                        CPacketWriter.WriteShort(0); // special buff, 32, normally -1
                        CPacketWriter.WriteShort(0);
                    }
                    else
                    {
                        CPacketWriter.WriteInt(0);
                        CPacketWriter.WriteBytes(0, 8);
                    }
                }

                CPacketWriter.WriteInt((int) P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS); 
                // eLeagueResult
                CPacketWriter.WriteInt(0); // m_bLeagueGameRoom
                CPacketWriter.WriteString("", 33); // m_szFirstTeamName
                CPacketWriter.WriteString("", 33); // m_szSecondTeamName
                
                CPacketWriter.WriteInt((int) P_ATNM.MatchType.MATCH_32_TYPE); // P_ATNM.MatchType m_eMatchType
                CPacketWriter.CopyToUserDataArea( new SYSTEMTIME() );; // m_tCurrentTime;
                CPacketWriter.CopyToUserDataArea( new SYSTEMTIME() ); // m_tStartingTime;
                
                CPacketWriter.WriteInt(0);
                
                // End

                CPacketWriter.WriteShort(nMapID); // map 0x78
                CPacketWriter.WriteShort(1); // CN NEW
                CPacketWriter.WriteInt((int) cRoomInfo.m_eRoundType);
                CPacketWriter.WriteBytes(0, 34); // cn new
                
                //CServer.SendMessage(cContext, CPacketWriter);

                /*
                0000   f1 cc 00 01 52 00 00 00 00 00 00 00 01 01 02 00  ....R...........
                0010   00 00 00 01 01 00 00 01 00 00 00 64 00 00 00 00  ...........d....
                0020   00 78 00 01 00 10 00 00 00 00 01 00 00 00 00 00  .x..............
                0030   00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00  ................
                0040   00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00  ................
                0050   5b 55 49 5d 44 61 6e 69 65 6c 00 00 00 02 00 00  [UI]Daniel......
                0060   00 01 00 00 00 00 00 4a 6f 67 6f 20 6c 69 6d 70  .......Jogo limp
                0070   6f 2c 20 73 65 6d 70 72 65 21 00 00 00 00 00 00  o, sempre!......
                0080   00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00  ................
                0090   00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00  ................
                00a0   00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00  ................
                00b0   00 00 00 00 00 00 00 01 00 00 00 00 00 00 00 00  ................
                00c0   00 00 00 00 00 00 00 00 00 00 01 00 ff ff 31 00  ..............1.
                00d0   00 00 f2                                         ...
                 */
                CPacketWriter = new CPacketWriter(0x01, 0x52, 0x00);
                CPacketWriter.WriteInt((int) CHANNELROOM.CHANNELROOM_ADD);
                var roomInfo = CRoomManager.GetRoomInfo(cContext.tStatInfo.nChannelID, nRoomNumber);
                CSharedMethod.AddRoomInfo(ref CPacketWriter, roomInfo, nRoomNumber);

                foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                {
                    var t = (CMMUserContext) userTokenBase;
                    if (t.tStatInfo.nChannelID == cContext.tStatInfo.nChannelID && 
                        t.tStatInfo.nUserID != cContext.tStatInfo.nUserID)
                        CServer.SendMessage(t, CPacketWriter);
                }

                // LEAVE CHANNEL
                CPacketWriter = new CPacketWriter(0x01, 0x51, 0x00);
                CPacketWriter.WriteInt(1);
                CSharedMethod.AddPlayerInfo(ref CPacketWriter, cContext);

                foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                {
                    var t = (CMMUserContext) userTokenBase;
                    if (t.tStatInfo.nChannelID == cContext.tStatInfo.nChannelID && 
                        t.tStatInfo.nUserID != cContext.tStatInfo.nUserID)
                        CServer.SendMessage(t, CPacketWriter);
                }

                lock (CSharedVariable.Channels[cContext.tStatInfo.nChannelID].Players)
                {
                    CSharedVariable.Channels[cContext.tStatInfo.nChannelID].Players.Remove(cContext);
                }
                
                // User Properties [NEW]
                
                CPacketWriter = new CPacketWriter(0x0a, 0x40, 0x0d);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(1); // a2
                CPacketWriter.WriteByte(0); // a2 + 1
                CPacketWriter.WriteByte(0); // a2 + 2
                CPacketWriter.WriteShort(0); // a2 + 3, Flag  *(signed __int16 *)((char *)a1 + 5)
                CPacketWriter.WriteByte(0); // a2 + 5
                CPacketWriter.WriteByte(0); // a2 + 6
                CPacketWriter.WriteInt(cContext.tStatInfo.nLevel); // a2 + 7 -> Level
                CPacketWriter.WriteShort(0); // a2 + 11
                CPacketWriter.WriteInt(0); // a2 + 13
                CPacketWriter.WriteInt(0); // a2 + 17
                CPacketWriter.WriteInt(1); // a2 + 21
                CPacketWriter.WriteInt(0); // + 25
                CPacketWriter.WriteInt(2); // + 29
                CPacketWriter.WriteLong(cContext.tStatInfo.nUserID); // USN
                CPacketWriter.WriteString(cContext.tStatInfo.szClanName, 34); // szClanName + 41
                CPacketWriter.WriteString(cContext.tStatInfo.szCallName, 13); // + 75
                CPacketWriter.WriteInt(cContext.tStatInfo.m_nNameCardIndex1); // + 88 nametag
                CPacketWriter.WriteInt(cContext.tStatInfo.m_nNameCardIndex2); // + 92
                CPacketWriter.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeKind); // + 96 BadgeType
                CPacketWriter.WriteInt(cContext.tStatInfo.tBadgeInfo.stMainBadgeInfo.nMainBadgeLevel); // + 100 BadgeLev
                CPacketWriter.WriteBool(cContext.tStatInfo.bSpecialUser); // + 104  IsVIP
                CPacketWriter.WriteByte(cContext.tStatInfo.byVIPLevel); // + 105  VIPLevel
                CPacketWriter.WriteShort(0); // + 106
                CPacketWriter.WriteBool(cContext.tStatInfo.bGreenCommunityUser); // + 108 GreenCommunity
                CPacketWriter.WriteByte((byte)cContext.tStatInfo.m_eChattingColor); // + 109 Not FOUND <---- ChattingColor
                CPacketWriter.WriteByte((byte)cContext.tStatInfo.m_eNameColor); // + 110 <---- nameColor
                
                CPacketWriter.WriteUInt(dwVVIPItemCount); // + 111 VVIPWeaponCount
                // + 115 VVIPWeaponDatas
                for (var i = 0; i < 32; i++)
                {
                    if (dwVVIPItemCount > i)
                    {
                        CPacketWriter.WriteInt(roomInfo.m_aUserVVIPItems[0][i].m_nItemIndex); // VVIP Item Index // 3561
                        CPacketWriter.WriteByte(1); // levels, max = 10, nonavailble weapon = 1
                        CPacketWriter.WriteByte(1);
                        CPacketWriter.WriteByte(1);
                        CPacketWriter.WriteByte(0);
                        // 34, 35: add refresh mission chance %d times
                        // 33: add 1 ammo each
                        // 32: 0.5 secs
                        // 31: 1 secs
                        CPacketWriter.WriteShort(0); // special buff, 32, normally -1
                        CPacketWriter.WriteShort(0);
                    }
                    else
                    {
                        CPacketWriter.WriteInt(0);
                        CPacketWriter.WriteBytes(0, 8);
                    }
                }
                //CPacketWriter.WriteUInt(dwVVIPItemCount);
                //CPacketWriter.CopyToUserDataArea(roomInfo.m_aUserVVIPItems[0]);
                
                CPacketWriter.WriteInt(-1); // + 499 nAchieveCallNameEffectValue ?
                CPacketWriter.WriteInt(-1); // + 503
                
                CPacketWriter.WriteInt((int)cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_category);
                CPacketWriter.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nIndex);
                CPacketWriter.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nSubIndex);
                
                CPacketWriter.WriteByte(0); // + 519
                CPacketWriter.WriteInt(cContext.cInven.GetMainCharacter().GetIndex()); // + 520
                CPacketWriter.WriteByte(0); // + 524 RankedLev1 36 max
                CPacketWriter.WriteByte(0); // + 525 RankedLev2
                CPacketWriter.WriteByte(0); // + 526 bDisplay1
                CPacketWriter.WriteByte(0); // + 527 bDisplay2
                CPacketWriter.WriteInt(0); // + 528 NOT FOUND
                CPacketWriter.WriteInt(-1); // + 532
                CPacketWriter.WriteInt(0); // + 536
                CPacketWriter.WriteInt(0); // + 540
                CPacketWriter.WriteInt(0); // + 544
                CPacketWriter.WriteByte(1); // + 548
                
                CPacketWriter.WriteInt(-1); // + 549
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteByte(1);
                
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(0);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteInt(0); // + 645
                CPacketWriter.WriteByte(0); // + 646
                CPacketWriter.WriteByte(0); // + 647
                CPacketWriter.WriteInt(0); // + 648
                CPacketWriter.WriteInt(0); // + 652
                CPacketWriter.WriteShort(0);
                CPacketWriter.WriteByte(0); // + 658
                
                //var pCharacter = CCharacterManager.GetDefaultCharacterInstance(cContext.tStatInfo.lUSN);
                //var pBagItems = CStorageManager.UserBagItemInfos[cContext.tStatInfo.lUSN];
                
                var cMainWeaponItem = cContext.cInven.GetMainSack().GetWeaponItem(WEAPON_CATEGORY.WC_MAIN, 0);
                
                // Character Info
                CPacketWriter.WriteString(cContext.cInven.GetMainCharacter().GetItemCode(), 6); // + 659
                CPacketWriter.WriteInt(cMainWeaponItem != null ? cMainWeaponItem.GetIndex() : -1); // + 665
                CPacketWriter.WriteInt(0); // + 669
                CPacketWriter.WriteInt(cContext.tStatInfo.nKill); // + 673 Kill
                CPacketWriter.WriteInt(cContext.tStatInfo.nDeath); // + 677 Death
                CPacketWriter.WriteByte(5); // + 681
                CPacketWriter.WriteInt(0); // + 682 NOT FOUND
                CPacketWriter.WriteInt(0); // + 686 NOT FOUND
                CPacketWriter.WriteInt(0); // + 690 NOT FOUND
                CPacketWriter.WriteBytes(2, 3); // + 694
                
                CPacketWriter.WriteShort(0); // + 697
                CPacketWriter.WriteByte(0); // + 699

                CServer.SendMessage(cContext, CPacketWriter);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}