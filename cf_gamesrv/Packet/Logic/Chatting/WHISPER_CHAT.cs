using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Chatting
{
    [PacketImpl(0x02, 0x06, 0x00)]
    public class WHISPER_CHAT : IPacketImplement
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
            var sUserIGN = pPackage.ReadString(12, true);
            var content = pPackage.ReadString();
            
            CServerLog.PrintChatHistory("[WHISPER] ({0},{1},{2}) {3}->{4} : {5}", token.tStatInfo.nChannelID, token.tStatInfo.nRoomID,
                token.tStatInfo.bJoined ? "Y" : "N", token.tStatInfo.szCallName, sUserIGN, content);

            var bFound = false;
            CMMUserContext bFoundToken = null;

            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var t = (CMMUserContext) userTokenBase;
                if (t.tStatInfo.szCallName == sUserIGN)
                {
                    bFound = true;
                    bFoundToken = t;
                    break;
                }
            }

            if (!bFound)
            {
                SendResult(2, sUserIGN, token);
                // result 1: 信息不到达
                return;
            }

            SendToWhisperObject(content, bFoundToken);
        }
        
        #endregion

        #region Send Result
        
        private void SendResult(int Result, string sName, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x02, 0x5a);
                packet.WriteInt(Result);
                packet.WriteString(sName, 13);

                CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        private void SendToWhisperObject(string sContent, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x03, 0x2c);
                packet.WriteBytes(0, 12);
                //packet.WriteByte(token.iPlayer.sAuthority != "N" ? (byte) 1 : (byte) 0); // GM
                //packet.WriteByte((byte)pPlayer.m_eChatColor);
                //packet.WriteByte((byte)pPlayer.m_eNameColor);
                //packet.WriteByte(0);
                //packet.WriteUInt(0xFFFFFFFF); // or 1?
                //packet.WriteInt(0); // 0x1a
                //packet.WriteInt(0); // 0x04
                //packet.WriteInt(0);
                packet.WriteString(token.tStatInfo.szCallName, 12);
                packet.WriteByte(0); // end char
                packet.WriteBytes(0, 3);
                packet.WriteByte((byte) sContent.Length);
                packet.WriteString(sContent, 43);
                //packet.WriteShort(0);
                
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