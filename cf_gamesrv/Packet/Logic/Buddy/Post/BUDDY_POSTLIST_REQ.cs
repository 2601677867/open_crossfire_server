using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;

namespace cf_gamesrv.Packet.Logic.Buddy.Post
{
    [PacketImpl(0xbf, 0x03, 0x29)]
    public class BUDDY_POSTLIST_REQ : IPacketImplement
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
            CServerLog.GetLogger().info($"BUDDY_REQ_MESSAGE_BOX USN {token.tStatInfo.nUserID}");
            
            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                // if have message, send this packet
                var packet = new CPacketWriter(0xc0, 0x03, 0x2a);
                packet.WriteLong(1231); // lMsgSrl
                packet.WriteLong(10004); // FromUSN
                packet.WriteString("[V]Alex", 13); // FromNick
                //packet.WriteChar('M'); // friend = 'F', message = 'M', system = 'S'
                //packet.WriteChar('N');
                packet.WriteInt(NativeUtil.GetTimestamp());
                packet.WriteString("Hello.", 120);
                //CServer.SendMessage(token, packet);
                
                // Trade
                packet = new CPacketWriter(0xc0, 0x03, 0x2c);
                packet.WriteLong(NativeUtil.GetTimestamp()); // lMsgSrl
                packet.WriteLong(-1); // FromUSN
                packet.WriteString("System", 13); // FromNick
                packet.WriteShort(20051); // Type 20038 Friend Add (content add_friend), 20045 PM, 20051 System/Trade
                packet.WriteInt(NativeUtil.GetTimestamp());
                packet.WriteString("Hello Msg", 100);
                // "I#@9000093501#@D#@27#@D#@31#@D#@4"
                // 31 = Sold Price...
                packet.WriteByte(73); // Border type? 73 = Special Red ('I'), 72 = Normal ('H')

                
                packet.WriteInt(6); // Icon type,
                // 0 = Recv System Msg, 1 = Have non-obtained Reward, 2 = Gift, 3, 4, 5 = (Fever 1, 2, 3), 6 = TV,
                // 7 = Trade, 8 = Big GIFT, MAX = 8

                // 1, 2, 7, 11 Recv trade related notification with no shortcut with message
                // 3 with shortcut with message (Button no respond) (Direct Message)
                // 4 Recv Gift
                // 5 Gift Returned
                // 6 Clan related...?
                // 8 Fever GAUGE Step
                // 9 Fever Reward Step
                // 10 Recv Item
                // 12 No Shortcut (or reward) No Msg as well
                // 13 = Event Reward (MP) With Shortcut,
                // 14 = Obtain Trade Box
                // 15 Recv trade related notification with shortcut no message
                // 16 = Item Sold Nty (MSG MUST BE IN FORMAT!!!),
                // 17 = Trade New Item With Shortcut Button
                // 18 MP related...
                // 19 With Message, with button (no respond)
                // 20 with button, to MP shop
                // 21 No button, no msg??
                // 22 Split Bill
                // 23 No button
                // 24 Battle Royal Reward (no button)
                // 25 No button
                // 26, 27 Bad exit (Ranked Match Solo)
                // 28, 29, 30, No button
                packet.WriteInt(10); // Server Process Type
                
                // Icon_Process
                // 2_4 = Recv Gift
                // 7_14 = Trade Obtain Box
                // 7_16 = Tade Item Sold Nty
                // 8_24 = Battle Royal Reward Nty
                
                packet.WriteByte(0);
                
                packet.WriteBytes(0, 8);
                //CServer.SendMessage(token, packet);
                
                // POST_LIST_END
                packet = new CPacketWriter(0xc0, 0x03, 0x2b);
                packet.WriteInt(0); // result, 2 = Execute Query Error, from cf_gamesrv
                packet.WriteInt(0); // DailySentPostCount, 1, daily max = 20
                packet.WriteInt(0); // DailyOfflineFriendMessageCount, 2 or 4
                //CServer.SendMessage(token, packet);
                
                ////////////////////////////////////////////////////////////////////////////////////////////////
                // Add Req Popup
                
                packet = new CPacketWriter(0xc0, 0x01, 0x93);
                
                // UserStruct
                packet.WriteLong(1234);
                packet.WriteByte(100);
                packet.WriteString("[P]CFStar*", 13);

                packet.WriteLong(0); // clanKey
                
                packet.WriteByte(4);
                packet.WriteByte(0xFF);
                packet.WriteByte(0xFF);
                
                packet.WriteShort(0); // szNameCardIndex, have = 1??? (unconfirmed!!!)
                packet.WriteString("", 6); // szNameCardItemCode
                
                packet.WriteByte(0); // Badge Type
                packet.WriteByte(9); // Badge Level
                    
                packet.WriteByte(2); // ColorNameIndex

                packet.WriteInt(3); // nAchieveCallNameEffectValue
                packet.WriteInt(3); // nAchieveNameCardEffectValue
                
                // achieveDisplayInfo
                packet.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_SYSTEM); // category
                packet.WriteInt(0x1a); // index
                packet.WriteInt(4); // subindex
                
                // achieveDisplayInfo
                packet.WriteInt(0); // category
                packet.WriteInt(0); // index
                packet.WriteInt(0); // subindex

                packet.WriteInt(0); // Group Number
                packet.WriteByte((byte) E_BUDDY_STATE.STATE_ONLINE);
                packet.WriteInt(32); // Offline Time?
                packet.WriteString("TestMemoName", 33);
                
                //packet.WriteUInt((uint) CSharedMethod.GetTimestamp());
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