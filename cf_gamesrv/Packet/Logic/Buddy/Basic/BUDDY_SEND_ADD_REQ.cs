using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Basic
{
    [PacketImpl(0xbf, 0x01, 0x91)]
    public class BUDDY_SEND_ADD_REQ : IPacketImplement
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
            var tAddBuddyReq = pPackage.CopyDataFromUserArea<BUDDY_PK.PROTO_NEW_BUDDY_ADD>();
            var szTarget = NativeUtil.BArrToStr(tAddBuddyReq.aszTarget);

            CServerLog.GetLogger().info("OnCTMAddBuddy - {0}", szTarget);
            CBuddyUtil.AddBuddy(token, szTarget, false);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, string szName)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x01, 0x92);
                packet.WriteInt(0);
                
                // 79 Section 1
                packet.WriteLong(0);
                packet.WriteByte(0);
                packet.WriteBytes(0, 36);
                packet.WriteShort(-1);
                packet.WriteByte(0);
                packet.WriteInt(-1);
                packet.WriteInt(-1);
                packet.WriteInt(-1);
                packet.WriteBytes(0, 19);
                
                // 79 Section 2
                packet.WriteBytes(0, 79);
                
                // 79 Section 3
                packet.WriteBytes(1, 5); // ??? // 05 5b a4 a9 05
                packet.WriteShort(-1);
                packet.WriteByte(0);
                packet.WriteInt(-1);
                packet.WriteInt(-1);
                packet.WriteInt(-1);
                packet.WriteBytes(0, 59);
                
                packet.WriteShort(0);

                packet.WriteByte(0);
                packet.WriteInt(0);
                packet.WriteShort(0);
                CServer.SendMessage(token, packet);
                /*
                packet = new CPacketWriter(0xc0, 0x03, 0x2c);
                packet.WriteLong((int) CNativeUtil.GetTimestamp()); // lMsgSrl
                packet.WriteLong(token.tStatInfo.nUserID); // FromUSN
                packet.WriteString(token.tStatInfo.sNickName, 13); // FromNick
                packet.WriteByte(70); // Type
                packet.WriteByte(78);
                packet.WriteInt((int) CNativeUtil.GetTimestamp());
                packet.WriteString("add_friend", 100);
                packet.WriteByte(0); // Border type? 73 = Special Red, 72 = Normal
                packet.WriteInt(0); // Icon type,
                packet.WriteInt(0); // Server Process Type
                packet.WriteByte(0);
                
                packet.WriteBytes(0, 8);
                CServer.SendMessage(token, packet);
                */
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}