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
    [PacketImpl(0x0a, 0x11, 0x20)]
    public class AL_JOINTEAMROOMUSER_REQ : IPacketImplement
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
            var szPassword = pPackage.ReadString(5);
            var bInvited = pPackage.ReadInt();
            SendData(token, dwLeagueIndex, dwTeamIndex, szPassword);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, uint dwLeagueIndex, uint dwTeamIndex, string szPassword)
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
                
                // PROTO_AUTOLEAGUE_JOINTEAMROOMUSER_RES
                var tJoinTeamRoomUserRet = new P_ATNM.PROTO_AUTOLEAGUE_JOINTEAMROOMUSER_RES();
                tJoinTeamRoomUserRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tJoinTeamRoomUserRet.m_dwLeagueIndex = dwLeagueIndex;
                tJoinTeamRoomUserRet.m_dwTeamIndex = dwTeamIndex;
                tJoinTeamRoomUserRet.m_dwTeamRoomUserCount = 1;
                tJoinTeamRoomUserRet.m_eLeagueStatus = P_ATNM.LeagueStatus.RECRUIT_LEAGUE_STATUS;
                
                tJoinTeamRoomUserRet.m_stTeamInfo.m_dwLeagueIndex = dwLeagueIndex;
                tJoinTeamRoomUserRet.m_stTeamInfo.m_dwTeamIndex = dwTeamIndex;
                tJoinTeamRoomUserRet.m_stTeamInfo.m_TeamMasterUsn = 0;
                tJoinTeamRoomUserRet.m_stTeamInfo.m_szTeamName = "GameMaster Team";
                tJoinTeamRoomUserRet.m_szLeaguePW = szPassword;
                tJoinTeamRoomUserRet.m_stTeamInfo.m_dwStatus = 0;
                tJoinTeamRoomUserRet.m_stTeamInfo.m_dwRecord = 0;
                tJoinTeamRoomUserRet.m_stTeamInfo.m_dwTeamUserCount = 1;
                tJoinTeamRoomUserRet.m_stTeamInfo.m_dwWaitingNo = 0;
                
                tJoinTeamRoomUserRet.m_arrTeamRoomUser = new Team_Room_User[5];
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_UserInfo.USN = token.tStatInfo.nUserID;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_UserInfo.wKey = 213;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_dwTeamUserIndex = 329381;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_bCurrentPosition = 1;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_bTeamMaster = 1;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_szCharacterName = token.tStatInfo.szCallName;
                
                NativeUtil.strncpy(ref tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_tClanNameInfo.aszClanName, token.tStatInfo.szClanName, P_SZ.SF_MAX_CLAN_NAME_LENGTH);
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_tClanNameInfo.tClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_tClanNameInfo.tClanMarkInfo.wMarkBGLayer = token.tStatInfo.nClanBackground;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_tClanNameInfo.tClanMarkInfo.wMarkOutLineLayer = token.tStatInfo.nClanOutline;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_tClanNameInfo.tClanMarkInfo.wMarkSymbolLayer = token.tStatInfo.nClanSymbol;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_tClanNameInfo.tClanMarkInfo.wMarkEventLayer = 0;
                
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nLevel = token.tStatInfo.nLevel;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nDummy = 0;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nNameCardIndex1 = nNametagFlag;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nNameCardIndex2 = nNametagColor;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nMainBadgeKind = 1;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nMainBadgeLevel = 9;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nColorChattingIndex = (int)token.tStatInfo.m_eChattingColor;
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_nColorCallNameIndex = (int)token.tStatInfo.m_eNameColor;

                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_dwVVIPItemCount = token.cInven.GetVVIPItemCount();
                tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_arrVVIPItems = new VVIP_ITEM[32];
                /*for (var j = 0; j < 32; j++)
                {
                    if (token.tStatInfo.m_gVVIPItems.Count > j)
                    {
                        tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_arrVVIPItems[j].m_nItemIndex = token.tStatInfo.m_gVVIPItems[j];
                        tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_arrVVIPItems[j].m_nSpecialBuff = -1;
                    }
                    else
                    {
                        tJoinTeamRoomUserRet.m_arrTeamRoomUser[0].m_arrVVIPItems[j].m_nItemIndex = 0;
                    }
                }*/
                
                tJoinTeamRoomUserRet.m_szLeaguePW = szPassword;
                tJoinTeamRoomUserRet.m_tGameStartTime = new SYSTEMTIME()
                {
                    wYear = (ushort) DateTime.Now.Year,
                    wMonth = (ushort) (DateTime.Now.Month + 1),
                    wDayOfWeek = (ushort) DateTime.Now.DayOfWeek,
                    wDay = (ushort) DateTime.Now.Day,
                    wHour = (ushort) DateTime.Now.Hour,
                    wMinute = (ushort) DateTime.Now.Minute,
                    wSecond = (ushort) DateTime.Now.Second,
                    wMilliseconds = (ushort) DateTime.Now.Millisecond
                };
                tJoinTeamRoomUserRet.m_tCurrentTime = new SYSTEMTIME()
                {
                    wYear = (ushort) DateTime.Now.Year,
                    wMonth = (ushort) DateTime.Now.Month,
                    wDayOfWeek = (ushort) DateTime.Now.DayOfWeek,
                    wDay = (ushort) DateTime.Now.Day,
                    wHour = (ushort) DateTime.Now.Hour,
                    wMinute = (ushort) DateTime.Now.Minute,
                    wSecond = (ushort) DateTime.Now.Second,
                    wMilliseconds = (ushort) DateTime.Now.Millisecond
                };

                var packet = new CPacketWriter(0x0a, 0x11, 0x21);
                packet.CopyToUserDataArea(tJoinTeamRoomUserRet);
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