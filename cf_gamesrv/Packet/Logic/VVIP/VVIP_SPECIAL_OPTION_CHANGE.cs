using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.VVIP
{
    [PacketImpl(0x0a, 0x0e, 0x15)]
    public class VVIP_SPECIAL_OPTION_CHANGE : IPacketImplement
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
            var nItemSrl = pPackage.ReadLong();
            
            SendResultPacket(token, nItemSrl, nWeaponSrl);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long nItemSrl, long nWeaponSrl)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x0e, 0x16);
                packet.WriteInt(0);
                packet.WriteLong(nWeaponSrl);
                packet.WriteShort(0);
                packet.WriteByte(0); // Lvl
                packet.WriteShort(32); // Special Effect, locked = -1
                packet.WriteLong(0);
                packet.WriteInt(0); // wLeftCount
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