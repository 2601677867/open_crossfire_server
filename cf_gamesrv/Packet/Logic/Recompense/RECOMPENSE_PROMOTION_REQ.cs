using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Recompense
{
    [PacketImpl(0x0a, 0x0a, 0x03)]
    public class RECOMPENSE_PROMOTION_REQ : IPacketImplement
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
            CServerLog.GetLogger().info("RECOMPENSE_PROMOTION_REQ");
            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                // PROTO_RECOMPENSE_PROMOTION_RES
                var packet = new CPacketWriter(0x0a, 0x0a, 0x04);
                packet.WriteInt(0); // iNewRecompenseItemCnt
                packet.WriteInt(0); // iNewRecompenseItemPermitLevel
                // stNewRecompenseItem
                for (var i = 0; i < 5; i++)
                {
                    // ST_MISSION_REWARD_INFO
                    packet.WriteInt(0); // nRewardType
                    packet.WriteInt(0); // nRewardValue
                }
                packet.WriteInt(0); // iUnlockRecompenseItemCnt
                // stUnlockRecompenseItem
                for (var i = 0; i < 5; i++)
                {
                    // ST_MISSION_REWARD_INFO
                    packet.WriteInt(0); // nRewardType
                    packet.WriteInt(0); // nRewardValue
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