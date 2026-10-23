using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x2d)]
    public class CLANMGRSERVER_BANISH : IPacketImplement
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
            var byIsEverBanish = pPackage.ReadByte();
            var CountOfUSNList = pPackage.ReadUShort();
            
            var pBanishRet = new P_IGC.PROTO_CLANMGRSERVER_BANISH_RESULT();
            pBanishRet.nResult = P_IGC.BANISH_RESULT.BANISH_SUCCESS;
            pBanishRet.byIsEverBAnish = byIsEverBanish;
            pBanishRet.USNList = new ulong[100];
            
            // USNList
            for (var i = 0; i < 100; i++)
            {
                pBanishRet.USNList[i] = pPackage.ReadULong();
            }

            SendData(token, pBanishRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGRSERVER_BANISH_RESULT pBanishRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x2e);
                packet.CopyToUserDataArea( pBanishRet );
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