using System;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Chatting
{
    [PacketImpl(0x02, 0x02, 0x00)]
    public class TEAM_CHAT : IPacketImplement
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
            pPackage.ReadByte(); // length
            var content = pPackage.ReadString(200);

            if (token.tStatInfo.nChannelID < 0 || token.tStatInfo.nRoomID < 0) return;

            //ref var ptSlotInfo = ref CBaseGameNetworkHandler.GetChannelMgmt()
            //    .GetUserInfoInRoom(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, token.nClientKey);

            var bPlay = false;
            CServerLog.PrintChatHistory("[TEAM] ({0},{1},{2}) {3} : {4}", token.tStatInfo.nChannelID, token.tStatInfo.nRoomID,
                bPlay ? "Y" : "N", token.tStatInfo.szCallName, content);
            
            if (!bPlay)
            {
                return;
            }

            SendToAnother(content, token);
        }
        
        #endregion

        #region Send Result

        private void SendToAnother(string sContent, CMMUserContext cContext)
        {
            try
            {
                var packet = new CPacketWriter(0x02, 0x03, 0x00);
                packet.WriteByte(cContext.tStatInfo.bSupervisor ? (byte) 1 : (byte) 0); // GM
                packet.WriteByte(cContext.tStatInfo.bSpecialUser ? (byte)2 : (byte)0);
                packet.WriteByte(cContext.tStatInfo.byVIPLevel); // vipLevel
                packet.WriteByte((byte)cContext.tStatInfo.m_eChattingColor);
                packet.WriteByte((byte)cContext.tStatInfo.m_eNameColor);
                packet.WriteInt((int)cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_category);
                packet.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nIndex); // achieve index
                packet.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nSubIndex); // achieve level
                packet.WriteLong(cContext.tStatInfo.nUserID); // USN, can be 0
                packet.WriteString(cContext.tStatInfo.szCallName, 13);
                packet.WriteString(sContent);

                foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                {
                    var t = (CMMUserContext) userTokenBase;
                    if (t.tStatInfo.nChannelID == cContext.tStatInfo.nChannelID && 
                        t.tStatInfo.nRoomID == cContext.tStatInfo.nRoomID && 
                        t.tStatInfo.nTeamIndex == cContext.tStatInfo.nTeamIndex && // TEAM CHAT
                        t.tStatInfo.nUserID != cContext.tStatInfo.nUserID)
                        CServer.SendMessage(t, packet);
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}