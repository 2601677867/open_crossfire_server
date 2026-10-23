using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x57)]
    public class GET_COMMANDER_COUNT : IPacketImplement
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
            var tGetCommanderCountRet = new P_IGC.PROTO_GET_COMMANDER_COUNT_RESULT();
            tGetCommanderCountRet.nResult = P_IGC.REQUEST_CLAN_COUNT_INFO_RESULT.REQUEST_CLAN_COUNT_INFO_SUCCESS;
            tGetCommanderCountRet.ucLargeBossCount = 0;
            tGetCommanderCountRet.ucMiddleBossCount = 0;
            tGetCommanderCountRet.ucSmallBossCount = 0;

            SendData(token, tGetCommanderCountRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_GET_COMMANDER_COUNT_RESULT tGetCommanderCountRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x58);
                packet.CopyToUserDataArea( tGetCommanderCountRet );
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