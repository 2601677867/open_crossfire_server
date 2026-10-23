using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x5b)]
    public class GET_ALL_CLAN_COUNT : IPacketImplement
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
            var tGetAllClanCountRet = new P_IGC.PROTO_GET_ALL_CLAN_COUNT_RESULT();
            tGetAllClanCountRet.nResult = P_IGC.GET_ALL_CLAN_COUNT_RESULT.GET_ALL_CLAN_COUNT_SUCCESS;
            tGetAllClanCountRet.dwCountOfTotalClan = 100;
            
            SendData(token, tGetAllClanCountRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_GET_ALL_CLAN_COUNT_RESULT tGetAllClanCountRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x5c);
                packet.CopyToUserDataArea( tGetAllClanCountRet );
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