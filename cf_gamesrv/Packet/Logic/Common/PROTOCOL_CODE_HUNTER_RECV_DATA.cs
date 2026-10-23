using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;

namespace cf_gamesrv.Packet.Logic.Common
{
    [PacketImpl(0x0a, 0x1c, 0x01)]
    public class PROTOCOL_CODE_HUNTER_RECV_DATA : IPacketImplement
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
            var type = pPackage.ReadShort();
            var size = pPackage.ReadShort();
            var rawData = pPackage.ReadBytes(size);
            CServerLog.GetLogger().info(
                $"PROTOCOL_CODE_HUNTER_RECV_DATA usn : {token.tStatInfo.nUserID}, type : {type}, size {size}");

            // todo: Send to Code Hunter Session Server
            switch (type)
            {
                case 0:
                    //SendCHSAuthResult(token);
                    break;
                case 11:
                    //SendCHSAuthResult1(token);
                    break;
                default:
                    break;
            }
        }
        
        #endregion

        #region Send Result
        
        private void SendCHSAuthResult1(CMMUserContext token)
        {
            try
            {
                var rawData = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08 };
                var packet = new CPacketWriter(0x0a, 0x1c, 0x02);
                packet.WriteRaw("0c00");
                packet.WriteShort((short)rawData.Length);
                packet.WriteHex(rawData);
                //CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        private void SendCHSAuthResult(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x1c, 0x02);
                //packet.WriteRaw("0c000000");
                packet.WriteRaw("01002000a415f846224511eb618a2a2d5e9a8f645573249900d1dea6cb9b9845d8e8c627f2");
                //CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}