using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.WeaponUpgrade
{
    [PacketImpl(0x0a, 0x29, 0x04)]
    public class WEPAON_UPGRADE_REQ : IPacketImplement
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
                var packet = new CPacketWriter(0x0a, 0x29, 0x05);
                packet.WriteInt(result);
                packet.WriteLong(13123); // Srl?
                packet.WriteInt(0);
                packet.WriteInt(1);
                packet.WriteShort(2); // Level...
                packet.WriteString("2010159501", 11); // M4A1-MK
                packet.WriteInt(3418); // ItemIndex
                packet.WriteLong(13124); // Storage Srl?
                packet.WriteInt(3428); // Upgrade Kit
                packet.WriteLong(0);
                packet.WriteInt(2);
                packet.WriteBytes(0, 31);
                packet.WriteInt(300); // Reward MP?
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