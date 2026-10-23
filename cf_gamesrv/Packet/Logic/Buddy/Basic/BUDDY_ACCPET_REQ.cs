using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Commons.Native;
using Network.Packet;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Basic
{
    [PacketImpl(0xbf, 0x01, 0x94)]
    public class BUDDY_ACCEPT_REQ : IPacketImplement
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
            var nAccept = pPackage.ReadByte();
            if (nAccept == 1)
            {
                SendResultPacket(token, lUSN);
            }
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long lUSN)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x01, 0x95);
                packet.WriteInt(0);
                
                // Struct 1
                
                packet.WriteLong(lUSN);
                packet.WriteByte(100);
                packet.WriteString("[V]Alex", 13);
                
                packet.WriteLong(0); // clanKey
                
                packet.WriteByte(4);
                packet.WriteByte(0);
                packet.WriteByte(0);
                
                packet.WriteShort(1); // szNameCardIndex, have = 1??? (unconfirmed!!!)
                packet.WriteString("I0066", 6); // szNameCardItemCode
                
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
                
                // Struct 2
                
                packet.WriteLong(8213); // MyUSN
                packet.WriteByte(0); // MyLevel?
                packet.WriteString("[DEV]Red_K", 13); // MyNickName
                
                packet.WriteLong(0); // clanKey
                
                packet.WriteByte(4);
                packet.WriteByte(0xFF);
                packet.WriteByte(0xFF);
                
                packet.WriteShort(1); // szNameCardIndex, have = 1??? (unconfirmed!!!)
                packet.WriteString("I0066", 6); // szNameCardItemCode
                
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
                
                CServer.SendMessage(token, packet);
                
                // To others
                packet = new CPacketWriter(0xc0, 0x01, 0x96);
                
                // UserStruct
                packet.WriteLong(lUSN);
                packet.WriteByte(100);
                packet.WriteString("[V]TestAlex", 13);

                packet.WriteLong(0); // clanKey
                
                packet.WriteByte(4);
                packet.WriteByte(0xFF);
                packet.WriteByte(0xFF);
                
                packet.WriteShort(1); // szNameCardIndex, have = 1??? (unconfirmed!!!)
                packet.WriteString("I0066", 6); // szNameCardItemCode
                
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
                
                packet.WriteInt(NativeUtil.GetTimestamp());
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