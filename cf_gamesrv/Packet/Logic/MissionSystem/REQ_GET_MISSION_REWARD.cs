using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.MissionSystem
{
    [PacketImpl(0x0a, 0x04, 0x17)]
    public class REQ_GET_MISSION_REWARD : IPacketImplement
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
            pPackage.ReadShort();
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] REQ_GET_MISSION_REWARD");

            //SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x04, 0x18);
                packet.WriteInt(1); // result? >0 = reward fail
                packet.WriteByte(0);
                packet.WriteByte(0); // mission index from 0 ~ 5
//                packet.WriteShort(500);
//                packet.WriteInt(500);
//                packet.WriteInt(500);
//                packet.WriteInt(500);
//                packet.WriteInt(500);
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