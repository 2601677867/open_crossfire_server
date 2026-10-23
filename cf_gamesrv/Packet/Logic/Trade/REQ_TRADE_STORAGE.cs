using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Trade
{
    [PacketImpl(0x0a, 0x2f, 0x01)]
    public class REQ_TRADE_STORAGE : IPacketImplement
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
                SendResult(1, token);
            }
        }

        #endregion

        #region Internal Methods

        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            CServerLog.GetLogger().info($"[REQ_TRADE_STORAGE] nUSN {token.tStatInfo.nUserID}");
            SendResult(1, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(int result, CMMUserContext token)
        {
            try
            { // this will enable trade button
                var packet = new CPacketWriter(0x0a, 0x2f, 0x02);
                packet.WriteByte(1); // NTY?
                packet.WriteByte(2); // cn =2, ph =1
                packet.WriteBytes(0, 11);
                packet.WriteInt(1000); // cn = 1000, ph = 1
                packet.WriteInt(0);
                CServer.SendMessage(token, packet);
                
                // unknown, req 0a 2f 07
                packet = new CPacketWriter(0x0a, 0x2f, 0x08);
                // 53 * ints
                packet.WriteInt(0x00057110);
                packet.WriteBytes(0, 208);
                //CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}