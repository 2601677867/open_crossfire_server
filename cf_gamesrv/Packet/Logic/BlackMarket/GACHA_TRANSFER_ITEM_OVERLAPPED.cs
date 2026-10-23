using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.BlackMarket
{
    [PacketImpl(0x0a, 0x03, 0x18)]
    public class GACHA_TRANSFER_ITEM_OVERLAPPED : IPacketImplement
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
            pPackage.ReadShort(); // 1
            var nItemCount = pPackage.ReadInt();
            pPackage.Skip(20);
            var szItemCode = pPackage.ReadString(6);

            SendResultPacket(EResponse.NORMAL, token, szItemCode, nItemCount);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse eResult, CMMUserContext token, string szItemCode, int nItemCount)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x03, 0x19);
                packet.WriteShort(1); // Count??
                packet.WriteString(szItemCode, 6);
                packet.WriteBytes(0, 78);
                packet.WriteShort(9);
                packet.WriteShort(1);
                packet.WriteInt(nItemCount);
                packet.WriteInt(166); // Item Index
                packet.WriteLong(500); // Inven Srl
                packet.WriteInt(0);
                packet.WriteString("2010011501", 11); // szItemID
                packet.WriteBytes(0, 140);
                packet.WriteShort(20);
                packet.WriteShort(22);
                packet.WriteShort(59);
                packet.WriteInt(100);
                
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