using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.BattleRoyal
{
    [PacketImpl(0x01, 0x2e, 0x07)]
    public class BATTLEROYAL_INVITE_FRIEND : IPacketImplement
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
            var lUSN = pPackage.ReadLong();
            pPackage.ReadShort(); // 1
            var szInviteeName = pPackage.ReadString(13);
            pPackage.ReadByte(); // 1
            
            SendToOther(token);
        }
        
        #endregion

        #region Send Result

        private void SendToOther(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x2e, 0x09);
                packet.WriteLong(token.tStatInfo.nUserID); // InviterUSN
                packet.WriteShort(1);
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteByte(1);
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