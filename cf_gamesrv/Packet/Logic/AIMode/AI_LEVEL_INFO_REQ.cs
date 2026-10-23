using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AIMode
{
    [PacketImpl(0x0a, 0x08, 0x25)]
    public class AI_LEVEL_INFO_REQ : IPacketImplement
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
            var nMapID = pPackage.ReadShort();
            CServerLog.GetLogger().info("AI_LEVEL_INFO_REQ usn {0}, mapID {1}", token.tStatInfo.nUserID, nMapID);

            SendData(token, nMapID);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, short nMapID)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x08, 0x26);
                packet.WriteShort(nMapID); // 0x179 & 0x170 / level = 0
                packet.WriteShort(0); // reward level, or level
                packet.WriteShort(0); // exp state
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