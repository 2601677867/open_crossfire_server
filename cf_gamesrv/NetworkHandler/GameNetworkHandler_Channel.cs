using System;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Manager.ManagerUtil;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.SV_PK;
using static Network.Protocol.LG_PK;
using static Network.Protocol.MM_PK;
using static Network.Protocol.CHATTING_PK;
using static Network.Protocol.SP_PK;
using static Network.Protocol.P_IGC;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.MMACTION;
using static Network.Protocol.SPECTATING_PK;
using static Network.Protocol.GMS_PK;
using static Network.Assert.ProtocolAssert;

using static DBGWMGR.E_GDBGW_DEFS;
using static cf_gamesrv.Util.GlobalVariable;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        // 1.0 answers MM_ROOMLIST with one fixed-size (1, 0x33, 0) frame: an 8-byte
        // header plus MM_CHANNEL_MAX_ROOM 0xC4-byte entries. The request carries no
        // body and there is no START/DATA/END sequence like in 3.0.
        private const int MM_ROOMLIST_RESULT_SIZE_10 =
            8 + P_SZ.MM_CHANNEL_MAX_ROOM * CChannelMgmt.MM_ROOMLIST_10_ENTRY_SIZE;

        private static void OnMMRoomList(CMMUserContext cContext, CPacket cPacket)
        {
            var tData = new byte[MM_ROOMLIST_RESULT_SIZE_10];

            if (cContext.tStatInfo.iUserInChannelLobby != 2 || cContext.tStatInfo.nChannelID == -1)
            {
                WriteRoomListInt32(tData, 0x00, (int) ROOMLISTRESULT.ROOMLIST_UNKNOWNERROR);
            }
            else
            {
                var nRoomCount = g_pChannelMgmt.CopyRoomList10(cContext.tStatInfo.nChannelID, tData);
                var nFreeRoomCount = (short) (P_SZ.MM_CHANNEL_MAX_ROOM -
                                               g_pChannelMgmt.GetChannelRoomCount(cContext.tStatInfo.nChannelID));

                WriteRoomListInt32(tData, 0x00, (int) ROOMLISTRESULT.ROOMLIST_SUCCESS);
                WriteRoomListInt16(tData, 0x04, nFreeRoomCount);
                WriteRoomListInt16(tData, 0x06, nRoomCount);
            }

#if DEBUG
            CServerLog.GetLogger().packet(
                "[MM_ROOMLIST] sent {0} bytes, result = {1}, rooms = {2}",
                tData.Length, BitConverter.ToInt32(tData, 0), BitConverter.ToInt16(tData, 6));
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_MM_ROOMLIST_RESULT);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        private static void WriteRoomListInt32(byte[] buff, int offset, int value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 4);
        }

        private static void WriteRoomListInt16(byte[] buff, int offset, short value)
        {
            Array.Copy(BitConverter.GetBytes(value), 0, buff, offset, 2);
        }
        
        // 1.0 sends the channel user list as fixed-size 0x20d4-byte frames: a 4-byte
        // header holding the entry count plus MAX_CHANNEL_USERLIST_NUM 0x54-byte
        // entries. The first frame uses RESULT_START, any further one RESULT (there is
        // no separate empty START frame), and an empty END frame always closes it.
        private const int CHANNEL_USERLIST_RESULT_SIZE_10 =
            4 + P_SZ.MAX_CHANNEL_USERLIST_NUM * CChannelMgmt.MM_CHANNEL_USERLIST_10_ENTRY_SIZE;

        private static void OnChannelUserList(CMMUserContext cContext, CPacket cPacket)
        {
            if (cContext.tStatInfo.nChannelID == -1) return;

            var tData = new byte[CHANNEL_USERLIST_RESULT_SIZE_10];
            byte chSecondClass = PROTOCOL_CHANNEL_USERLIST_RESULT_START;
            var nCount = 0;
            var nSentPacketCount = 0;

            for (var i = 0; i < P_SZ.MM_CHANNEL_MAX_USER; i++)
            {
                var cUserContext = g_pChannelMgmt.GetClientSocketContext(cContext.tStatInfo.nChannelID, i);
                if (cUserContext == null || cUserContext.tStatInfo.iUserInChannelLobby != 2) continue;

                CChannelMgmt.PackChannelUser10(tData,
                    4 + nCount * CChannelMgmt.MM_CHANNEL_USERLIST_10_ENTRY_SIZE, cUserContext);
                nCount++;

                if (nCount != P_SZ.MAX_CHANNEL_USERLIST_NUM) continue;

                SendChannelUserList10(cContext, tData, chSecondClass, (short) nCount);
                nSentPacketCount++;
                nCount = 0;
                if (nSentPacketCount < 5)
                {
                    Array.Clear(tData, 0, tData.Length);
                    chSecondClass = PROTOCOL_CHANNEL_USERLIST_RESULT;
                }
            }

            if (nSentPacketCount == 0 || nCount > 0)
            {
                SendChannelUserList10(cContext, tData, chSecondClass, (short) nCount);
            }

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(PROTOCOL_CHANNEL_USERLIST_RESULT_END);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        private static void SendChannelUserList10(CMMUserContext cContext, byte[] tData,
            byte chSecondClass, short nCount)
        {
            WriteRoomListInt16(tData, 0x00, nCount);

#if DEBUG
            CServerLog.GetLogger().packet(
                "[CHANNEL_USERLIST] sent class = {0}, users = {1}", chSecondClass, nCount);
#endif

            var cPacketWriter = new CPacketWriter();
            cPacketWriter.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacketWriter.SetSecondClass(chSecondClass);
            cPacketWriter.WriteByteArray(tData, 0, tData.Length);
            CServer.SendMessage(cContext, cPacketWriter);
        }

        private static void OnRequestChannelList(CMMUserContext cContext, CPacket cPacket)
        {
            var tChannelListRet = new PROTO_CHANNELLIST_RESULT_10
            {
                tChannelList = new PROTO_CHANNELLIST_10[P_SZ.MM_CHANNEL_MAX_COUNT_10]
            };
            PackChannelList10(tChannelListRet.tChannelList);

            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_REQUEST_CHANNELLIST_RESULT);
            cPacket.CopyToUserDataArea(tChannelListRet);
            CServer.SendMessage(cContext, cPacket);
        }

        // 1.0 answers both CHANNELLIST_RESULT and CHLEAVE_RESULT with ten 104-byte records;
        // the 3.0 thirteen-entry list is 1326 bytes and the client drops it on the size check.
        private static void PackChannelList10(PROTO_CHANNELLIST_10[] atChannelList)
        {
            var aszChannelPassword = CServerConfig.GetChannelPassword();

            for (short i = 0; i < atChannelList.Length; i++)
            {
                atChannelList[i].nChannelID = g_pChannelMgmt.GetChannelID(i);
                atChannelList[i].szChannelName = g_pChannelMgmt.GetChannelName(i);
                atChannelList[i].szChannelShortName = g_pChannelMgmt.GetChannelShortName(i);
                atChannelList[i].nCurrentUser = (short) g_pChannelMgmt.GetChannelUserCount(i);
                atChannelList[i].nMaxUser = P_SZ.MM_CHANNEL_MAX_USER;

                atChannelList[i].bPassWord = aszChannelPassword != null &&
                                             !string.IsNullOrEmpty(aszChannelPassword[i]);
                atChannelList[i].nChannelRestrictOption = g_pChannelMgmt.GetChannelRestrictOption(i) ? 1 : 0;
                atChannelList[i].nChannelRestrictMinLevel = g_pChannelMgmt.GetChannelRestrictMinLevel(i);
                atChannelList[i].nChannelRestrictMaxLevel = g_pChannelMgmt.GetChannelRestrictMaxLevel(i);
                atChannelList[i].fChannelRestrictMinKD = (float) g_pChannelMgmt.GetChannelRestrictMinKD(i);
                atChannelList[i].fChannelRestrictMaxKD = (float) g_pChannelMgmt.GetChannelRestrictMaxKD(i);
            }
        }

        private static void OnChannelLeave(CMMUserContext cContext, CPacket cPacket)
        {
            var tChLeaveResult = new PROTO_CHLEAVE_RESULT_10();
            tChLeaveResult.tChannelInfo.tChannelList =
                new PROTO_CHANNELLIST_10[P_SZ.MM_CHANNEL_MAX_COUNT_10];

            if (cContext.tStatInfo.iUserInChannelLobby != 2)
            {
                tChLeaveResult.eResult = CHLEAVERESULT.CHLEAVE_WRONGCH;
                goto SEND_RESULT;
            }

            var nResult = g_pChannelMgmt.LeaveChannel(cContext, cContext.tStatInfo.nChannelID);
            if (nResult == -1)
            {
                tChLeaveResult.eResult = CHLEAVERESULT.CHLEAVE_WRONG_USER;
                goto SEND_RESULT;
            }

            if (nResult < 0)
            {
                tChLeaveResult.eResult = CHLEAVERESULT.CHLEAVE_UNKNOWNERROR;
                goto SEND_RESULT;
            }

            tChLeaveResult.eResult = CHLEAVERESULT.CHLEAVE_SUCCESS;
            PackChannelList10(tChLeaveResult.tChannelInfo.tChannelList);

            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_CHLEAVE_RESULT);
            cPacket.CopyToUserDataArea(tChLeaveResult);
            CServer.SendMessage(cContext, cPacket);

            if (tChLeaveResult.eResult == CHLEAVERESULT.CHLEAVE_SUCCESS)
            {
                SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_REMOVE, cContext);
                cContext.tStatInfo.iUserInChannelLobby = 0;
                cContext.tStatInfo.nChannelID = -1;
                cContext.tStatInfo.nRoomID = -1;
                CBuddyUtil.OnLocalUserLocationChanged(cContext);
            }
        }

        // 1.0 PROTOCOL_CHCONNECT is a fixed 14-byte request. CopyFromUserDataArea() only
        // succeeds on an exact size match and PROTOCOL_ASSERT aborts the handler, which used
        // to leave the client waiting for a CHCONNECT_RESULT that was never written.
        private const ushort MM_CHCONNECT_REQUEST_SIZE_10 = 14;

        private static void OnChannelConnect(CMMUserContext cContext, CPacket cPacket)
        {
            var tChConnect = new PROTO_CHCONNECT();
            var tChConncetResult = new PROTO_CHCONNECT_RESULT();

            if (cPacket.GetReceivedSize() != MM_CHCONNECT_REQUEST_SIZE_10 ||
                !cPacket.CopyFromUserDataArea(ref tChConnect))
            {
                tChConncetResult.eResult = CHCONNECTRESULT.CHCONNECT_UNKNOWNERROR;
                CServerLog.GetLogger().error(
                    "CHCONNECT_UNKNOWNERROR : request size : {0}", cPacket.GetReceivedSize());
                goto SEND_RESULT;
            }

            tChConncetResult.eResult = CHCONNECTRESULT.CHCONNECT_SUCCESS;

            var aszChannelPassword = CServerConfig.GetChannelPassword();
            string szPassword = null;
            if (aszChannelPassword != null &&
                tChConnect.nChannelID >= 0 && tChConnect.nChannelID < P_SZ.MM_CHANNEL_MAX_COUNT)
            {
                szPassword = aszChannelPassword[tChConnect.nChannelID];
            }

            cContext.tStatInfo.nEnterChannelTick = NativeUtil.GetTickCount();
            if (tChConnect.nChannelID < 0 || tChConnect.nChannelID >= P_SZ.MM_CHANNEL_MAX_COUNT)
            {
                tChConncetResult.eResult = CHCONNECTRESULT.CHCONNECT_UNKNOWNERROR;
                CServerLog.GetLogger().error("CHCONNECT_UNKNOWNERROR : nChannelID : {0}", tChConnect.nChannelID);
                goto SEND_RESULT;
            }

            if (cContext.tStatInfo.nChannelID != -1)
            {
                tChConncetResult.eResult = CHCONNECTRESULT.CHCONNECT_UNKNOWNERROR;
                CServerLog.GetLogger().error("CHCONNECT_UNKNOWNERROR : IN_LOBBY : {0}", cContext.tStatInfo.nChannelID);
                goto SEND_RESULT;
            }
            
            if (cContext.tStatInfo.szDefaultCharId == "-")
            {
                tChConncetResult.eResult = CHCONNECTRESULT.CHCONNECT_UNKNOWNERROR;
                CServerLog.GetLogger().error(
                    "CHCONNECT_UNKNOWNERROR : szDefaultCharacterID : {0}", 
                    cContext.tStatInfo.szDefaultCharId);
                goto SEND_RESULT;
            }

            if (!string.IsNullOrEmpty(szPassword) && szPassword != NativeUtil.BArrToStr(tChConnect.szChannelPassword))
            {
                tChConncetResult.eResult = CHCONNECTRESULT.CHCONNECT_INVALID_PASSWORD;
                goto SEND_RESULT;
            }
            
            var nResult = g_pChannelMgmt.EnterChannel(cContext, tChConnect.nChannelID);
            if (nResult == -1)
            {
                tChConncetResult.eResult = CHCONNECTRESULT.CHCONNECT_WRONG_USER;
                goto SEND_RESULT;
            }

            tChConncetResult.nChannelID = tChConnect.nChannelID;
            cContext.tStatInfo.nChannelID = tChConnect.nChannelID;
            cContext.tStatInfo.iUserInChannelLobby = 2;
            CBuddyUtil.OnLocalUserLocationChanged(cContext);
            // Clan...
            
            SEND_RESULT:
            cPacket.SetFirstClass(PROTOCOL_MATCHMAKING);
            cPacket.SetSecondClass(PROTOCOL_CHCONNECT_RESULT);
            cPacket.CopyToUserDataArea(tChConncetResult);
            CServer.SendMessage(cContext, cPacket);

#if DEBUG
            CServerLog.GetLogger().packet(
                "[CHCONNECT] result = {0}, channel = {1}",
                tChConncetResult.eResult, tChConncetResult.nChannelID);
#endif

            if (tChConncetResult.eResult == CHCONNECTRESULT.CHCONNECT_SUCCESS)
            {
                SendChangeChannelUserList(CHANNELUSER.CHANNELUSER_ADD, cContext);
                CAutoEvent.GetInstance().SendChannelRolling(cContext);
            }
        }
    }
}