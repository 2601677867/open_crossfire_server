using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x36)]
    public class CLANMGR_CHECK_DOMAIN : IPacketImplement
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
            var szClanDomain = pPackage.ReadString(25);
            
            var tCheckDomainRet = new P_IGC.PROTO_CLANMGR_CHECK_DOMAIN_RESULT();
            tCheckDomainRet.nResult = P_IGC.CHECK_DOMAIN_RESULT.CHECK_DOMAIN_SUCCESS;
            tCheckDomainRet.szClanDomain = szClanDomain;
            
            SendData(token, tCheckDomainRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHECK_DOMAIN_RESULT tCheckDomainRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x37);
                packet.CopyToUserDataArea( tCheckDomainRet );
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