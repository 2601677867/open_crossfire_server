using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x23)]
    public class CLANMGR_CHANGE_LIMIT_LEVEL : IPacketImplement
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
            var byLimitLevel = pPackage.ReadByte();
            
            var tChangeLimitLvlRet = new P_IGC.PROTO_CLANMGR_CHANGE_LIMIT_LEVEL_RESULT();
            tChangeLimitLvlRet.nResult = P_IGC.CHANGE_LIMIT_LEVEL_RESULT.CHANGE_LIMIT_LEVEL_SUCCESS;
            tChangeLimitLvlRet.ucLimitLevel = byLimitLevel;
            
            SendData(token, tChangeLimitLvlRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHANGE_LIMIT_LEVEL_RESULT tChangeLimitLvlRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x24);
                packet.CopyToUserDataArea( tChangeLimitLvlRet );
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