
// Ring - OnBuyItem
var ring_packet = new CPacket(0x0a, 0x18, 0x03);
ring_packet.WriteInt(0);

ring_packet.WriteByte(0);
ring_packet.WriteLong(INVENTORY_SRL);
ring_packet.WriteInt(ItemIndex);

ring_packet.WriteByte(1);
ring_packet.WriteInt(2);
ring_packet.WriteInt(3);
ring_packet.WriteInt(4);
ring_packet.WriteInt(4);
ring_packet.WriteInt(3);
ring_packet.WriteInt(4);
ring_packet.WriteInt(4);
ring_packet.WriteInt(2);
ring_packet.WriteInt(5);

ring_packet.WriteByte(1);
ring_packet.WriteByte(1);
CServer.SendMessage(token, ring_packet);


// Announce MSG, from PMS, admin
//pPacket = new CPacket(0x04, 0x02, 0x00);
//pPacket.WriteString(CSharedVariable.sEventMemo, true);

// BROADMSG_SEND, req 02 04 00, this will popup
//pPacket = new CPacket(0x02, 0x05, 0x00);
//pPacket.WriteString(CSharedVariable.sEventMemo, true);

// MGMT_SP_NOTIFY, Buggy display ingame!!! use announce PMS instead
//pPacket = new CPacket(0x04, 0x06, 0x00);
//pPacket.WriteShort((short)CSharedVariable.sEventMemo.Length);
//pPacket.WriteString(CSharedVariable.sEventMemo, true);

// 04 08 00 MGMT_SP_ROLLING
// 04 0a 00 MGMT_SP_ROLLSTOP

//            // big megapone
//            var sender = "System";
//            var msg = "Hello!!!";
//            
//            pPacket = new CPacket(0x02, 0x0e, 0x00);
//            pPacket.WriteShort(1);
//            pPacket.WriteShort(1);
//            pPacket.WriteShort((short)msg.Length);
//            pPacket.WriteString(msg, 200);
//            pPacket.WriteString(sender, 13, true);
//            pPacket.WriteInt(2); // 2 = big, 1 = small
//            pPacket.WriteInt(0);
//            pPacket.WriteInt(0);
//            
//            foreach (var pToken in CSocketController.GetServer().GetSocket().GetClients())
//                if (pToken != null && pToken.iPlayer.nUSN != -1)
//                    CServer.SendMessage(pToken, pPacket);
            
// 0A 25 02 Data Structure (REQ 0a 25 01) (Size = 13 bytes)

__int16 v14; // [esp+0h] [ebp-10h]
char v15; // [esp+2h] [ebp-Eh]
int v16; // [esp+3h] [ebp-Dh]         // default = 789432 
int v17; // [esp+7h] [ebp-9h]         // default = 1507359
__int16 v18; // [esp+Bh] [ebp-5h]     // default = 59

// 0A 25 04 Data Structure (Size = 85 bytes)

char v12; // [esp+4h] [ebp-5Ch]          // Result
int v13; // [esp+5h] [ebp-5Bh]           // Count

int v14; // [esp+9h] [ebp-57h]
int v15; // [esp+Dh] [ebp-53h]       = 1 (default)
__int64 v16; // [esp+11h] [ebp-4Fh]
int v17; // [esp+19h] [ebp-47h]
int v18; // [esp+1Dh] [ebp-43h]      = 1 (default)
__int64 v19; // [esp+21h] [ebp-3Fh]
int v20; // [esp+29h] [ebp-37h]
int v21; // [esp+2Dh] [ebp-33h]      = 1 (default)
__int64 v22; // [esp+31h] [ebp-2Fh]
int v23; // [esp+39h] [ebp-27h]
int v24; // [esp+3Dh] [ebp-23h]      = 1 (default)
__int64 v25; // [esp+41h] [ebp-1Fh]
int v26; // [esp+49h] [ebp-17h]
int v27; // [esp+4Dh] [ebp-13h]      = 1 (default)
__int64 v28; // [esp+51h] [ebp-Fh]

// 0A 25 06 Data Structure (Max Size = 485 bytes)

char v17; // [esp+4h] [ebp-1ECh]     // Result
int v18; // [esp+5h] [ebp-1EBh]
char v19; // [esp+9h] [ebp-1E7h]
char v20; // [esp+11h] [ebp-1DFh]

// 0A 25 08 Data Structure (Max Size = 841 bytes)

__int16 v14; // [esp+Ch] [ebp-350h]  // Result
int v15; // [esp+Eh] [ebp-34Eh]      // Count
char v16; // [esp+12h] [ebp-34Ah]    // 167 bytes * 5

// 0A 25 0A Data Structure (Size = 169 bytes)

__int16 v67; // [esp+C0h] [ebp-B0h] // Result, Special = 6!!!
char v68; // [esp+C2h] [ebp-AEh]    // 167 bytes

// 0A 25 0B Data Structure (Size = 3 bytes)

__int16 v18; // [esp+8h] [ebp-4h]   // Result
char v19; // [esp+Ah] [ebp-2h]