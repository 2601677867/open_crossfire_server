using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x64)]
    public class AL_BUY_LEAGUEREWARD_REQ : IPacketImplement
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
            var nCount = pPackage.ReadShort();
            var nItemIndex = pPackage.ReadInt();
            var szItemID = pPackage.ReadString(11);
            var nInvenSRL = pPackage.ReadLong();
            SendData(token, nCount, nItemIndex, szItemID, nInvenSRL);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, short nCount, int nItemIndex, string szItemID, long nInvenSRL)
        {
            try
            {
                // PROTO_AUTOLEAGUE_DELETETEAM_RES
                var tBuyRewardRet = new P_ATNM.PROTO_AUTOLEAGUE_BUY_LEAGUEREWARD_RES();
                tBuyRewardRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tBuyRewardRet.nCount = nCount;
                tBuyRewardRet.nItemIndex = nItemIndex;
                tBuyRewardRet.szItemID = szItemID;
                tBuyRewardRet.nRewardSrl = new long[5];
                tBuyRewardRet.nRewardSrl[0] = 20003;
                tBuyRewardRet.nRewardSrl[1] = 20004;
                tBuyRewardRet.nRewardSrl[2] = 20005;
                tBuyRewardRet.nRewardSrl[3] = 20006;
                tBuyRewardRet.nRewardSrl[4] = 20007;
                /*tBuyRewardRet.nBonusGP = 100;
                tBuyRewardRet.tClanInfo = new Clan_Instance();
                tBuyRewardRet.tClanInfo.m_szClanName = token.tPlayer.sClanName;
                tBuyRewardRet.tClanInfo.ClanMarkInfo = new P_IGC.CLAN_MARK_INFO();
                tBuyRewardRet.tClanInfo.ClanMarkInfo.wMarkBGLayer = 31;
                tBuyRewardRet.tClanInfo.ClanMarkInfo.wMarkOutLineLayer = 172;
                tBuyRewardRet.tClanInfo.ClanMarkInfo.wMarkSymbolLayer = 138;
                tBuyRewardRet.dwBuyTime = 6600;*/
                
                var packet = new CPacketWriter(0x0a, 0x11, 0x65);
                packet.CopyToUserDataArea(tBuyRewardRet);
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