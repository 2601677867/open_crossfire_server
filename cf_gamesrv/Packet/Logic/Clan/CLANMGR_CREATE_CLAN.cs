using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x01)]
    public class CLANMGR_CREATE_CLAN : IPacketImplement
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
            var nRegion = pPackage.ReadInt();
            var szClanName = pPackage.ReadString(25);
            var szDomain = pPackage.ReadString(25);
            var szIntro = pPackage.ReadString(221);
            
            var tCreateClanRet = new P_IGC.PROTO_CLANMGR_CREATE_CLAN_RESULT();
            tCreateClanRet.nResult = P_IGC.CREATE_CLAN_RESULT.CREATE_CLAN_SUCCESS;
            tCreateClanRet.ClanKey = 100;
            
            SendData(token, tCreateClanRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CREATE_CLAN_RESULT tCreateClanRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x02);
                packet.CopyToUserDataArea( tCreateClanRet );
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