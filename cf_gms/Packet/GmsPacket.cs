using System;

namespace cf_gms.Packet
{
    /// <summary>
    ///     Wire-level protocol constants for GameMgmtServer (1.0 framing).
    ///     Frame: 0xF1 | u16 len | First | Second | Third | body[len] | 0xF2, total = len + 7.
    /// </summary>
    internal static class CGmsProtocol
    {
        public const int HEADER_SIZE = 6;
        public const int OVERHEAD = 7;
        public const int MAX_BODY_SIZE = 0x43F9; // 0x407FC0 upper bound for the u16 body length

        // FirstClass
        public const byte FIRST_ZERO = 0x00; // encrypted wrapper, consumed silently
        public const byte FIRST_MATCHMAKING = 0x02; // MM <-> GMS
        public const byte FIRST_GAMESERVER = 0x03; // GSM <-> GMS
        public const byte FIRST_AAS = 0x04; // AAS register
        public const byte FIRST_ECHO = 0x05; // echo when ServerType == NO_SERVER

        // First = 2 (from/to MatchMaking server)
        public const byte MM_GAMESTART = 0x02;
        public const byte MM_STARTING_GAME_RESULT = 0x03; // GMS -> MM response
        public const byte MM_FINISHED_GAME = 0x04; // GMS -> MM response (to 3/06)
        public const byte MM_DESTROY_ROOM = 0x05;
        public const byte MM_UPDATE_CHARACTER_STAT_RESULT = 0x06; // GMS -> MM response (to 3/08)
        public const byte MM_GAMEJOIN = 0x09;
        public const byte MM_INSERT_CHARACTER_RESULT = 0x0A; // GMS -> MM response (to 3/0C)
        public const byte MM_USERDEAD = 0x0C;
        public const byte MM_IAMMMSERVER = 0x0D;
        public const byte MM_HEARTBEAT = 0x0E;
        public const byte MM_BAN_USER_RESULT = 0x10; // GMS -> MM response (to 3/10)
        public const byte MM_ROUND_COUNT_CHANGED_NTY = 0x11; // GMS -> MM response (to 3/12)
        public const byte MM_MAPLOADING_COMPLETE_NTY = 0x12; // GMS -> MM response (to 3/13)
        public const byte MM_AIGACHA_ITEM_INSERT = 0x13; // GMS -> MM response (to 3/16)
        public const byte MM_AIGACHA_RESULT = 0x14;
        public const byte MM_KICK_USER_RESULT = 0x15; // GMS -> MM response (to 3/18)

        // First = 3 (from/to GameServer Management / GSM)
        public const byte GSM_CONNECT = 0x00;
        public const byte GSM_GAMESTART = 0x04; // GMS -> GSM forward (from 2/02)
        public const byte GSM_STARTING_GAME_RESULT = 0x05;
        public const byte GSM_FINISHED_GAME = 0x06;
        public const byte GSM_DESTROY_ROOM = 0x07; // GMS -> GSM forward (from 2/05)
        public const byte GSM_UPDATE_CHARACTER_STAT = 0x08;
        public const byte GSM_ABNORMALLY_TERMINATED = 0x09;
        public const byte GSM_NEWLY_CREATED = 0x0A;
        public const byte GSM_GAMEJOIN = 0x0B; // GMS -> GSM forward (from 2/09)
        public const byte GSM_INSERT_CHARACTER_RESULT = 0x0C;
        public const byte GSM_USERDEAD = 0x0E; // GMS -> GSM forward (from 2/0C)
        public const byte GSM_HEARTBEAT = 0x0F;
        public const byte GSM_BAN_USER = 0x10;
        public const byte GSM_ROOM_COUNT_CHANGED = 0x11;
        public const byte GSM_ROUND_CHANGE_NTY = 0x12;
        public const byte GSM_MAPLOADING_COMPLETE_NTY = 0x13;
        public const byte GSM_INGAME_AIGACHA_ITEM_INSERT = 0x16;
        public const byte GSM_AIGACHA_RESULT = 0x17; // GMS -> GSM response (to 3/16? no: to 2/14 path)
        public const byte GSM_KICK_USER = 0x18;

        // ctx + 0x8860
        public const int SERVER_TYPE_NONE = 0;
        public const int SERVER_TYPE_MM = 1;
        public const int SERVER_TYPE_GSM = 2;
        public const int SERVER_TYPE_AAS = 3;

        // GameMgmtServer.cpp style limits
        public const int MAX_GSM_COUNT = 300;
        public const int MAX_MM_COUNT = 100;

        // RoundType used by the room-ratio selection (0x41F110)
        public const int ROUND_TYPE_AI = 0x0B;
        public const int ROUND_TYPE_WAVE = 0x0F;
    }

    /// <summary>
    ///     Parsed view of one wire frame. Body is a private copy of the len body bytes.
    /// </summary>
    public sealed class CGmsPacket
    {
        public byte[] Frame;

        public byte First;

        public byte Second;

        public byte Third;

        public byte[] Body;

        public int BodyLength => Body.Length;

        public int Total => Frame.Length;

        public uint ReadUInt32(int offset)
        {
            if (offset < 0 || offset + 4 > Body.Length) return 0;
            return BitConverter.ToUInt32(Body, offset);
        }

        public int ReadInt32(int offset)
        {
            return unchecked((int) ReadUInt32(offset));
        }

        public ushort ReadUInt16(int offset)
        {
            if (offset < 0 || offset + 2 > Body.Length) return 0;
            return BitConverter.ToUInt16(Body, offset);
        }

        public short ReadInt16(int offset)
        {
            return unchecked((short) ReadUInt16(offset));
        }

        public byte ReadByte(int offset)
        {
            if (offset < 0 || offset >= Body.Length) return 0;
            return Body[offset];
        }

        public bool HasBytes(int offset, int count)
        {
            return offset >= 0 && count >= 0 && offset + count <= Body.Length;
        }
    }
}
