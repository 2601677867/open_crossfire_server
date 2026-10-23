using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Chatting
{
    [PacketImpl(0xbf, 0x02, 0x59)]
    public class BUDDY_WHISPER : IPacketImplement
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
            var iMsgLength = pPackage.ReadInt();

            var bySpecialUser = pPackage.ReadByte();
            var bySpecialUserLevel = pPackage.ReadByte();
            
            // achieve info
            pPackage.ReadInt(); // -1
            pPackage.ReadInt();
            pPackage.ReadInt();
            
            // USN, here = useless data
            pPackage.ReadLong();
            var sMyUserIGN = pPackage.ReadString(12, true);
            var sDestUserIGN = pPackage.ReadString(12, true);
            pPackage.ReadByte();
            pPackage.ReadByte();
            var nSeq = pPackage.ReadByte();
            var content = pPackage.ReadString(); // max = 201

            //SendResultPacket(token, sMyUserIGN, sDestUserIGN, content, iMsgLength, nSeq);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, string sMyUserIGN, 
            string sDestUserIGN, string content, int iMsgLength, byte nSeq)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x02, 0x5a);
                packet.WriteInt(0);
                // 1: offline
                packet.WriteString(sDestUserIGN, 13);
                packet.WriteByte(nSeq); // Seq
                CServer.SendMessage(token, packet);
                
                // To Others
                packet = new CPacketWriter(0xc0, 0x02, 0x59);
                packet.WriteInt(iMsgLength);
                
                // MyAchieveInfo
                packet.WriteInt(-1);
                packet.WriteInt(0);
                packet.WriteInt(0);
                
                packet.WriteLong(token.tStatInfo.nUserID);
                packet.WriteString(sDestUserIGN, 13); // for testing, upside-down
                packet.WriteString(sMyUserIGN, 13);
                packet.WriteByte(0); // ColorChatting Color
                packet.WriteByte(0); // ColorName
                packet.WriteByte(0); // Seq
                packet.WriteString(content);
                //CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}