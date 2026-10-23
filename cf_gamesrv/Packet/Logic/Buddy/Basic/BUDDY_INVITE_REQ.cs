using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Basic
{
    [PacketImpl(0xbf, 0x02, 0xbd)]
    public class BUDDY_INVITE_REQ : IPacketImplement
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

            SendResultPacket(token, lUSN);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long lUSN)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x02, 0xbe);
                packet.WriteLong(lUSN);
                packet.WriteInt(0); // result
                // 0: success
                // 1, 3, 5: cannot receive
                // 2: friend max
                // 4: you are at clan server, your friend cannot receive
                CServer.SendMessage(token, packet);
                
                // this is for others
                packet = new CPacketWriter(0xc0, 0x02, 0xbf);
                packet.WriteLong(lUSN); // InviterUSN
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteLong(token.tStatInfo.nUserID); // InviteeUSN
                packet.WriteByte(0); // isClanServer
                packet.WriteByte(4); // ServerNo
                packet.WriteByte(5); // Channel
                packet.WriteByte(0); // RoomNo
                packet.WriteBytes(0, 20); // szAutoLeagueTeamName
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