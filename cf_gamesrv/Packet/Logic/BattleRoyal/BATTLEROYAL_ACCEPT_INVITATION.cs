using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.BattleRoyal
{
    [PacketImpl(0x01, 0x2e, 0x0a)]
    public class BATTLEROYAL_ACCEPT_INVITATION : IPacketImplement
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
            pPackage.ReadByte(); // 0
            pPackage.ReadByte(); // 1
            var lUSN = pPackage.ReadLong();

            SendToOther(token);
            SendResult(token);
        }
        
        #endregion

        #region Send Result

        private void SendToOther(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x2e, 0x08);
                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteLong(token.tStatInfo.nUserID); // InviterUSN
                packet.WriteShort(1);
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteByte(0);
                CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }
        
        private void SendResult(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x2e, 0x0b);
                packet.WriteByte(0);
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