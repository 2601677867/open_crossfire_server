using Network.Protocol;
using Network.Server;

namespace cf_gms.Socket
{
    /// <summary>
    ///     Per-connection state, mirroring the GameMgmtServer.exe socket context (slot stride 0x88D4).
    ///     Offsets in comments are the original context offsets from the static analysis.
    /// </summary>
    public class CGmsUserContext : CUserTokenBase
    {
        /// <summary>0x00: pool slot index; this is the pktKey used everywhere in the protocol.</summary>
        public int ClientKey { get; set; }

        /// <summary>0x885C: remote IPv4 in network byte order (filled at accept from sockaddr_in).</summary>
        public uint ClientAddr { get; set; }

        /// <summary>0x8860: 0 = NO_SERVER, 1 = MM, 2 = GSM, 3 = AAS.</summary>
        public int ServerType { get; set; }

        /// <summary>0x8864: registered server id (u16).</summary>
        public short ServerID { get; set; }

        /// <summary>0x8868: room count reported by GSM.</summary>
        public int RoomCount { get; set; }

        /// <summary>0x886C: setting room count.</summary>
        public int SettingRoomCount { get; set; }

        /// <summary>0x8870: normal play room count.</summary>
        public int NormalPlayCount { get; set; }

        /// <summary>0x8874: AI play room count.</summary>
        public int AIPlayCount { get; set; }

        /// <summary>0x8878: wave play room count.</summary>
        public int WavePlayCount { get; set; }

        /// <summary>0x887C: reserved, cleared on register.</summary>
        public int Reserved7C { get; set; }

        /// <summary>0x8880: waiting for STARTING_GAME_RESULT flag.</summary>
        public int WaitStartingFlag { get; set; }

        /// <summary>0x8884: unix time (seconds) the waiting flag was set.</summary>
        public long WaitStartingTick { get; set; }

        /// <summary>0x8888: waiting for GAMESERVER release response flag.</summary>
        public int ReleaseFlag { get; set; }

        /// <summary>0x888C: unix time (seconds) the release flag was set.</summary>
        public long ReleaseTick { get; set; }

        /// <summary>0x8891: dotted IPv4 string.</summary>
        public string IpString { get; set; }

        /// <summary>0x88A4: heartbeat counter (incremented every 60 s, cleared by 3/0F/2/0E).</summary>
        public int HeartbeatCount { get; set; }

        public CGmsUserContext()
        {
            ServerID = -1;
            IpString = "";
        }

        public override IUserTokenBase CreateUserToken()
        {
            return new CGmsUserContext();
        }
    }
}
