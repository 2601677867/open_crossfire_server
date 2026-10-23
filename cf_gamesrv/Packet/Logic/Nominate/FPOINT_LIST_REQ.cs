using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Nominate
{
    [PacketImpl(0x0a, 0x0c, 0x06)]
    public class FPOINT_LIST_REQ : IPacketImplement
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
                //SendResult(1, token);
            }
        }

        #endregion

        #region Internal Methods

        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            // PROTO_FPOINT_LIST_REQ
            var iPage = pPackage.ReadInt();
            
            SendResult(token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(CMMUserContext token)
        {
            try
            {
                // PROTO_FPOINT_FIND_ACK
                var packet = new CPacketWriter(0x0a, 0x0c, 0x07);
                packet.WriteInt(0); // totalFriend
                packet.WriteInt(0); // currentPage
                packet.WriteInt(0); // totalPage, 1 page = 0
                
                // MM_PK.FPOINT_PKT
                packet.WriteLong(10003); // lUSN
                packet.WriteString("[V]Alex", 13);
                packet.WriteInt(100); // rankLevel
                packet.WriteByte(0); // friendKind
                packet.WriteByte(0);
                packet.WriteByte(89);
                packet.WriteInt(6666); // pointTotal
                packet.WriteInt(123); // pointToday
                packet.WriteInt(444); // pointYesterday
              
                packet.WriteString("20200301122924", 15); // szLastPlayTime
                packet.WriteInt(0); // bIsLogin
                
                packet.WriteInt(9); // numRecv
                
                // MM_PK.FPOINT_PKT[9] recvPointInfo
                //packet.CreateBuffer(531);

                var pRandomizer = new Random(NativeUtil.GetTimestamp());
                
                for (var i = 0; i < 9; i++)
                {
                    packet.WriteLong(10004 + i); // lUSN
                    packet.WriteString("StarOFSkY*", 13);
                    packet.WriteInt(pRandomizer.Next(0, 102)); // rankLevel
                    packet.WriteByte(0); // friendKind
                    packet.WriteByte(0);
                    packet.WriteByte(89);
                    packet.WriteInt(pRandomizer.Next(0, 100000)); // pointTotal
                    packet.WriteInt(0); // pointToday
                    packet.WriteInt(0); // pointYesterday
              
                    packet.WriteString("20200301122924", 15); // szLastPlayTime
                    packet.WriteInt(0); // bIsLogin
                }
                
                //packet.FinishBuffer();
                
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