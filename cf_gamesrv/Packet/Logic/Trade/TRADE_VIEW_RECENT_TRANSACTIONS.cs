using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Trade
{
    [PacketImpl(0x0a, 0x2f, 0x1a)]
    public class TRADE_VIEW_RECENT_TRANSACTIONS : IPacketImplement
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
            var lItemId = pPackage.ReadLong();
            
            CServerLog.GetLogger().info($"[TRADE_VIEW_RECENT_TRANSACTIONS] nUSN {token.tStatInfo.nUserID}");
            SendResult(1, token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(int result, CMMUserContext token)
        {
            try
            { // this will enable trade button
                var packet = new CPacketWriter(0x0a, 0x2f, 0x1b);
                packet.WriteString("0000000071a872180200000071a8721802000000350000000000f0410000ce595cefd5011e000000000000001e0000000000000071a87218020000002500000068ddf0410040642f93eed5011e00000000000000220000000000000071a87218020000001b0000000000f0410080fa04caedd5011e000000000000001e0000000000000071a87218020000001b0000000000f04100c090da00edd5011e000000000000001e0000000000000071a8721802000000220000000000f041000027b037ecd5011e000000000000001e0000000000000071a872180200000035000000484df0410040bd856eebd5011e00000000000000200000000000000071a8721802000000280000003333f3410080535ba5ead5011e000000000000002000000000000000");
                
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