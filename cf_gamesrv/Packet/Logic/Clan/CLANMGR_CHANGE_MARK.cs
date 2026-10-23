using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x38)]
    public class CLANMGR_CHANGE_MARK : IPacketImplement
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
            var nnClanSrl = pPackage.ReadLong();
            var ClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
            ClanMarkInfo.wMarkBGLayer = pPackage.ReadUShort();
            ClanMarkInfo.wMarkOutLineLayer = pPackage.ReadUShort();
            ClanMarkInfo.wMarkSymbolLayer = pPackage.ReadUShort();
            ClanMarkInfo.wMarkEventLayer = pPackage.ReadUShort();
            
            var tChangeMarkRet = new P_IGC.PROTO_CLANMGR_CHANGE_MARK_RESULT();
            tChangeMarkRet.nResult = P_IGC.CHANGE_MARK_RESULT.CHANGE_MARK_SUCCESS;
            tChangeMarkRet.nInvenSrl = -1; // Change Mark Card Srl
            tChangeMarkRet.nGauge = 0;
            tChangeMarkRet.ClanMarkInfo = ClanMarkInfo;

            SendData(token, tChangeMarkRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHANGE_MARK_RESULT tChangeMarkRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x39);
                packet.CopyToUserDataArea( tChangeMarkRet );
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