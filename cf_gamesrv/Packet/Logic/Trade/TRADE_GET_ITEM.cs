using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Trade
{
    [PacketImpl(0x0a, 0x2f, 0x07)]
    public class TRADE_GET_ITEM : IPacketImplement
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
            CServerLog.GetLogger().info($"[REQ_TRADE_UNKNOWN1] nUSN {token.tStatInfo.nUserID}");
            SendResult(1, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(int result, CMMUserContext token)
        {
            try
            { // this will enable trade button
                var packet = new CPacketWriter(0x0a, 0x2f, 0x08);
                //packet.WriteRaw("010100000000000000000000000100000000000000");
                packet.WriteInt(309784);
                packet.WriteBytes(0, 212);
                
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