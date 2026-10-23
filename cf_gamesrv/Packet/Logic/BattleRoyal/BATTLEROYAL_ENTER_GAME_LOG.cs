using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

namespace cf_gamesrv.Packet.Logic.BattleRoyal
{
    [PacketImpl(0x0a, 0x36, 0x01)]
    public class BATTLEROYAL_ENTER_GAME_LOG : IPacketImplement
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
            var eState = pPackage.ReadByte(); // 1, 2, 3
            pPackage.ReadShort();
            var eErrCode = pPackage.ReadInt();
            var iAddress = pPackage.ReadUInt();
            var sPort = pPackage.ReadShort();
            var eRoundType = pPackage.ReadInt();
            pPackage.ReadByte(); // 9

            if (eState == 3)
            {
                var packet = new CPacketWriter(0x01, 0x2e, 0x03);
                packet.WriteByte(1); // Result
                packet.WriteInt(45000); // m_State?
                packet.WriteLong(0);
                packet.WriteInt(3826); // m_GameEndMajorErrCode?
                packet.WriteBytes(0, 14);
                //CServer.SendMessage(token, packet);
            }
            
            //SendResult(token);
        }
        
        #endregion

        #region Send Result

        private void SendResult(CMMUserContext token)
        {
            try
            {
                // PROTO_BATTLE_ROYAL_START_WAITING_NTY, For 1 Player -> Squad?
                var packet = new CPacketWriter(0x01, 0x2e, 0x17);
                packet.WriteShort(100);
                packet.WriteShort(10816);
                
                // To Team Members as well
                packet = new CPacketWriter(0x01, 0x2e, 0x16);
                packet.WriteInt(0); // result
                packet.WriteInt(-1); // BattleKey
                packet.WriteInt((int)ROUNDTYPE.ROUNDTYPE_BATTLE_ROYAL_TD); // RoundType
                packet.WriteShort(162); // or 160 SOLO, 161 Squad, MapIndex
                
                packet.WriteByte(127); // IP
                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(1);
                
                packet.WriteInt(20000); // Port
                packet.WriteString("1000000000000", 16); // GameLogSrl
                CServer.SendMessage(token, packet);
                
                // BATTLEROYAL_END_NTY
                // Send this packet if game ends.
                packet = new CPacketWriter(0x01, 0x2e, 0x03);
                packet.WriteByte(1); // Result
                packet.WriteInt(45000); // m_State?
                packet.WriteLong(0);
                packet.WriteInt(3826); // m_GameEndMajorErrCode?
                packet.WriteBytes(0, 14);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}