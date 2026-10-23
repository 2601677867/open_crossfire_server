using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.RankedMatch
{
    [PacketImpl(0x01, 0x16, 0x16)]
    public class REQ_RANKED_MATCH_VIEW_RANKING : IPacketImplement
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
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] REQ_RANKED_MATCH_VIEW_RANKING");

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x16, 0x17);
                packet.WriteByte(0);
                // My Info?
                packet.WriteString("[DEV]Red_K", 13);
                packet.WriteInt(0x356);
                packet.WriteInt(0x14);
                packet.WriteInt(0x394);
                packet.WriteInt(0x191);
                packet.WriteByte(0);
                packet.WriteInt(0xbd9);
                
                for (var i = 0; i < 100; i++)
                {
                    packet.WriteString("[DEV]Red_K", 13);
                    packet.WriteInt(i + 100); // Kill
                    packet.WriteInt(i + 20); // ??
                    packet.WriteInt(i + 50); // Death
                    packet.WriteByte((byte) ( (43 - (i % 42 + 1) ) ) ); // Rank, 0 = CF Mark
                    packet.WriteInt(i + 1); // Index
                    packet.WriteInt(i * 100); // Point
                }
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