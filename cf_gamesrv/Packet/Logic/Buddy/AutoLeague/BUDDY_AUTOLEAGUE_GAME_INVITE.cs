using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.AutoLeague
{
    [PacketImpl(0xbf, 0x02, 0xc2)]
    public class BUDDY_AUTOLEAGUE_GAME_INVITE : IPacketImplement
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
            var lInviteeUsn = pPackage.ReadLong();
            var dwLeagueIndex = pPackage.ReadUInt();
            var dwTeamIndex = pPackage.ReadUInt();
            
            SendResultPacket(token, lInviteeUsn, dwLeagueIndex, dwTeamIndex);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long lInviteeUsn, uint dwLeagueIndex, uint dwTeamIndex)
        {
            try
            {
                // PROTO_NEW_BUDDY_AUTOLEAGUE_GAME_INVITE_RESULT
                var tInviteRet = new BUDDY_PK.PROTO_NEW_BUDDY_AUTOLEAGUE_GAME_INVITE_RESULT();
                NativeUtil.strncpy(ref tInviteRet.aszInviterName, token.tStatInfo.szCallName, P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
                NativeUtil.strncpy(ref tInviteRet.aszInviteName, "[V]Alex", P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
                tInviteRet.lInviteeUsn = lInviteeUsn;
                tInviteRet.dwLeagueIndex = dwLeagueIndex;
                tInviteRet.dwTeamIndex = dwTeamIndex;
                
                var packet = new CPacketWriter(0xc0, 0x02, 0xc3);
                packet.CopyToUserDataArea(tInviteRet);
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