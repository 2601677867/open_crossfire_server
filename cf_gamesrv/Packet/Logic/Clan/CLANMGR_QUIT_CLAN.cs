using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x1E)]
    public class CLANMGR_QUIT_CLAN : IPacketImplement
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
            var tQuitClanRet = new P_IGC.PROTO_CLANMGR_QUIT_CLAN_RESULT();
            tQuitClanRet.nResult = P_IGC.QUIT_CLAN_RESULT.QUIT_CLAN_SUCCESS;
            tQuitClanRet.ClanKey = 1231;
            
            SendData(token, tQuitClanRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_QUIT_CLAN_RESULT tQuitClanRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x1F);
                packet.CopyToUserDataArea( tQuitClanRet );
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