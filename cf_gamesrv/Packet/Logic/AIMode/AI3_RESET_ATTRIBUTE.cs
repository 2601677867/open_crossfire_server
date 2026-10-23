using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AIMode
{
    [PacketImpl(0x0a, 0x08, 0x11)]
    public class AI3_RESET_ATTRIBUTE : IPacketImplement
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
            var eCategory = pPackage.ReadByte(); // 0, 1
            var lSrl = pPackage.ReadLong();
            
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] AI3_RESET_ATTRIBUTE");

            SendData(token, eCategory);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, byte eCategory)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x08, 0x12);

                if (eCategory == 0)
                {
                    packet.WriteBytes(0, 15);
                }
                else if (eCategory == 1)
                {
                    packet.WriteByte(0);
                    packet.WriteBytes(0, 10);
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