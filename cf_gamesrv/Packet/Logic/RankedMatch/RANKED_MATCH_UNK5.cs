using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.RankedMatch
{
    [PacketImpl(0x01, 0x16, 0x09)]
    public class RANKED_MATCH_UNK5 : IPacketImplement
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
            var eMode = pPackage.ReadByte();
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] RANKED_MATCH_UNK5");

            //SendData(token, eMode);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, byte eMode)
        {
            try
            {

                var packet = new CPacketWriter(0x01, 0x16, 0x0a);
                packet.WriteByte(0);
                packet.WriteByte(eMode);
                packet.WriteRaw("00000000000000000000000000000000000000000000000000000000000000000000000000000000004b0000000000050e0500140500000000000000000000000000000000000000000000000000000a0000000000ffffffff00000000000000000001");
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