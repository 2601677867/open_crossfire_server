using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x47, 0x00)]
    public class ROOM_PREPARE : IPacketImplement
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
                //SendSwapResult(2, 0, 0);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            // PROTO_SETREADY
            if (token.tStatInfo.nRoomID == -1)
            {
                return;
            }
            
            var nPrepare = pPackage.ReadInt(); // 1 = preapre, 0 = cancel
            
            CServerLog.GetLogger().info($"PREPARE STATUS {nPrepare == 1} / USN {token.tStatInfo.nUserID}");

            token.tStatInfo.bPrepared = nPrepare == 1;
                
            SendPrepareResult((byte)nPrepare, token);
        }
        
        #endregion

        #region Send Result

        private void SendPrepareResult(byte nNewStat, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x48, 0x00);
                packet.WriteByte(nNewStat);
                packet.WriteInt(0); // result
                CServer.SendMessage(token, packet);
                
                // send to same room player PROTO_CHANGE_READY
                packet = new CPacketWriter(0x01, 0x57, 0x00);
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteByte(nNewStat);
                
                CRoomUtil.BroadcastToRoomPlayers(packet, token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}