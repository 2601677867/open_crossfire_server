using System.Collections.Generic;
using cf_gamesrv.Manager;
using cf_gamesrv.Packet;
using Network.Client;
using Network.Server;

namespace cf_gamesrv.Util
{
    internal static class CSharedVariable
    {
        public const short CH_MAX_ROOM_COUNT = 50;
        public static Channel[] Channels;

        public static readonly Dictionary<LogicPacketFilter, IPacketImplement> PacketInstances = new Dictionary<LogicPacketFilter, IPacketImplement>();

        public struct LogicPacketFilter
        {
            public byte ServerType { get; set; }
            public uint Header { get; set; }
        }

        public struct Channel
        {
            public volatile int m_nCurrentPlayer;
            public volatile int m_nMaxPlayer;

            public string m_sPassword;
            public bool m_bBanVVIP;
            public string m_sChannelDisplayName;
            
            public readonly object m_pRoomOpLock;
            public readonly CRoom[] Rooms;

            public readonly List<IUserTokenBase> Players;

            public Channel(short _max)
            {
                m_nCurrentPlayer = 0;
                m_nMaxPlayer = _max;
                m_pRoomOpLock = new object();
                //__Rooms = new Room[CH_MAX_ROOM_COUNT];
                Rooms = new CRoom[CH_MAX_ROOM_COUNT];

                for (var i = 0; i < CH_MAX_ROOM_COUNT; i ++)
                {
                    Rooms[i] = new CRoom();
                }

                m_bBanVVIP = false;
                m_sPassword = "";
                m_sChannelDisplayName = "";
                Players = new List<IUserTokenBase>();
            }
        }
    }
}