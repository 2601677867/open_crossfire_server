using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AIMode
{
    [PacketImpl(0x0a, 0x08, 0x13)]
    public class AI3_REQ_REINFORCE_INFO : IPacketImplement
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
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] AI3_REQ_REINFORCE_INFO");

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x08, 0x14);
                packet.WriteByte(50); // level
                packet.WriteInt(25000); // current exp
                
                packet.WriteShort(10); // Remaining Char Attr Point
                packet.WriteShort(10); // Level's Char Attr Point
                
                packet.WriteShort(10); // Remaining Machine Attr Point
                packet.WriteShort(10); // Level's Machine Attr Point
                
                packet.WriteBytes(7, 19); // *levels
                
                packet.WriteBytes(0, 2);
                
                packet.WriteByte(4); // Deadly Cliff Unlocked Difficulty
                packet.WriteByte(4); // Fatal Canyon Unlocked Difficulty, 0 = Only Easy
                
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