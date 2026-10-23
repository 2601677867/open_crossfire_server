using System;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.MgmtNetworkHandler;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Server;

using static Network.Protocol.P_SZ;
using static Network.Protocol.MM_PK;
using static Network.Protocol.LMS_PK;
using static Network.Protocol.CHATTING_PK;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.Socket
{
    public class CNetworkMgr : CBaseNetworkMgr
    {
        private readonly int m_nBufferSize;

        private readonly int m_nConnectionCount;
        private readonly string m_szAddress;
        private readonly int m_nPort;
        private CServer m_cSocket;

        public CNetworkMgr(int connections, int bufferSize, string ip, int port) : base(connections)
        {
            m_nConnectionCount = connections;
            m_nBufferSize = bufferSize;
            m_szAddress = ip;
            m_nPort = port;
        }
        
        public CMMUserContext GetSocketContext(int iClientKey, [CallerMemberName] string szCallerMember = "")
        {
            if (iClientKey < 0)
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::GetSocketContext ] Client Key Number : {0}, Call Function : {1}",
                    iClientKey, szCallerMember);
            return base.GetSocketContext(iClientKey);
        }

        public CServer GetSocket()
        {
            return m_cSocket;
        }

        public bool Listen()
        {
            try
            {
                m_cSocket = new CServer(new CMMUserContext(), m_nConnectionCount, m_nBufferSize, CServerLog.LOG_SHORT_NAME);
                CServerLog.GetLogger().info("Socket Initiation Success");
                m_cSocket.IOCPInit();
                CServerLog.GetLogger().info("IOCP Initiation Success");
                m_cSocket.InitBufferPool();
                CServerLog.GetLogger().info("Socket Context Pool Creation Success");
                if (!m_cSocket.Start(new IPEndPoint(IPAddress.Parse(m_szAddress), m_nPort))) return false;
                CServerLog.GetLogger().info($"Success CSocketManager::Listen(), Port = {m_nPort}");
                return true;
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error($"Failed CNetworkMgr::Listen(), Port = {m_nPort}, ErrCode = {e.HResult}");
                CServerLog.GetLogger().error(e);
                return false;
            }
        }

        public CMMUserContext GetSocketContextByUSN(long lUSN)
        {
            foreach (var cContext in m_cSocket.GetClients().Cast<CMMUserContext>())
            {
                if (cContext.tStatInfo.nUserID == lUSN)
                {
                    return cContext;
                }
            }
            
            return null;
        }
        
        public bool BCastRoomLobbySend2StartMemberOrNot(int nClientKey, short nChannelID, short nRoomID,
            bool bStartMember, byte byFirstClass, byte bySecondClass, byte byThirdClass)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomLobbySend][ChannelID Invalid]");
                return false;
            }
            
            if (nRoomID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomLobbySend][RoomID Invalid]");
                return false;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            cPacket.CopyToUserDataArea(null);
            
            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo == null)
            {
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::BCastRoomLobbySend][RoomInfo is NULL!] === FIRST : {0} , SECOND : {1}",
                    byFirstClass, bySecondClass);
                return false;
            }
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                var nClientKeyInRoom = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                if (nClientKeyInRoom != nClientKey &&
                    nClientKeyInRoom >= 0 &&
                    nClientKeyInRoom != 10000 &&
                    cRoomInfo.m_aBlackListPlayers[i].bStartMember == bStartMember)
                {
                    var cContext = GetSocketContext(nClientKeyInRoom);

                    if (cContext.tStatInfo.iUserInChannelLobby == 3)
                    {
                        if (CServer.SendMessage(cContext, cPacket))
                        {
                            if (bySecondClass == PROTOCOL_STARTED_HOST)
                            {
                                var tChangePlay = new PROTO_CHANGE_PLAY();
                                NativeUtil.strncpy(ref tChangePlay.aszCharacterName, 
                                    cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                                tChangePlay.bPlay = true;

                                BCastRoomLobbySend(nClientKeyInRoom, nChannelID, nRoomID,
                                    PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_PLAY, 0, 
                                    tChangePlay);
                            }
                        }
                        else
                        {
                            CServerLog.GetLogger().error("BCastRoomLobbySend : Send Error");
                        }
                    }
                }
            }
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                var nClientKeyInRoom = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                if (nClientKeyInRoom != nClientKey &&
                    nClientKeyInRoom >= 0 &&
                    nClientKeyInRoom != 10000 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].bStartMember == bStartMember)
                {
                    var cContext = GetSocketContext(nClientKeyInRoom);

                    if (cContext.tStatInfo.iUserInChannelLobby == 3)
                    {
                        if (CServer.SendMessage(cContext, cPacket))
                        {
                            if (bySecondClass == PROTOCOL_STARTED_HOST)
                            {
                                var tChangePlay = new PROTO_CHANGE_PLAY();
                                NativeUtil.strncpy(ref tChangePlay.aszCharacterName, 
                                    cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                                tChangePlay.bPlay = true;

                                BCastRoomLobbySend(nClientKeyInRoom, nChannelID, nRoomID,
                                    PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_PLAY, 0, 
                                    tChangePlay);
                            }
                        }
                        else
                        {
                            CServerLog.GetLogger().error("BCastRoomLobbySend : Send Error");
                        }
                    }
                }
            }

            return true;
        }

        public bool BCastRoomLobbySend2StartMemberOrNot<TObject>(int nClientKey, short nChannelID, short nRoomID,
            bool bStartMember, byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj, int iSize = -1)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomLobbySend][ChannelID Invalid]");
                return false;
            }
            
            if (nRoomID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomLobbySend][RoomID Invalid]");
                return false;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);
            
            var cRoomInfo = g_pChannelMgmt.GetRoomInfo(nChannelID, nRoomID);
            if (cRoomInfo == null)
            {
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::BCastRoomLobbySend][RoomInfo is NULL!] === FIRST : {0} , SECOND : {1}",
                    byFirstClass, bySecondClass);
                return false;
            }
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                var nClientKeyInRoom = cRoomInfo.m_aBlackListPlayers[i].nClientKey;
                if (nClientKeyInRoom != nClientKey &&
                    nClientKeyInRoom >= 0 &&
                    nClientKeyInRoom != 10000 &&
                    cRoomInfo.m_aBlackListPlayers[i].bStartMember == bStartMember)
                {
                    var cContext = GetSocketContext(nClientKeyInRoom);

                    if (cContext.tStatInfo.iUserInChannelLobby == 3)
                    {
                        if (CServer.SendMessage(cContext, cPacket))
                        {
                            if (bySecondClass == PROTOCOL_STARTED_HOST)
                            {
                                var tChangePlay = new PROTO_CHANGE_PLAY();
                                NativeUtil.strncpy(ref tChangePlay.aszCharacterName, 
                                    cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                                tChangePlay.bPlay = true;

                                BCastRoomLobbySend(nClientKey, nChannelID, nRoomID,
                                    PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_PLAY, 0, 
                                    tChangePlay);
                            }
                        }
                        else
                        {
                            CServerLog.GetLogger().error("BCastRoomLobbySend : Send Error");
                        }
                    }
                }
            }
            
            for (var i = 0; i < MM_ROOM_TEAM_MAX_USER; i++)
            {
                var nClientKeyInRoom = cRoomInfo.m_aGlobalRiskPlayers[i].nClientKey;
                if (nClientKeyInRoom != nClientKey &&
                    nClientKeyInRoom >= 0 &&
                    nClientKeyInRoom != 10000 &&
                    cRoomInfo.m_aGlobalRiskPlayers[i].bStartMember == bStartMember)
                {
                    var cContext = GetSocketContext(nClientKeyInRoom);

                    if (cContext.tStatInfo.iUserInChannelLobby == 3)
                    {
                        if (CServer.SendMessage(cContext, cPacket))
                        {
                            if (bySecondClass == PROTOCOL_STARTED_HOST)
                            {
                                var tChangePlay = new PROTO_CHANGE_PLAY();
                                NativeUtil.strncpy(ref tChangePlay.aszCharacterName, 
                                    cContext.tStatInfo.szCallName, SF_MAX_CHARACTER_NAME_LENGTH);
                                tChangePlay.bPlay = true;

                                BCastRoomLobbySend(nClientKey, nChannelID, nRoomID,
                                    PROTOCOL_MATCHMAKING, PROTOCOL_CHANGE_PLAY, 0, 
                                    tChangePlay);
                            }
                        }
                        else
                        {
                            CServerLog.GetLogger().error("BCastRoomLobbySend : Send Error");
                        }
                    }
                }
            }

            return true;
        }

        public bool BCastRoomLobbySend<TObject>(int nClientKey, short nChannelID, short nRoomID, 
            byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj, int iSize = -1)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::BCastRoomLobbySend][ChannelID Invalid] === FIRST : {0} , SECOND : {1}",
                    byFirstClass, bySecondClass);
                return false;
            }
            
            if (nRoomID < 0)
            {
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::BCastRoomLobbySend][RoomID Invalid] === FIRST : {0} , SECOND : {1}",
                    byFirstClass, bySecondClass);
                return false;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);

            for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
            {
                var nClientKeyInRoom = g_pChannelMgmt.GetClientKeyInRoom(nChannelID, nRoomID, i);

                if (nClientKeyInRoom != -1 && 
                    nClientKeyInRoom != nClientKey &&
                    nClientKeyInRoom != 10000 &&
                    nClientKeyInRoom >= 0)
                {
                    var cContext = GetSocketContext(nClientKeyInRoom);
                    
                    if (cContext == null ||
                        cContext.tStatInfo.iUserInChannelLobby != 3 ||
                        !CServer.SendMessage(cContext, cPacket)) 
                        CServerLog.GetLogger().error("BCastRoomLobbySend : Send Error");
                }
            }

            return true;
        }
        
        public bool BCastRoomChatting(int nClientKey, byte bySecondClass, short nChannelID, short nRoomID, 
            string szCallName, string szMsg, ushort wMsgLen)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomChatting][ChannelID Invalid]");
                return false;
            }
            
            if (nRoomID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomChatting][RoomID Invalid]");
                return false;
            }

            var tMySlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, nClientKey);

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_CHATTING);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(0);
            
            var tProtoChattingNoti = new PROTO_CHATTING_NOTI();
            if (nClientKey >= 0)
            {
                var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
                if (cContext != null)
                {
                    tProtoChattingNoti.bSupervisor = cContext.tStatInfo.bSupervisor;
#if USE_CFVIP_SYSTEM
                    tProtoChattingNoti.tUserType = (byte) (cContext.tStatInfo.bSpecialUser ? 2 : 1);
                    tProtoChattingNoti.bySpecialUserLevel = cContext.tStatInfo.byVIPLevel;
#endif
                    tProtoChattingNoti.nChattingColorIndex = (byte)cContext.tStatInfo.m_eChattingColor;
                    tProtoChattingNoti.nCallNameColorIndex = (byte)cContext.tStatInfo.m_eNameColor;
                    tProtoChattingNoti.achieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
                    tProtoChattingNoti.nUserID = cContext.tStatInfo.nUserID;
                }
            }

            tProtoChattingNoti.szCallName = szCallName;
            tProtoChattingNoti.szContent = szMsg;

            var nCopyLen = (ushort) (36 + wMsgLen);
            
#if USE_CFVIP_SYSTEM
            nCopyLen += 2;
#endif

            cPacket.CopyToUserDataArea(tProtoChattingNoti, nCopyLen);
            
            for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
            {
                var nClientKeyInRoom = g_pChannelMgmt.GetClientKey(nChannelID, i);
                if (nClientKeyInRoom != nClientKey && nClientKeyInRoom != -1 && nClientKeyInRoom != 10000)
                {
                    var cContextInRoom = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                    if (cContextInRoom == null || cContextInRoom.tStatInfo.iUserInChannelLobby == 3)
                    {
                        var tSlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, nClientKeyInRoom);
                        if (tSlotInfo.bPlay && tSlotInfo.nTeamIndex == tMySlotInfo.nTeamIndex)
                        {
                            CServer.SendMessage(cContextInRoom, cPacket);
                        }
                    }
                }
            }
            
            return true;
        }
        
        public bool BCastRoomChatting(int nClientKey, byte bySecondClass, short nChannelID, short nRoomID, 
            string szCallName, bool bPlay, string szMsg, ushort wMsgLen)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomChatting][ChannelID Invalid]");
                return false;
            }
            
            if (nRoomID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastRoomChatting][RoomID Invalid]");
                return false;
            }

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_CHATTING);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(0);
            
            var tProtoChattingNoti = new PROTO_CHATTING_NOTI();
            if (nClientKey >= 0)
            {
                var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
                if (cContext != null)
                {
                    tProtoChattingNoti.bSupervisor = cContext.tStatInfo.bSupervisor;
#if USE_CFVIP_SYSTEM
                    tProtoChattingNoti.tUserType = (byte) (cContext.tStatInfo.bSpecialUser ? 2 : 1);
                    tProtoChattingNoti.bySpecialUserLevel = cContext.tStatInfo.byVIPLevel;
#endif
                    tProtoChattingNoti.nChattingColorIndex = (byte)cContext.tStatInfo.m_eChattingColor;
                    tProtoChattingNoti.nCallNameColorIndex = (byte)cContext.tStatInfo.m_eNameColor;
                    tProtoChattingNoti.achieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
                    tProtoChattingNoti.nUserID = cContext.tStatInfo.nUserID;
                }
            }

            tProtoChattingNoti.szCallName = szCallName;
            tProtoChattingNoti.szContent = szMsg;

            var nCopyLen = (ushort) (36 + wMsgLen);
            
#if USE_CFVIP_SYSTEM
            nCopyLen += 2;
#endif

            cPacket.CopyToUserDataArea(tProtoChattingNoti, nCopyLen);

            var bBoss = false;
            for (var i = 0; i < SF_MAX_USER_IN_ROOM; i++)
            {
                var nClientKeyInRoom = g_pChannelMgmt.GetClientKey(nChannelID, i);
                if (nClientKeyInRoom != nClientKey && nClientKeyInRoom != -1 && nClientKeyInRoom != 10000)
                {
                    var cContextInRoom = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInRoom);
                    if (cContextInRoom == null || cContextInRoom.tStatInfo.iUserInChannelLobby == 3)
                    {
                        var tSlotInfo = g_pChannelMgmt.GetUserInfoInRoom(nChannelID, nRoomID, nClientKeyInRoom);
                        if (tSlotInfo.bIsBoss)
                            bBoss = true;
                        if (bPlay && tSlotInfo.bPlay)
                        {
                            CServer.SendMessage(cContextInRoom, cPacket);
                        }
                        else if (!bPlay && !tSlotInfo.bPlay)
                        {
                            CServer.SendMessage(cContextInRoom, cPacket);
                        }
                    }
                }
            }
            
            return bBoss;
        }

        public bool BCastChannelLobbyChatting(int nClientKey, short nChannelID,
            string szCallName, string szMsg, ushort wMsgLen)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error("[CNetworkMgr::BCastChannelLobbyChatting][ChannelID Invalid]");
                return false;
            }

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_CHATTING);
            cPacket.SetSecondClass(PROTOCOL_CHATTING_NOTI);
            cPacket.SetThirdClass(0);
            
            var tProtoChattingNoti = new PROTO_CHATTING_NOTI();
            if (nClientKey >= 0)
            {
                var cContext = CMainServer.GetNetworkManager().GetSocketContext(nClientKey);
                if (cContext != null)
                {
                    tProtoChattingNoti.bSupervisor = cContext.tStatInfo.bSupervisor;
#if USE_CFVIP_SYSTEM
                    tProtoChattingNoti.tUserType = (byte) (cContext.tStatInfo.bSpecialUser ? 2 : 1);
                    tProtoChattingNoti.bySpecialUserLevel = cContext.tStatInfo.byVIPLevel;
#endif
                    tProtoChattingNoti.nChattingColorIndex = (byte)cContext.tStatInfo.m_eChattingColor;
                    tProtoChattingNoti.nCallNameColorIndex = (byte)cContext.tStatInfo.m_eNameColor;
                    tProtoChattingNoti.achieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
                    tProtoChattingNoti.nUserID = cContext.tStatInfo.nUserID;
                }
            }

            tProtoChattingNoti.szCallName = szCallName;
            tProtoChattingNoti.szContent = szMsg;

            var nCopyLen = (ushort) (36 + wMsgLen);
            
#if USE_CFVIP_SYSTEM
            nCopyLen += 2;
#endif

            cPacket.CopyToUserDataArea(tProtoChattingNoti, nCopyLen);

            for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
            {
                var nClientKeyInChannel = g_pChannelMgmt.GetClientKey(nChannelID, i);
                if (nClientKeyInChannel != nClientKey && nClientKeyInChannel != -1)
                {
                    var cContextInChannel = CMainServer.GetNetworkManager().GetSocketContext(nClientKeyInChannel);
                    if (cContextInChannel != null && cContextInChannel.tStatInfo.iUserInChannelLobby == 2)
                    {
                        CServer.SendMessage(cContextInChannel, cPacket);
                    }
                }
            }
            
            return true;
        }
        
        public bool BCastChannelSend<TObject>(int nClientKey, short nChannelID, 
            byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj, int iSize = -1)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::BCastChannelSend][ChannelID Invalid] === FIRST : {0} , SECOND : {1}",
                    byFirstClass, bySecondClass);
                return false;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);

            for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
            {
                var cContext = g_pChannelMgmt.GetClientSocketContext(nChannelID, i);
                if (cContext != null && cContext.nClientKey != nClientKey && cContext.nClientKey != -1 &&
                    cContext.tStatInfo.iUserInChannelLobby >= 2)
                    CServer.SendMessage(cContext, cPacket);
            }
            
            return true;
        }
        
        public bool BCastChannelLobbySend<TObject>(int nClientKey, short nChannelID, 
            byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj, int iSize = -1)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::BCastChannelLobbySend][ChannelID Invalid] === FIRST : {0} , SECOND : {1}",
                    byFirstClass, bySecondClass);
                return false;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);

            for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
            {
                var cContext = g_pChannelMgmt.GetClientSocketContext(nChannelID, i);
                if (cContext == null) continue;
                if (bySecondClass == PROTOCOL_CHANGE_CHANNELUSER_LIST)
                {
                    //var tProto = (PROTO_CHANGE_CHANNELUSER_LIST) obj;
                }
                if (cContext.tStatInfo.iUserInChannelLobby == 2)
                    CServer.SendMessage(cContext, cPacket);
            }
            
            return true;
        }
        
        public bool BCastChannelLobbySend<TObject>(int nClientKey, short nChannelID, long nUSN,
            byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj, int iSize = -1)
        {
            if (nChannelID < 0)
            {
                CServerLog.GetLogger().error(
                    "[CNetworkMgr::BCastChannelLobbySend][ChannelID Invalid] === FIRST : {0} , SECOND : {1}",
                    byFirstClass, bySecondClass);
                return false;
            }
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);

            for (var i = 0; i < MM_CHANNEL_MAX_USER; i++)
            {
                var cContext = g_pChannelMgmt.GetClientSocketContext(nChannelID, i);
                if (cContext != null && cContext.tStatInfo.iUserInChannelLobby == 2 &&
                    cContext.tStatInfo.nUserID != nUSN)
                    CServer.SendMessage(cContext, cPacket);
            }
            
            return true;
        }
        
        public void BroadcastPacket<TObject>(int iClientKey, byte byFirstClass, byte bySecondClass,
            TObject obj, int iSize = -1)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);
            
            BroadcastPacket(iClientKey, cPacket);
        }
        
        public void BroadcastPacket<TObject>(byte byFirstClass, byte bySecondClass, TObject obj, int iSize = -1)
        {
            BroadcastPacket(-1, byFirstClass, bySecondClass, obj, iSize);
        }
        
        public void BroadcastPacket<TObject>(int iClientKey, byte byFirstClass, byte bySecondClass, byte byThirdClass,
            TObject obj, int iSize = -1)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);
            
            BroadcastPacket(iClientKey, cPacket);
        }

        public void BroadcastPacket<TObject>(byte byFirstClass, byte bySecondClass, byte byThirdClass,
            TObject obj, int iSize = -1)
        {
            BroadcastPacket(-1, byFirstClass, bySecondClass, byThirdClass, obj, iSize);
        }
        
        public void BroadcastPacket(int iClientKey, byte byFirstClass, byte bySecondClass)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.CopyToUserDataArea(null);

            BroadcastPacket(iClientKey, cPacket);
        }
        
        public void BroadcastPacket(byte byFirstClass, byte bySecondClass)
        {
            BroadcastPacket(-1, byFirstClass, bySecondClass);
        }

        public void BroadcastPacket(int iClientKey, CPacket cPacket)
        {
            foreach (var cUserTokenBase in m_cSocket.GetClients())
            {
                var cContext = (CMMUserContext) cUserTokenBase;
                if (cContext.nClientKey != iClientKey)
                    CServer.SendMessage(cContext, cPacket);
            }
        }

        public void SendPacket<TObject>(CMMUserContext cContext, byte byFirstClass, byte bySecondClass, TObject obj)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.CopyToUserDataArea(obj);

            CServer.SendMessage(cContext, cPacket);
        }
        
        public void SendPacket<TObject>(CMMUserContext cContext, byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            cPacket.CopyToUserDataArea(obj);

            CServer.SendMessage(cContext, cPacket);
        }
        
        public void SendPacket(CMMUserContext cContext, byte byFirstClass, byte bySecondClass)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.CopyToUserDataArea(null);

            CServer.SendMessage(cContext, cPacket);
        }
        
        public void SendPacket(int nClientKey, CPacket cPacket)
        {
            var cContext = GetSocketContext(nClientKey);
            CServer.SendMessage(cContext, cPacket);
        }
        
        public void SendPacket(CMMUserContext cContext, CPacket cPacket)
        {
            CServer.SendMessage(cContext, cPacket);
        }
        
        public bool InternalPushRecvBuffer(byte byFirst, byte bySecond, byte byThird = 0)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirst);
            cPacket.SetSecondClass(bySecond);
            cPacket.SetThirdClass(byThird);
            cPacket.CopyToUserDataArea(null);
            return m_cSocket.PushServerMessage(cPacket);
        }
        
        public bool InternalPushRecvBuffer<TObject>(
            byte byFirstClass, byte bySecondClass, byte byThirdClass, TObject obj, int iSize = -1)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(byFirstClass);
            cPacket.SetSecondClass(bySecondClass);
            cPacket.SetThirdClass(byThirdClass);
            if (iSize == -1)
                cPacket.CopyToUserDataArea(obj);
            else
                cPacket.CopyToUserDataArea(obj, (ushort) iSize);

            return GetSocket().PushServerMessage(cPacket);
        }

        public bool CopyExceptionData(ref EXCEPTIONDATA[] aExceptionData)
        {
            var bHasUser = false;
            var iCurrent = 0;

            for (var i = 0; i < MAX_EXCEPTION_DATA; i++) aExceptionData[i].m_lUSN = -1;
            
            foreach (var cContext in m_cSocket.GetClients().Cast<CMMUserContext>())
            {
                if (cContext.tStatInfo.nUserID <= 0) continue;

                aExceptionData[iCurrent].m_lUSN = cContext.tStatInfo.nUserID;
                aExceptionData[iCurrent].m_dConnectTime = cContext.tStatInfo.dConnectTime;
                bHasUser = true;
                iCurrent++;
            }
            
            return bHasUser;
        }

        public void AliveCheck()
        {
            var nTickCount = NativeUtil.GetTickCount();
            for (var i = 0; i < CServerConfig.GetServerMaxUser(); i++)
            {
                var cContext = GetSocketContext(i);
                if (cContext != null && cContext.nClientKey != -1)
                {
                    if (cContext.tStatInfo.nUserID == -1)
                    {
                        if (nTickCount - cContext.tStatInfo.nLastRecvTick > 60 * 1000)
                        {
                            CServerLog.GetLogger().info("[CNetworkMgr::AliveCheck()] No Recv MMCONNECT");
                            CServerLog.GetLogger().etcinfo(
                                "[CloseClient()Ex]usn({0}), No Recv MMCONNECT", cContext.tStatInfo.nUserID);
                            GetSocket().CloseClient(cContext);
                        }
                    }
                    else if (nTickCount - cContext.tStatInfo.nLastRecvTick > 300 * 1000)
                    {
                        CServerLog.GetLogger().info("[CNetworkMgr::AliveCheck()] Dead Socket");
                        CServerLog.GetLogger().etcinfo(
                            "[CloseClient()Ex]usn({0}), Dead Socket", cContext.tStatInfo.nUserID);
                        GetSocket().CloseClient(cContext);
                    }
                }
            }
        }
    }
}