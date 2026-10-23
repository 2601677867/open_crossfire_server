using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.ReturnBox
{
    [PacketImpl(0x0a, 0x25, 0x07)]
    public class RETURNREWARD_ACQUIRE_REQ : IPacketImplement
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
                var packet = new CPacketWriter(0x0a, 0x25, 0x08);
                // 6 = Bag Full
                packet.WriteByte(0);
                packet.WriteByte(0);
                
                packet.WriteInt(5); // Count, max = 9
                
                //packet.CreateBuffer(167);
                
                packet.WriteInt(3); // Type, 3 = Weapon, 4 = 
                packet.WriteInt(2248); // ItemIndex
                packet.WriteLong(445); // InvenSrl...
                packet.WriteInt(0); // RewardValue
                
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
                
                packet.WriteInt(3); // Type, 3 = Weapon, 4 = 
                packet.WriteInt(2248); // ItemIndex
                packet.WriteLong(446); // InvenSrl...
                packet.WriteInt(0); // RewardValue
                
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
                
                packet.WriteInt(3); // Type, 3 = Weapon, 4 = 
                packet.WriteInt(2248); // ItemIndex
                packet.WriteLong(447); // InvenSrl...
                packet.WriteInt(0); // RewardValue
                
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
                
                packet.WriteInt(3); // Type, 3 = Weapon, 4 = 
                packet.WriteInt(2248); // ItemIndex
                packet.WriteLong(448); // InvenSrl...
                packet.WriteInt(0); // RewardValue
                
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
                
                packet.WriteInt(3); // Type, 3 = Weapon, 4 = 
                packet.WriteInt(2248); // ItemIndex
                packet.WriteLong(449); // InvenSrl...
                packet.WriteInt(0); // RewardValue
                
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
                //packet.FinishBuffer();
                
                //packet.CreateBuffer(167);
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