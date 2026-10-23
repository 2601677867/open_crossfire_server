using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Formatters.Binary;
using cf_gamesrv.Inventory;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Log;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Tests
{
    public class CServerInvenTest : CTest
    {
        private ITEM_INST CreateEmptyProtoItemInstance(ITEM_TYPE eItemType)
        {
            return eItemType switch
            {
                ITEM_TYPE.IT_WEAPON => new WEAPONITEM_INST(),
                ITEM_TYPE.IT_DRESS => new DRESSITEM_INST(),
                ITEM_TYPE.IT_CHAR => new CHARITEM_INST(),
                ITEM_TYPE.IT_FUNC => new FUNCITEM_INST(),
                ITEM_TYPE.IT_SACK => new SACKITEM_INST(),
                _ => null
            };
        }
        
        public override unsafe void Perform()
        {
            const uint COUNT_PER_TYPE = 10;
            
            var cInven = new CServerInven();
            var cPacket = new CPacket();
            
            // sizeof(PROTO_INVEN_ITEM) is LENGTH_SOCKET_BUFFER + 8, so the block has to be
            // sized for the struct or the memset below runs past it.
            var ptPacketBuffer = Marshal.AllocHGlobal(sizeof(MM_PK.PROTO_INVEN_ITEM));
            NativeUtil.memset(ptPacketBuffer, 0, sizeof(MM_PK.PROTO_INVEN_ITEM));

            var ptProtoInvenItem = (MM_PK.PROTO_INVEN_ITEM*) ptPacketBuffer;

            var eItemType = ITEM_TYPE.IT_FUNC;

            ptProtoInvenItem->eType = eItemType;
            ptProtoInvenItem->dwCount = COUNT_PER_TYPE;
            for (var i = 0; i < COUNT_PER_TYPE; i++)
            {
                var itembase = CreateEmptyProtoItemInstance(eItemType);
                itembase.lInvenSrl = long.MaxValue - i;
                itembase.nCurrentGauge = P_SZ.MAX_ITEM_GAUGE;
                itembase.tItemTime = new ITEM_TIME();
                itembase.tItemTime.wYear = 2020;
                itembase.tItemTime.wMonth = 11;
                itembase.tItemTime.wDay = 30;
                itembase.tItemTime.wHour = 13;
                itembase.tItemTime.wMinute = 06;
                itembase.szItemCode = "I0021";
                
                Debug.Assert(cInven.AddItem(itembase) != null);
            }

            cInven.CopyItemInst(eItemType, ptProtoInvenItem->aInstBuffer, 0);
            
            cPacket.CopyToUserDataArea((IntPtr)ptProtoInvenItem, ptProtoInvenItem->GetSize());
            //Console.WriteLine(CServer.ByteArr2Hex(cPacket.GetData()));
            
            //cPacket.Clear();
            
            // 2nd time
            eItemType = ITEM_TYPE.IT_DRESS;
            ptProtoInvenItem->eType = eItemType;
            ptProtoInvenItem->dwCount = COUNT_PER_TYPE;
            for (var i = 0; i < COUNT_PER_TYPE; i++)
            {
                var itembase = CreateEmptyProtoItemInstance(eItemType);
                itembase.lInvenSrl = long.MaxValue - COUNT_PER_TYPE - i;
                itembase.nCurrentGauge = 1;
                itembase.tItemTime = new ITEM_TIME();
                itembase.tItemTime.wYear = 2021;
                itembase.tItemTime.wMonth = 11;
                itembase.tItemTime.wDay = 30;
                itembase.tItemTime.wHour = 13;
                itembase.tItemTime.wMinute = 06;
                itembase.szItemCode = "B0003";
                
                Debug.Assert(cInven.AddItem(itembase) != null);
            }
            
            cInven.CopyItemInst(eItemType, ptProtoInvenItem->aInstBuffer, 0);
            
            cPacket.CopyToUserDataArea((IntPtr)ptProtoInvenItem, ptProtoInvenItem->GetSize());
            Console.WriteLine(CServer.ByteArr2Hex(cPacket.GetPacketData()));
            
            //cPacket.Clear();
            
            Marshal.FreeHGlobal(ptPacketBuffer);
        }
    }
}