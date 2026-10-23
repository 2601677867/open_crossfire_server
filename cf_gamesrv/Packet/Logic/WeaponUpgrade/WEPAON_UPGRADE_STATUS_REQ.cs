using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.WeaponUpgrade
{
    [PacketImpl(0x0a, 0x29, 0x06)]
    public class WEAPON_UPGRADE_STATUS_REQ : IPacketImplement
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
                //SendUpgradeResult(2, token);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            pPackage.ReadByte(); // bCancel
            
            SendUpgradeResult(0, token);
        }
        
        #endregion

        #region Send Result
        
        private void SendUpgradeResult(int result, CMMUserContext token)
        {
            try
            {
                // 43 bytes
                var packet = new CPacketWriter(0x0a, 0x29, 0x07);
                packet.WriteInt(result);
                packet.WriteInt(2); // 1 = reward item, 2 = MP
                packet.WriteInt(0);
                packet.WriteInt(0);
                
                packet.WriteInt(0);
                packet.WriteInt(0); // char* (+ 20)
                packet.WriteInt(0);
                packet.WriteInt(0);
                
                packet.WriteInt(0); // [8]
                packet.WriteBytes(0, 3);
                packet.WriteInt(0); // Mission Reward MP -> Added up to client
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