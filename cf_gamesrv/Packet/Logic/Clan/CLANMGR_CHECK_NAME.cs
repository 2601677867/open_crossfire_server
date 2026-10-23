using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x32)]
    public class CLANMGR_CHECK_NAME : IPacketImplement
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
            var szClanName = pPackage.ReadString(25);
            
            var tCheckNameRet = new P_IGC.PROTO_CLANMGR_CHECK_NAME_RESULT();
            tCheckNameRet.szClanName = szClanName;
            tCheckNameRet.nResult = P_IGC.CHECK_NAME_RESULT.CHECK_NAME_SUCCESS;

            SendData(token, tCheckNameRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHECK_NAME_RESULT tCheckNameRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x33);
                packet.CopyToUserDataArea( tCheckNameRet );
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