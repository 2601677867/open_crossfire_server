using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.RankedMatch
{
    [PacketImpl(0x01, 0x16, 0x24)]
    public class RANKED_MATCH_INVITE_PLAYER : IPacketImplement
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
            var nServerID = pPackage.ReadShort(); // 4
            var szNickName = pPackage.ReadString(13);
            var eMode = pPackage.ReadByte();
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] RANKED_MATCH_INVITE_PLAYER");

            SendData(token, lUSN, nServerID, szNickName, eMode);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, long lUSN, short nServerID, string szNickName, byte eMode)
        {
            try
            {
                // to others
                var packet = new CPacketWriter(0x01, 0x16, 0x26);
                packet.WriteLong(lUSN);
                packet.WriteShort(nServerID);
                packet.WriteString(szNickName);
                packet.WriteByte(eMode);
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