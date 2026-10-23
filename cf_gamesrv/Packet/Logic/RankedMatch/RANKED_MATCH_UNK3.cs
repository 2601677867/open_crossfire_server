using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.RankedMatch
{
    [PacketImpl(0x01, 0x16, 0x47)]
    public class RANKED_MATCH_UNK3 : IPacketImplement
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
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] RANKED_MATCH_UNK3");

            //SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x16, 0x48);
                packet.WriteInt(0); // result
                packet.WriteInt(1);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(2);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(3);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(4);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(5);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(6);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(7);
                packet.WriteInt(0);
                packet.WriteInt(0);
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