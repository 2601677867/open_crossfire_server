using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x09)]
    public class CLANMGR_SEARCH_MASTER_NAME : IPacketImplement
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
            var szName = pPackage.ReadString(13);
            
            var tSearchNameRet = new P_IGC.PROTO_CLANMGR_SEARCH_MASTER_NAME_RESULT();
            tSearchNameRet.nResult = P_IGC.SEARCH_MASTER_NAME_RESULT.SEARCH_MASTER_NAME_SUCCESS;
            tSearchNameRet.tClanInfo = new P_IGC.CLAN_BASE_INFO();
            tSearchNameRet.tClanInfo = new P_IGC.CLAN_INFO();

            tSearchNameRet.tClanInfo.MasterUsn = 10003;
            tSearchNameRet.tClanInfo.wTotalMember = 2;
            tSearchNameRet.tClanInfo.wMaxMember = 10;

            tSearchNameRet.tClanInfo.ClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
            tSearchNameRet.tClanInfo.ClanMarkInfo.wMarkBGLayer = 31;
            tSearchNameRet.tClanInfo.ClanMarkInfo.wMarkOutLineLayer = 172;
            tSearchNameRet.tClanInfo.ClanMarkInfo.wMarkSymbolLayer = 138;

            tSearchNameRet.tClanInfo.szIntro = "This is a test intro.";

            tSearchNameRet.tClanInfo.szClanName = "IPGra OBT";

            tSearchNameRet.tClanInfo.ClanKey = 1231;
            tSearchNameRet.tClanInfo.szMasterNick = "[DEV]Red_K";
            
            SendData(token, tSearchNameRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_SEARCH_MASTER_NAME_RESULT tSearchNameRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x0a);
                packet.CopyToUserDataArea( tSearchNameRet );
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