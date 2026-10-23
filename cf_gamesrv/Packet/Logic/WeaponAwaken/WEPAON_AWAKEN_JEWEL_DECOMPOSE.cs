using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.WeaponAwaken
{
    [PacketImpl(0x0a, 0x3d, 0x03)]
    public class WEPAON_AWAKEN_JEWEL_DECOMPOSE : IPacketImplement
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
            SendUpgradeResult(0, token);
        }
        
        #endregion

        #region Send Result
        
        private void SendUpgradeResult(int result, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x3d, 0x04);
                // @Result:
                // 1, 2, 4, 5 : Fail
                // 3 : Inven Full
                packet.WriteInt(0);
                packet.WriteBytes(0, 128);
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