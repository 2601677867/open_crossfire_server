using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x27)]
    public class CLANMGR_CHANGE_STRING : IPacketImplement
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
            var eType = (P_IGC.CLAN_STRING_TYPE) pPackage.ReadByte();
            var szNotice = pPackage.ReadString(221);
            
            var tChangeSettingRet = new P_IGC.PROTO_CLANMGR_CHANGE_STRING_RESULT();
            tChangeSettingRet.nResult = P_IGC.CHANGE_STRING_RESULT.CHANGE_NOTICE_SUCCESS;
            tChangeSettingRet.ClanStringType = eType;
            tChangeSettingRet.szNotice = szNotice;
            
            SendData(token, tChangeSettingRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHANGE_STRING_RESULT tChangeSettingRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x28);
                packet.CopyToUserDataArea( tChangeSettingRet );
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