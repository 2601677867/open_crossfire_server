using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

using static Network.Protocol.P_SZ;

namespace cf_gamesrv.Packet.Logic.Chatting
{
    [PacketImpl(0x10, 0x01, 0x61)]
    public class CLAN_CHAT : IPacketImplement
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
            var szContents = pPackage.ReadString(128);
            
            //CLogger.PrintChatHistory("[CLAN] ({0},{1},{2}) {3} : {4}", token.iPlayer.nChannelID, token.iPlayer.nRoomID,
            //    token.iPlayer.bJoined ? "Y" : "N", token.iPlayer.sNickName, content);
            
            var tClanChatRet = new P_IGC.PROTO_CLANMGR_CLAN_CHAT_RESULT();
            tClanChatRet.nResult = P_IGC.CLAN_CHAT_RESULT.CLAN_CHAT_SUCCESS;
            
            var tClanChatNotify = new P_IGC.PROTO_CLANMGR_CLAN_CHAT_NOTIFY();
            tClanChatNotify.RequesterGrade = P_IGC.CLAN_GRADE.E_CLAN_GRADE_MASTER;
            tClanChatNotify.ClanUnitInfo = new CLAN_UNIT_INFO();
            tClanChatNotify.ClanUnitInfo.byUnitLevel01 = 0;
            tClanChatNotify.ClanUnitInfo.byUnitLevel02 = 1;
            tClanChatNotify.ClanUnitInfo.byUnitLevel03 = 2;
            tClanChatNotify.ClanUnitInfo.byUnitLevel04 = 3;
            tClanChatNotify.RequesterNick = token.tStatInfo.szCallName;
            tClanChatNotify.szContents = szContents;
            
            //SendResult(token, tClanChatRet);
            //SendToAnother(tClanChatNotify, token);
        }
        
        #endregion

        #region Send Result
        
        private void SendResult(CMMUserContext token, P_IGC.PROTO_CLANMGR_CLAN_CHAT_RESULT tClanChatRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x62);
                packet.CopyToUserDataArea( tClanChatRet );
                CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        private void SendToAnother(P_IGC.PROTO_CLANMGR_CLAN_CHAT_NOTIFY tClanChatNotify, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x63);
                packet.CopyToUserDataArea( tClanChatNotify );

                foreach (var t in CMainServer.GetNetworkManager().GetSocket().GetClients())
                    //if (t.iPlayer.nUSN != token.iPlayer.nUSN)
                    CServer.SendMessage(t, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}