using System;

namespace cf_gamesrv.Packet
{
    [AttributeUsage(AttributeTargets.Class)]
    public class PacketImpl : Attribute
    {
        public PacketImpl(byte nFirst, byte nSecond, byte nThird, byte nServerType = 0)
        {
            m_nFirst = nFirst;
            m_nSecond = nSecond;
            m_nThird = nThird;
            m_nServerType = nServerType;
        }

        public byte m_nFirst { get; }
        public byte m_nSecond { get; }
        public byte m_nThird { get; }
        public byte m_nServerType { get; }
    }
}