using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Ring
{
    [PacketImpl(0x0a, 0x18, 0x01)]
    public class REQ_PLAYER_RING_DATA : IPacketImplement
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
            SendResultPacket(EResponse.NORMAL, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse eResult, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x18, 0x02);
                packet.WriteByte((byte)eResult); // Result ??
                packet.WriteInt(5000);
                packet.WriteInt(0); // Own Ring?
                packet.WriteInt(0); // Ring Count?
                
                /*packet.WriteInt(0);
                packet.WriteLong(10114); // lSrl
                packet.WriteInt(2765); // nItemIndex
                            
                packet.WriteByte(1);
                
                packet.WriteInt(2); // BUFF 1 TYPE
                packet.WriteInt(0); // RARITY 1 (THE BIGGER THE LOWER) FROM 0~4
                packet.WriteInt(10); // BUFF 1 VALUE
                
                packet.WriteInt(3); // BUFF 2 TYPE
                packet.WriteInt(0); // RARITY 1 (THE BIGGER THE LOWER) FROM 0~4
                packet.WriteInt(5); // BUFF 2 VALUE
                
                packet.WriteInt(4); // BUFF 3 TYPE
                packet.WriteInt(0); // RARITY 2 (THE BIGGER THE LOWER) FROM 0~4
                packet.WriteInt(10); // BUFF 3 VALUE
                           
                packet.WriteByte(0);
                packet.WriteByte(1);*/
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