using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x4e)]
    public class AL_USERLOG : IPacketImplement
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
                //SendResult(token);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            // P_ATNM.PROTO_AUTOLEAGUE_USER_LOG
            var lUSN = pPackage.ReadLong();
            var PacketType = pPackage.ReadByte();
            var dwLeagueIndex = pPackage.ReadUInt();
            var dwTeamIndex = pPackage.ReadUInt();
            var nMatchType = pPackage.ReadInt();
            var dwLogStatus = pPackage.ReadUInt();
        }
        
        #endregion

        #region Send Result

        private void SendResult(CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x11, 0x02);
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