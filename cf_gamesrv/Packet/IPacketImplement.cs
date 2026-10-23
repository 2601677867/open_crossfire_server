using cf_gamesrv.Socket;

namespace cf_gamesrv.Packet
{
    public interface IPacketImplement
    {
        void ProcessPacket(byte[] buff, CMMUserContext token);
    }
}