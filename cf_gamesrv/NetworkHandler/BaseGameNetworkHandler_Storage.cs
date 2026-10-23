using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Protocol;
using Network.ProtocolStruct;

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

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler
    {
        protected static bool CheckUserInventoryFull(CMMUserContext cContext, string szItemId, out bool bUnknownItem)
        {
            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
            if (cItemInfo == null || cItemInfo.eType == ITEM_TYPE.IT_NULL)
            {
                bUnknownItem = true;
                CServerLog.PrintPrimaryError("ERROR CheckUserInventoryFull({0}) unknown item", szItemId);
                return false;
            }

            bUnknownItem = false;
            if (cContext.cInven.GetItemCount(cItemInfo.eType) >= P_SZ.MAX_LIST_ITEM)
            {
                return true;
            }

            uint nTotalItemCount = 0;
            for (var i = 0; i < (int) ITEM_TYPE.MAX_ITEM_TYPE; i++)
            {
                nTotalItemCount += cContext.cInven.GetItemCount((ITEM_TYPE) i);
            }
            
            return nTotalItemCount >= P_SZ.MAX_ITEM - 1;
        }
    }
}