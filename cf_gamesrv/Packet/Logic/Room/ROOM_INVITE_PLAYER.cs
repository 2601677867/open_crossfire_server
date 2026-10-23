using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Room
{
    [PacketImpl(0x01, 0x4b, 0x00)]
    public class ROOM_INVITE_PLAYER : IPacketImplement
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
            // PROTO_INVITE_CALL
            if (token.tStatInfo.nRoomID == -1)
            {
                return;
            }
            
            var pRoomInfo = CRoomManager.GetRoomInfo(token.tStatInfo.nChannelID, token.tStatInfo.nRoomID);

            pPackage.ReadInt(); // -1, ClientKey
            var nUSN = pPackage.ReadInt();

            SendInvites(nUSN, token);
        }
        
        #endregion

        #region Send Result

        private void SendInvites(int nUSN, CMMUserContext token)
        {
            try
            {
                // todo 01 4c 00 PROTO_INVITE_RESULT
                // todo 0a 01 06 ROOM_INVITE, 0a 01 07 ???? Invite Msg Pop?
                
                // MM_PK.PROTO_INVITE
                var packet = new CPacketWriter(0x01, 0x4b, 0x00);
                packet.WriteBytes(0, 26); // szInvitorClanName
                packet.WriteString(token.tStatInfo.szCallName, 13);
                packet.WriteShort(token.tStatInfo.nRoomID); // nRoomID
                packet.WriteBytes(0, 20); // szRoomPassword
                packet.WriteByte(0xFF);

                foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                {
                    var t = (CMMUserContext) userTokenBase;
                    if (t.tStatInfo.nChannelID == token.tStatInfo.nChannelID && 
                        t.tStatInfo.nRoomID == -1 &&
                        t.tStatInfo.nUserID == nUSN)
                        CServer.SendMessage(t, packet);
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}