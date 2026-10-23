using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Profile
{
    [PacketImpl(0x0a, 0x30, 0x07)]
    public class VIEW_FAME_RANKING : IPacketImplement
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
            // 0: special (blue)
            // 1: mode (white)
            // 2: ranked match (red)
            var category = pPackage.ReadByte();
            var record_type = pPackage.ReadByte();
            var id = pPackage.ReadShort();
            CServerLog.GetLogger().info($"[VIEW_FAME_RANKING] {token.tStatInfo.nUserID}");

            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x30, 0x08);
                packet.WriteRaw("00010211003230313930363131303130303030003230313931303039303130303030000a00000001000000592e4f2e006d706c6500000000000000d25a3d020000000000000000020000004b415341492e48436f72650000000000c6982e020000000000000000030000005b54615d4d614d610072650000000000158a25020000000000000000040000004e616e4b6f6e6700007265000000000012637b010000000000000000050000004e696d614e4200000072650000000000dbad6b010000000000000000060000002a2d506172615f4d73510000000000000ee743010000000000000000070000002d5b53696d73656b0051000000000000350e12010000000000000000080000005b4f74744f5d006b00510000000000008c23040100000000000000000900000043342d6c005d006b00510000000000007313020100000000000000000a0000005b4c5d2a5f2a2d3636362d0000000000f4cffb000000000000000000");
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