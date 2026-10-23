using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy.Basic
{
    [PacketImpl(0xbf, 0x01, 0x40)]
    public class BUDDY_VIEW_PROFILE : IPacketImplement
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
            var szNickName = pPackage.ReadString(13);

            SendResultPacket(token, lUSN);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, long lUSN)
        {
            try
            {
                var packet = new CPacketWriter(0xc0, 0x01, 0x41);
                packet.WriteInt(0);
                packet.WriteLong(lUSN);
                packet.WriteString(token.tStatInfo.szCallName, 13);
                
                packet.WriteString(token.tStatInfo.szClanName, 26); // Clanname

                //ClanICON
                packet.WriteUShort(token.tStatInfo.nClanBackground); // BG 31
                packet.WriteUShort(token.tStatInfo.nClanOutline); // OUTLINE 172
                packet.WriteUShort(token.tStatInfo.nClanSymbol); // SYMBOL 138
                packet.WriteShort(0);

                packet.WriteByte(0);//??

                packet.WriteInt(token.tStatInfo.nLevel);//Level
                packet.WriteBytes(0, 1235);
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