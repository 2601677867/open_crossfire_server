using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.VVIP
{
    [PacketImpl(0x0a, 0x0e, 0x13)]
    public class VVIP_LEVEL_UPGRADE : IPacketImplement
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
            var nWeaponSrl = pPackage.ReadLong();
            var nOptionId = pPackage.ReadShort(); // 5, 8, 3, respectively, vvip option id
            var nItemSrl = pPackage.ReadLong();
            
            SendResultPacket(token, nItemSrl, nWeaponSrl, nOptionId);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long nItemSrl, long nWeaponSrl, short nOptionId)
        {
            try
            {
                // PROTO_USE_FUNCTION_ITEM
                var packet = new CPacketWriter(0x01, 0xf1, 0x00);
                packet.WriteLong(nItemSrl); // nInvenSrl
                packet.WriteInt(100); // wLeftCount
                CServer.SendMessage(token, packet);
                
                packet = new CPacketWriter(0x0a, 0x0e, 0x14);
                packet.WriteInt(0);
                packet.WriteLong(nWeaponSrl);
                packet.WriteShort(nOptionId);
                packet.WriteByte(10); // Lvl
                packet.WriteShort(32); // Special Effect, locked = -1
                packet.WriteLong(0);
                packet.WriteInt(99); // wLeftCount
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