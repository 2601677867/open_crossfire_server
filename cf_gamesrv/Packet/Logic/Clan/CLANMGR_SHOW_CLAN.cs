using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x05)]
    public class CLANMGR_SHOW_CLAN : IPacketImplement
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
            var nPage = pPackage.ReadInt();
            var byRequestFlag = pPackage.ReadByte();
            var ClanKey = pPackage.ReadLong();
            
            var tShowClanRet = new P_IGC.PROTO_CLANMGR_SHOW_CLAN_RESULT();
            tShowClanRet.nResult = P_IGC.SHOW_CLAN_RESULT.SHOW_CLAN_SUCCESS;
            tShowClanRet.nPage = nPage;
            tShowClanRet.wCountOfLIst = 3;
            tShowClanRet.tClanInfo = new P_IGC.CLAN_BASE_INFO_ST[tShowClanRet.wCountOfLIst];

            for (var i = 0; i < 3; i++)
            {
                tShowClanRet.tClanInfo[i].MasterUsn = (ulong) (10005 + i);
                tShowClanRet.tClanInfo[i].ClanKey = i;
                tShowClanRet.tClanInfo[i].szIntro = "This is a test intro.";
                tShowClanRet.tClanInfo[i].szClanName = "TestClan" + i;
                tShowClanRet.tClanInfo[i].wTotalMember = 0;
                tShowClanRet.tClanInfo[i].wMaxMember = 10;
                tShowClanRet.tClanInfo[i].szCreateDate = "20200226153412";
                tShowClanRet.tClanInfo[i].szMasterNick = "[BOT] AI" + (i + 1);
                
                tShowClanRet.tClanInfo[i].ClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
                tShowClanRet.tClanInfo[i].ClanMarkInfo.wMarkBGLayer = 31;
                tShowClanRet.tClanInfo[i].ClanMarkInfo.wMarkOutLineLayer = 172;
                tShowClanRet.tClanInfo[i].ClanMarkInfo.wMarkSymbolLayer = 138;
                
            }
            
            SendData(token, tShowClanRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_SHOW_CLAN_RESULT tShowClanRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x06);
                packet.CopyToUserDataArea( tShowClanRet );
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