using cf_gamesrv.Inventory;
using cf_gamesrv.Inventory.Common;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Inven;

namespace cf_gamesrv.System
{
    public class CWaveMode : CSingleton<CWaveMode>
    {
        private static unsafe void CopyWaveCardSlots(ref short[] aSlots, ref PROTO_WAVECARD_INST tWaveCard)
        {
            for (var i = 0; i < P_SZ.MAX_WAVE_SLOT_COUNT; i++)
            {
                if (tWaveCard.aSlots[i] >= P_SZ.MAX_ITEM) continue;

                if (tWaveCard.aSlots[i] == -1)
                    aSlots[i] = 0;
                else
                    aSlots[i] = (short) CItemSystem.GetInstance().GetItemInfo(tWaveCard.aSlots[i]).GetExtraVal();
            }
        }
        
        public static void CopyToProtoChangeWaveCardInfo(
            ref WAVE_PK.PROTO_CHANGE_WAVE_CARD_INFO tProtoChangeWaveCardInfo, CFuncItem cFuncItem)
        {
            // improve: better to use reference
            var tWaveCardData = cFuncItem.GetSpecialData().GetWaveCardData();
            
            CopyWaveCardSlots(ref tProtoChangeWaveCardInfo.aSlotTypes, ref tWaveCardData);
            tProtoChangeWaveCardInfo.sWaveCardType = tWaveCardData.tWaveCardType;
            tProtoChangeWaveCardInfo.byEnchant = tWaveCardData.nWaveCardEnchant;
        }
        
        public byte GetWaveCardMaxLevel()
        {
            return 10;
        }
        
        public byte GetMaxWaveSlot()
        {
            return 10;
        }

        public void SetFuncItemUseOn(CMMUserContext cContext, int nFuncItemIndex)
        {
            var cFuncItem = (CFuncItem) cContext.cInven.GetItem(ITEM_TYPE.IT_FUNC, nFuncItemIndex);
            if (cFuncItem == null) return;
            if (!cFuncItem.GetSpecialData().IsWaveCard()) return;

            var tProtoSetMainWaveCardRet = new WAVE_PK.PROTO_SETMAINWAVECARD_RET();
            tProtoSetMainWaveCardRet.byResult = 0;
            tProtoSetMainWaveCardRet.nFuncItemIndex = nFuncItemIndex;

            CMainServer.GetNetworkManager().SendPacket(cContext, 
                WAVE_PK.PROTOCOL_WAVE_FIRST, WAVE_PK.PROTOCOL_MAIN_WAVE_CARD, WAVE_PK.PROTOCOL_SET_MAIN_WAVE_CARD_RET, 
                tProtoSetMainWaveCardRet);
            
            var tProtoRoomChangeMainWaveCard = new WAVE_PK.PROTO_ROOM_CHANGE_MAIN_WAVE_CARD();
            tProtoRoomChangeMainWaveCard.lUSN = cContext.tStatInfo.nUserID;
            CopyToProtoChangeWaveCardInfo(ref tProtoRoomChangeMainWaveCard.tChangeWaveCardInfo, cFuncItem);

            CMainServer.GetNetworkManager().BCastRoomLobbySend(cContext.nClientKey,
                cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                WAVE_PK.PROTOCOL_WAVE_FIRST, WAVE_PK.PROTOCOL_MAIN_WAVE_CARD, WAVE_PK.PROTOCOL_ROOM_CHANGE_MAIN_WAVE_CARD,
                tProtoRoomChangeMainWaveCard);

            cContext.tStatInfo.cMainWaveCard = cFuncItem;
        }
        
        public bool LoadInven(CServerInven cInven, long lUSN)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_LOAD_USER_WAVE_INVENTORY, out var cParser,
                lUSN);

            if (!bSuccess)
            {
                CServerLog.GetLogger().error("[CWaveMode::LoadInven] QUERY_LOAD_USER_WAVE_INVENTORY ExecuteQuery Fail");
                return false;
            }

            var lstFavorites = cInven.GetWaveFavoriteList();
            while (cParser.Peek())
            {
                var lInvenSrl = cParser.GetLong(1);
                
                var cItem = (CFuncItem) cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, lInvenSrl);
                if (cItem == null)
                {
                    CServerDataManager.AExecuteGameQuery(
                        E_GDBGW_DEFS.QUERY_REMOVE_USER_WAVE_INVENTORY_ITEM, 
                        null, null, lUSN, lInvenSrl);
                    continue;
                }
                
                if (!cItem.GetSpecialData().IsWaveCard()) continue;
                
                cItem.GetSpecialData().SetEnchant(cParser.GetByte(2));

                for (var i = 0; i < GetMaxWaveSlot(); i++)
                {
                    cItem.GetSpecialData().SetSlot((byte)i, cParser.GetInt(i + 3));
                }

                var nFavorite = cParser.GetInt(GetMaxWaveSlot() + 3);
                if (nFavorite == 1)
                {
                    cItem.GetSpecialData().SetFavorite(true);
                    lstFavorites.Add(lInvenSrl);
                }
            }

            return true;
        }
    }
}