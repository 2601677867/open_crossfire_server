using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x34)]
    public class CLANMGR_CHECK_MARK : IPacketImplement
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
            var ClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
            ClanMarkInfo.wMarkBGLayer = pPackage.ReadUShort();
            ClanMarkInfo.wMarkOutLineLayer = pPackage.ReadUShort();
            ClanMarkInfo.wMarkSymbolLayer = pPackage.ReadUShort();
            ClanMarkInfo.wMarkEventLayer = pPackage.ReadUShort();
            
            var tCheckMarkRet = new P_IGC.PROTO_CLANMGR_CHECK_MARK_RESULT();
            tCheckMarkRet.nResult = P_IGC.CHECK_MARK_RESULT.CHECK_MARK_SUCCESS;
            tCheckMarkRet.ClanMarkInfo = ClanMarkInfo;

            SendData(token, tCheckMarkRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHECK_MARK_RESULT tCheckMarkRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x35);
                packet.CopyToUserDataArea( tCheckMarkRet );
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