using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.ReturnBox
{
    [PacketImpl(0x0a, 0x25, 0x09)]
    public class MINIRETURNBOX_ACQUIRE_REQ : IPacketImplement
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
            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x25, 0x0a);
                // 6 = Bag Full
                packet.WriteShort(0);
                
                //packet.CreateBuffer(167);
                
                packet.WriteInt(3); // Type, 3 = Weapon, 4 = 
                packet.WriteInt(2248); // ItemIndex
                packet.WriteLong(444); // InvenSrl...
                packet.WriteInt(0); // RewardValue
                
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteBytes(0, 3);
                
                packet.WriteBytes(0, 56);
                
                packet.WriteShort(0); // Expire
                packet.WriteShort(0);
                packet.WriteShort(7);
                packet.WriteShort(11);
                packet.WriteShort(59);
                packet.WriteUShort(0);
            
                //packet.WriteULong(99999); // Gauge Bar
                //packet.WriteULong(99999);
                //packet.WriteUInt(0);
                //packet.WriteUInt(0);
                //packet.WriteUInt(0); // Weapon Upgrade = 1???
                
                //packet.FinishBuffer();
                CServer.SendMessage(token, packet);
                
                ///////////////////////////////////////////////////////////////////////////////////////////////////////
                
                // Hide MiniBox
                packet = new CPacketWriter(0x0a, 0x25, 0x0b);
                packet.WriteByte(0); // Result
                packet.WriteByte(1); // IsShowMiniBox
                packet.WriteByte(2); // NewStatus, 0 = Aquired, 1 = Click to aquire, 2 = Mission
                //CServer.SendMessage(token, packet);
                
                // Return Reward Popup ( 5 items )
                packet = new CPacketWriter(0x0a, 0x25, 0x04);
                packet.WriteByte(0); // Result
                packet.WriteInt(5);
                for (var i = 0; i < 5; i++)
                {
                    packet.WriteInt(0);
                    packet.WriteInt(3); // MiniBox Reward Type
                    packet.WriteInt(2248); // Value
                    packet.WriteInt(0);
                }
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