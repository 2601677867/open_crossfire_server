using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.RankedMatch
{
    [PacketImpl(0x01, 0x16, 0x31)]
    public class REQ_RANKED_MATCH_WIN_REWARD : IPacketImplement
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
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] REQ_RANKED_MATCH_WIN_REWARD");

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x16, 0x32);
                packet.WriteByte(0);
                
                packet.WriteInt(1); // nID
                packet.WriteInt(5); // Win Count
                packet.WriteInt(3); // RewardType Item
                packet.WriteLong(9000105901); // Reward ItemID
                packet.WriteInt(9); // RewardType MP
                packet.WriteInt(1000); // MP Rewards Count
                packet.WriteInt(0); // blank
                
                packet.WriteInt(2);
                packet.WriteInt(10);
                packet.WriteInt(3);
                packet.WriteLong(9000106001);
                packet.WriteInt(9);
                packet.WriteInt(2000);
                packet.WriteInt(0);
                
                packet.WriteInt(3);
                packet.WriteInt(15);
                packet.WriteInt(3);
                packet.WriteLong(9000106101);
                packet.WriteInt(9);
                packet.WriteInt(3000);
                packet.WriteInt(0);
                
                /*packet.WriteInt(4);
                packet.WriteInt(20);
                packet.WriteInt(3);
                packet.WriteLong(2010169001);
                packet.WriteInt(9);
                packet.WriteInt(5000);
                packet.WriteInt(0);*/
                
                packet.WriteInt(4);
                packet.WriteInt(100);
                packet.WriteInt(3);
                packet.WriteLong(2010052601);
                packet.WriteInt(9);
                packet.WriteInt(100000);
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