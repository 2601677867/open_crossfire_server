using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Manager.ManagerUtil
{
    public static class CRoomUtil
    {
        public static void BroadcastToRoomPlayers(CPacket packet, CMMUserContext token)
        {
            BroadcastToRoomPlayers(packet, token.tStatInfo.nChannelID, token.tStatInfo.nRoomID, token.tStatInfo.nUserID);
        }
        
        public static void BroadcastToRoomPlayers(CPacket packet, int nChannelID, int nRoomID,
            int nUSN = -1, bool bJoined = false)
        {
            var pRoomInfo = CRoomManager.GetRoomInfo(nChannelID, nRoomID);

            lock (pRoomInfo.m_gPlayers)
            {
                for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
                {
                    var pPlayerToken = pRoomInfo.m_gPlayers[i];
                    if (pPlayerToken != null && pPlayerToken.tStatInfo.nUserID != -1 && 
                        pPlayerToken.tStatInfo.nUserID != nUSN &&
                        pPlayerToken.tStatInfo.bJoined == bJoined)
                    {
                        CServer.SendMessage(pPlayerToken, packet);
                    }
                }
            }
        }
        
        public static void BroadcastToRoomPlayers<TObject>(int nChannelID, int nRoomID, bool bJoined,
            byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            cPacket.CopyToUserDataArea(obj);
            
            BroadcastToRoomPlayers(cPacket, nChannelID, nRoomID, -1, bJoined);
        }
        
        public static void BCastRoomLobbySend<TObject>(long lUSN, short nChannelID, short nRoomID,
            byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            cPacket.CopyToUserDataArea(obj);
            
            var pRoomInfo = CRoomManager.GetRoomInfo(nChannelID, nRoomID);

            lock (pRoomInfo.m_gPlayers)
            {
                for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
                {
                    var pPlayerToken = pRoomInfo.m_gPlayers[i];
                    if (pPlayerToken != null && pPlayerToken.tStatInfo.nUserID != lUSN)
                    {
                        CServer.SendMessage(pPlayerToken, cPacket);
                    }
                }
            }
        }
        
        public static void BroadcastToPreparedRoomPlayers(CPacket packet, int nChannelID, int nRoomID)
        {
            var pRoomInfo = CRoomManager.GetRoomInfo(nChannelID, nRoomID);
            
            lock (pRoomInfo.m_gStartPendingPlayers) lock (pRoomInfo.m_gPlayers)
            {
                foreach (var socketContext in pRoomInfo.m_gStartPendingPlayers)
                {
                    if (socketContext.cContext != null && socketContext.cContext.tStatInfo.nUserID != -1)
                    {
                        CServer.SendMessage(socketContext.cContext, packet);
                    }
                }
            }
        }
        
        public static void NotifyRoomInfoChange(int nChannelID, int nRoomID, int nUSN, byte[] raw)
        {
            var packet = new CPacketWriter(0x01, 0x3e, 0x00);
            packet.WriteHex(raw);
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var t = (CMMUserContext) userTokenBase;
                if (t.tStatInfo.nChannelID == nChannelID && 
                    t.tStatInfo.nRoomID == nRoomID &&
                    t.tStatInfo.nUserID != nUSN)
                    CServer.SendMessage(t, packet);
            }
        }

        public static void NotifyPlayerCallNameColorChange(int nChannelID, int nRoomID, string sCallName, byte nNewColor)
        {
            var packet = new CPacketWriter(0x01, 0xf9, 0x0a);
            packet.WriteString(sCallName, 13);
            packet.WriteByte(nNewColor);

            BroadcastToRoomPlayers(packet, nChannelID, nRoomID);
        }
        
        public static void NotifyPlayerNamecardChange(int nChannelID, int nRoomID, string sCallName, int nNewNamecard)
        {
            // PROTO_SET_ROOMNAMECARD
            var packet = new CPacketWriter(0x0a, 0x01, 0x05);
            packet.WriteString(sCallName, 13);
            packet.WriteBytes(0, 7);
            packet.WriteInt(nNewNamecard);

            BroadcastToRoomPlayers(packet, nChannelID, nRoomID);
        }
        
        public static void NotifyPlayerCharacterChange(int nChannelID, int nRoomID, long nUSN, int nCharIndex)
        {
            var packet = new CPacketWriter(0x0a, 0x26, 0x00);
            packet.WriteLong(nUSN);
            packet.WriteInt(nCharIndex);

            BroadcastToRoomPlayers(packet, nChannelID, nRoomID);
        }
        
        public static void NotifyStartGamePending(int nChannelID, int nRoomID)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_STARTED_HOST);
            
            BroadcastToPreparedRoomPlayers(cPacket, nChannelID, nRoomID);
        }
        
        public static void NotifyJoinGamePending(CUserTokenBase token)
        {
             var cPacket = new CPacket();
             cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
             cPacket.SetSecondClass(MM_PK.PROTOCOL_STARTED_HOST);
            
            CServer.SendMessage(token, cPacket);
        }

        public static void NotifyRoomDestroy(int nChannelID, int nRoomID, int nUSN)
        {
            var packet = new CPacketWriter(0x01, 0x52, 0x00);
            packet.WriteInt((int) CHANNELROOM.CHANNELROOM_REMOVE);
            packet.WriteInt(nRoomID); // Room Num
            // Short eMode
            packet.WriteBytes(0, 201);
            packet.WriteShort(3);

            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var t = (CMMUserContext) userTokenBase;
                if (t.tStatInfo.nChannelID == nChannelID && 
                    t.tStatInfo.nUserID != nUSN)
                    CServer.SendMessage(t, packet);
            }
        }

        public static void NotifyRoomPlayerQuit(int nChannelID, int nRoomID, int nUSN, string szNickName)
        {
            var pRoomInfo = CRoomManager.GetRoomInfo(nChannelID, nRoomID);
            
            // PROTO_CHANGE_USERLIST
            var packet = new CPacketWriter(0x01, 0x56, 0x00);
            packet.WriteInt((int) CHANGEUSERLIST.CHANGEUSERLIST_REMOVE);
                
            packet.WriteString(pRoomInfo.m_pHost.tStatInfo.szCallName, 13); // new host name
            
            packet.WriteBytes(0, 75);
            packet.WriteString(szNickName, 13);
            packet.WriteBytes(0, 612);

            BroadcastToRoomPlayers(packet, nChannelID, nRoomID);
        }
    }
}