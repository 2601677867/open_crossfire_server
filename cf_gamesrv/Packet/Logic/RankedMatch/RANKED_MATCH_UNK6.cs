using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.RankedMatch
{
    [PacketImpl(0x01, 0x16, 0x18)]
    public class RANKED_MATCH_UNK6 : IPacketImplement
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
            
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] RANKED_MATCH_UNK6");

            SendData(token, eMode);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, byte eMode)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x16, 0x19);
                packet.WriteByte(0);
                packet.WriteInt(eMode);
                packet.WriteInt(0);
                packet.WriteInt(7);
                packet.WriteByte(28); // RankmatchLevel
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