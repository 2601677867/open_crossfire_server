using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Chatting
{
    [PacketImpl(0xbf, 0x02, 0x5d)]
    public class FRIEND_CHAT : IPacketImplement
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
            var lUSN = pPackage.ReadLong();
            var szNickName = pPackage.ReadString(13);
            pPackage.ReadByte(); // vip level
            // achieve
            pPackage.ReadInt();
            pPackage.ReadInt();
            pPackage.ReadInt();
            
            pPackage.ReadInt(); // length
            var szContents = pPackage.ReadString();
            
            //CLogger.PrintChatHistory("[FRIEND] ({0},{1},{2}) {3} : {4}", token.iPlayer.nChannelID, token.iPlayer.nRoomID,
            //    token.iPlayer.bJoined ? "Y" : "N", token.iPlayer.sNickName, content);
            //CServerLog.GetLogger().info(szContents);
            
            SendResult(token);
            SendToAnother(token, lUSN, szContents);
        }
        
        #endregion

        #region Send Result
        
        private void SendResult(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x02, 0x5e);
                packet.WriteInt(0);
                // 1 : Fail
                CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        private void SendToAnother(CMMUserContext token, long lUSN, string szMsg)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x02, 0x5d);
                packet.WriteLong(token.tStatInfo.nUserID);
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteByte(6);
                // achieve
                packet.WriteInt(1);
                packet.WriteInt(0x18);
                packet.WriteInt(1);
                
                packet.WriteInt(szMsg.Length);
                packet.WriteString(szMsg, 200);

                foreach (var t in CMainServer.GetNetworkManager().GetSocket().GetClients())
                    //if (t.tPlayer.lUSN == lUSN)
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