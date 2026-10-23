using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Recompense
{
    [PacketImpl(0x0a, 0x0a, 0x01)]
    public class RECOMPENSE_REQ : IPacketImplement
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
            // PROTOCOL_RECOMPENSE_REQ
            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                // PROTO_RECOMPENSE_RES
                var packet = new CPacketWriter(0x0a, 0x0a, 0x02);
                packet.WriteInt(0); // iPermitLevel
                packet.WriteInt(0); // iItemCnt
                // 5 * ItemIds, split by 0x00
                //packet.WriteString("2010014401\02010014401\02010014401\02010014401\02010014401", 55);
                packet.WriteString("", 55);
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