using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x17)]
    public class AL_JOINTEAMUSER_REQ : IPacketImplement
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
            var bInvite = pPackage.ReadInt();
            SendData(token, dwLeagueIndex, dwTeamIndex);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, uint dwLeagueIndex, uint dwTeamIndex)
        {
            try
            {
                var nNametagFlag = -1;
                var nNametagColor = -1;
                
                if (token.tStatInfo.m_nNameCardIndex2 > 0) // function5, always > 0
                {
                    nNametagFlag = 0;
                    nNametagColor = token.tStatInfo.m_nNameCardIndex2;
                }
                
                // PROTO_AUTOLEAGUE_JOINTEAMUSER_RES
                var tLeagueInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_JOINTEAMUSER_RES();
                tLeagueInfoRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tLeagueInfoRet.m_dwLeagueIndex = dwLeagueIndex;
                tLeagueInfoRet.m_dwTeamIndex = dwTeamIndex;
                tLeagueInfoRet.m_dwTeamStatus = 0;
                tLeagueInfoRet.m_TeamRoomUser.m_UserInfo.USN = token.tStatInfo.nUserID;
                tLeagueInfoRet.m_TeamRoomUser.m_UserInfo.wKey = 213;
                tLeagueInfoRet.m_TeamRoomUser.m_dwTeamUserIndex = 329381;
                tLeagueInfoRet.m_TeamRoomUser.m_bCurrentPosition = 1;
                tLeagueInfoRet.m_TeamRoomUser.m_bTeamMaster = 1;
                tLeagueInfoRet.m_TeamRoomUser.m_szCharacterName = token.tStatInfo.szCallName;
                
                NativeUtil.strncpy(ref tLeagueInfoRet.m_TeamRoomUser.m_tClanNameInfo.aszClanName, token.tStatInfo.szClanName, P_SZ.SF_MAX_CLAN_NAME_LENGTH);
                tLeagueInfoRet.m_TeamRoomUser.m_tClanNameInfo.tClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
                tLeagueInfoRet.m_TeamRoomUser.m_tClanNameInfo.tClanMarkInfo.wMarkBGLayer = token.tStatInfo.nClanBackground;
                tLeagueInfoRet.m_TeamRoomUser.m_tClanNameInfo.tClanMarkInfo.wMarkOutLineLayer = token.tStatInfo.nClanOutline;
                tLeagueInfoRet.m_TeamRoomUser.m_tClanNameInfo.tClanMarkInfo.wMarkSymbolLayer = token.tStatInfo.nClanSymbol;
                tLeagueInfoRet.m_TeamRoomUser.m_tClanNameInfo.tClanMarkInfo.wMarkEventLayer = 0;
                
                tLeagueInfoRet.m_TeamRoomUser.m_nLevel = token.tStatInfo.nLevel;
                tLeagueInfoRet.m_TeamRoomUser.m_nDummy = 0;
                tLeagueInfoRet.m_TeamRoomUser.m_nNameCardIndex1 = nNametagFlag;
                tLeagueInfoRet.m_TeamRoomUser.m_nNameCardIndex2 = nNametagColor;
                tLeagueInfoRet.m_TeamRoomUser.m_nMainBadgeKind = 1;
                tLeagueInfoRet.m_TeamRoomUser.m_nMainBadgeLevel = 9;
                tLeagueInfoRet.m_TeamRoomUser.m_nColorChattingIndex = (int)token.tStatInfo.m_eChattingColor;
                tLeagueInfoRet.m_TeamRoomUser.m_nColorCallNameIndex = (int)token.tStatInfo.m_eNameColor;

                tLeagueInfoRet.m_TeamRoomUser.m_dwVVIPItemCount = token.cInven.GetVVIPItemCount();
                tLeagueInfoRet.m_TeamRoomUser.m_arrVVIPItems = new VVIP_ITEM[32];
               /* for (var j = 0; j < 32; j++)
                {
                    if (token.tStatInfo.m_gVVIPItems.Count > j)
                    {
                        tLeagueInfoRet.m_TeamRoomUser.m_arrVVIPItems[j].m_nItemIndex = token.tStatInfo.m_gVVIPItems[j];
                        tLeagueInfoRet.m_TeamRoomUser.m_arrVVIPItems[j].m_nSpecialBuff = -1;
                    }
                    else
                    {
                        tLeagueInfoRet.m_TeamRoomUser.m_arrVVIPItems[j].m_nItemIndex = 0;
                    }
                }*/

                var packet = new CPacketWriter(0x0a, 0x11, 0x18);
                packet.CopyToUserDataArea(tLeagueInfoRet);
                CServer.SendMessage(token, packet);

                var tJoinUserTeamRoomCmd = new P_ATNM.PROTO_AUTOLEAGUE_JOINUSER_TEAMROOM_CMD();
                tJoinUserTeamRoomCmd.m_dwLeagueIndex = dwLeagueIndex;
                tJoinUserTeamRoomCmd.m_dwTeamIndex = dwTeamIndex;
                tJoinUserTeamRoomCmd.m_dwTeamStatus = 0;
                tJoinUserTeamRoomCmd.m_JoinedUSN = token.tStatInfo.nUserID;
                tJoinUserTeamRoomCmd.m_TeamRoomUser = tLeagueInfoRet.m_TeamRoomUser;
                
                // PROTO_AUTOLEAGUE_JOINUSER_TEAMROOM_CMD
                packet = new CPacketWriter(0x0a, 0x11, 0x2f);
                packet.CopyToUserDataArea(tJoinUserTeamRoomCmd);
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