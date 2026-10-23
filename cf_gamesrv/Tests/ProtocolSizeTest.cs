using System;
using System.Runtime.InteropServices;
using cf_gamesrv.Log;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;

using static Network.Protocol.MM_PK;

namespace cf_gamesrv.Tests
{
    public class CProtocolSizeTest : CTest
    {
        public override void Perform()
        {
            int nSize;
            
            nSize = Marshal.SizeOf<PROTO_SLOTINFO>();
            if (nSize != 700)
                AutoLog.LogError("PROTO_SLOTINFO size error!!!");
            
            nSize = Marshal.SizeOf<PROTO_CHANGE_CHANNELUSER_LIST>();
            if (nSize != 122)
                AutoLog.LogError("PROTO_CHANGE_CHANNELUSER_LIST size error!!!");
            
            nSize = Marshal.SizeOf<PROTO_MM_CHANGE_CHANNELROOM_LIST>();
            if (nSize != 258)
                AutoLog.LogError("PROTO_MM_CHANGE_CHANNELROOM_LIST size error!!!");
            
            nSize = Marshal.SizeOf<PROTO_CHANGE_USERLIST>();
            if (nSize != 759)
                AutoLog.LogError("PROTO_CHANGE_USERLIST size error!!! nSize {0}", nSize);
        }
    }
}