using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.MissionSystem
{
    [PacketImpl(0x0a, 0x04, 0x15)]
    public class REQ_DAILY_MISSION_CHANGE : IPacketImplement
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
            pPackage.ReadUShort();

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var cash = 999999999;

                var packet = new CPacketWriter(0x0a, 0x04, 0x16);
                packet.WriteInt(0);
                packet.WriteInt(11);
                packet.WriteInt(0x253);
                packet.WriteUInt(0xffffffff);
                packet.WriteShort(11);
                packet.WriteUShort(0xffff);
                packet.WriteInt(2);
                packet.WriteInt(2);
                packet.WriteInt(4000); // Mission Requirement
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