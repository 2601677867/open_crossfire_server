using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.RankedMatch
{
    [PacketImpl(0x01, 0x16, 0x27)]
    public class RANKED_MATCH_INVITATION_ACTION : IPacketImplement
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
            var nAction = pPackage.ReadByte(); // 0 = accept, 1 = reject, 2 = leave
            var lUSN = pPackage.ReadLong();
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] RANKED_MATCH_INVITATION_ACTION");

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x16, 0x28);
                packet.WriteByte(0);
                packet.WriteLong(0);
                CServer.SendMessage(token, packet);
                
                packet = new CPacketWriter(0x01, 0x16, 0x3f);
                
                //CServer.SendMessage(token, packet);
                //CServer.SendMessage(token, "f1ad0001163f00000136ac26040000000000018223ab0400000000020000008223ab040000000000457665725f2a000000000000009db701c4f91c033336ac26040000000000457a436f6d652e457a476f2a000333000000800d45ffffffffffffffff0000000000000000000000000000f91c03e0cd830080ffffffffffffffff000000000000000000000000000004000000000e0045ffffffffffffffff000000000000000000000000000003ad0104fa1c033ff2");
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}