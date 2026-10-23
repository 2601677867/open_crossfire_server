using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x0d)]
    public class CLANMGR_GET_MYCLAN : IPacketImplement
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

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var tGetMyClanResult = new P_IGC.PROTO_CLANMGR_GET_MYCLAN_RESULT();
                tGetMyClanResult.nResult = P_IGC.GET_MYCLAN_RESULT.GET_MYCLAN_SUCCESS;
                tGetMyClanResult.tClanInfo = new P_IGC.CLAN_INFO();

                tGetMyClanResult.tClanInfo.MasterUsn = 10003;
                tGetMyClanResult.tClanInfo.wTotalMember = 2;
                tGetMyClanResult.tClanInfo.wMaxMember = 10;

                tGetMyClanResult.tClanInfo.ClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
                tGetMyClanResult.tClanInfo.ClanMarkInfo.wMarkBGLayer = 31;
                tGetMyClanResult.tClanInfo.ClanMarkInfo.wMarkOutLineLayer = 172;
                tGetMyClanResult.tClanInfo.ClanMarkInfo.wMarkSymbolLayer = 138;

                tGetMyClanResult.tClanInfo.szIntro = "This is a test intro.";

                tGetMyClanResult.tClanInfo.szClanName = "IPGra OBT";
                
                tGetMyClanResult.tClanInfo.szDomain = "ClanTest";
                tGetMyClanResult.tClanInfo.szNotice = "This is a test notice.";

                tGetMyClanResult.tClanInfo.ClanKey = 1231;
                tGetMyClanResult.tClanInfo.szMasterNick = "[DEV]Red_K";
                
                var packet = new CPacketWriter(0x10, 0x01, 0x0e);
                packet.CopyToUserDataArea( tGetMyClanResult );
                packet.WriteRaw("4d691370db535674");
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