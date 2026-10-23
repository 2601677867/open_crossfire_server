using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Badge
{
    [PacketImpl(0x0a, 0x05, 0x04)]
    public class REQ_USER_BADGE_INFO : IPacketImplement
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
            // PROTOCOL_USER_BADGE_INFO_REQ
            CServerLog.GetLogger().info($"[REQ_USER_BADGE_INFO] {token.tStatInfo.nUserID}");

            //SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        public static void SendResultPacket(CMMUserContext token)
        {
            try
            {
                // PROTO_USER_BADGE_INFO_RES
                var packet = new CPacketWriter(0x0a, 0x05, 0x05);

                packet.WriteInt(2); // main badge kind
                packet.WriteInt(9); // main badge level
                for (var i = 0; i < 5; i++) // nBadgeLevel
                {
                    packet.WriteInt(1);
                }

                for (var i = 0; i < 15; i++) // nAchieveValue
                {
                    packet.WriteInt(20);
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