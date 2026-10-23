using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.ModeSpecial
{
    [PacketImpl(0x0a, 0x31, 0x01)]
    public class REQ_BOSSBATTLE_CHAR_CHANGE : IPacketImplement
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
            var eChar = pPackage.ReadByte();
            var eUltimateSkill = pPackage.ReadByte();
            
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] REQ_BOSSBATTLE_CHAR_CHANGE {eChar} {eUltimateSkill}");

            SendBossbattleResult(token, eChar, eUltimateSkill);
        }
        
        #endregion

        #region Send Result

        private void SendBossbattleResult(CMMUserContext token, byte eChar, byte eUltimateSkill)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x31, 0x02);
                //packet.WriteInt(0);
                packet.WriteByte(eChar);
                packet.WriteByte(eUltimateSkill);
                CServer.SendMessage(token, packet);

                /*packet = new CPacketWriter(0x0a, 0x31, 0x04);
                packet.WriteInt(token.iPlayer.nUSN);
                packet.WriteByte(eChar);
                packet.WriteByte(eUltimateSkill);
                
                //CRoomUtil.BroadcastToRoomPlayers(packet, token);
                
                packet = new CPacketWriter(0x0a, 0x31, 0x04);
                packet.WriteString(token.iPlayer.sNickName, 13);
                packet.WriteByte(eChar);
                packet.WriteByte(eUltimateSkill);

                //CRoomUtil.BroadcastToRoomPlayers(packet, token);*/
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}