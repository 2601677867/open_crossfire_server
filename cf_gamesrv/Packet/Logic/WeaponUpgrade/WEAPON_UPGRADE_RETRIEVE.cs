using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.WeaponUpgrade
{
    [PacketImpl(0x0a, 0x29, 0x08)]
    public class WEAPON_UPGRADE_RETRIEVE : IPacketImplement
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
            pPackage.ReadInt();
            
            SendUpgradeResult(0, token);
        }
        
        #endregion

        #region Send Result
        
        private void SendUpgradeResult(int result, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x29, 0x09);
                packet.WriteInt(result);
                packet.WriteLong(20001); // Srl?
                packet.WriteString("2010160401", 11); // M4A1-Knife-RoyalGuard 1day
                packet.WriteInt(3456); // ItemIndex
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