using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.WeaponAwaken
{
    [PacketImpl(0x0a, 0x3d, 0x07)]
    public class WEPAON_AWAKEN_COMBINE_JEWEL : IPacketImplement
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
            var lUSN = pPackage.ReadLong();
            SendUpgradeResult(0, token);
        }
        
        #endregion

        #region Send Result
        
        private void SendUpgradeResult(int result, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x3d, 0x08);
                // @Result:
                // 1, 2, 3, 5, 6, 7 : Fail
                // 4 : Trade Inven Full
                packet.WriteInt(0);
                packet.WriteLong(59291); // InvenSrl
                packet.WriteString("9000114501", 11);
                packet.WriteBytes(0, 20);
                packet.WriteLong(token.tStatInfo.nUserID); // lUSN
                packet.WriteInt(8); // Remaining COunt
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