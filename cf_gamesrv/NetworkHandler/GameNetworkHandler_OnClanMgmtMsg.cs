using System;
using System.Runtime.InteropServices;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Server;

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

namespace cf_gamesrv.NetworkHandler
{
    public partial class CGameNetworkHandler
    {
        private static string OnClanMgmtMsg(CMMUserContext cContext, CPacket cPacket)
        {
            if (cPacket.GetSecondClass() != PROTOCOL_INGAME_CLAN_MANAGE) return "";
            
            switch (cPacket.GetThirdClass())
            {
                case CLANMGRSERVER_NEW_UNKNOWN1:
                {
                    var cPacketWriter = new CPacketWriter();
                    cPacketWriter.SetFirstClass(PROTOCOL_CLANMGMT);
                    cPacketWriter.SetSecondClass(PROTOCOL_INGAME_CLAN_MANAGE);
                    cPacketWriter.SetThirdClass(CLANMGRSERVER_NEW_UNKNOWN1_RESULT);
                    cPacketWriter.WriteInt(0);
                    cPacketWriter.WriteInt(NativeUtil.GetTimestamp());
                    cPacketWriter.WriteInt(0);
                    cPacketWriter.WriteInt(2);
                    CServer.SendMessage(cContext, cPacketWriter);
                    return "CLANMGRSERVER_NEW_UNKNOWN1";
                }
                case CLANMGRSERVER_NEW_UNKNOWN2:
                {
                    var cPacketWriter = new CPacketWriter();
                    cPacketWriter.SetFirstClass(PROTOCOL_CLANMGMT);
                    cPacketWriter.SetSecondClass(PROTOCOL_INGAME_CLAN_MANAGE);
                    cPacketWriter.SetThirdClass(CLANMGRSERVER_NEW_UNKNOWN2_RESULT);
                    cPacketWriter.WriteShort(0);
                    CServer.SendMessage(cContext, cPacketWriter);
                    return "CLANMGRSERVER_NEW_UNKNOWN2";
                }
                default:
                    return null;
            }
        }
    }
}