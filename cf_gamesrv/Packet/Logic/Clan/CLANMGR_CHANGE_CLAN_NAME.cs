using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x3a)]
    public class CLANMGR_CHANGE_CLAN_NAME : IPacketImplement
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
            var nInvenSrl = pPackage.ReadLong();
            var szClanName = pPackage.ReadString(25);
            
            var tChangeClanNameRet = new P_IGC.PROTO_CLANMGR_CHANGE_CLAN_NAME_RESULT();
            tChangeClanNameRet.nResult = P_IGC.CHANGE_CLAN_NAME_RESULT.CHANGE_CLAN_NAME_SUCCESS;
            tChangeClanNameRet.nInvenSrl = nInvenSrl;
            tChangeClanNameRet.nGauge = 100;
            tChangeClanNameRet.szClanName = szClanName;

            SendData(token, tChangeClanNameRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHANGE_CLAN_NAME_RESULT tChangeClanNameRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x3b);
                packet.CopyToUserDataArea( tChangeClanNameRet );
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