using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x14)]
    public class CLANMGR_JOIN_CLAN : IPacketImplement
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
            var ClanKey = pPackage.ReadLong();
            var szIntro = pPackage.ReadString(41);
            
            var tJoinClanRet = new P_IGC.PROTO_CLANMGR_JOIN_CLAN_RESULT();
            tJoinClanRet.ClanKey = ClanKey;
            tJoinClanRet.nResult = P_IGC.JOIN_CLAN_RESULT.JOIN_CLAN_SUCCESS;
            
            SendData(token, tJoinClanRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_JOIN_CLAN_RESULT tJoinClanRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x15);
                packet.CopyToUserDataArea( tJoinClanRet );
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