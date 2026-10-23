using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.ProtocolStruct;

namespace cf_gamesrv.System
{
    public class CVVIPAttachment : CSingleton<CVVIPAttachment>
    {
        public void LoadUserVVIPAttachmentFromDBServer(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_LOAD_USER_VVIP_ATTACHMENT_INFO, out var cParser,
                cContext.tStatInfo.nUserID);

            if (!bSuccess)
            {
                CServerLog.GetLogger().error(
                    "usn {0}, fail to load user vvip attachment info!!! db query failed",
                    cContext.tStatInfo.nUserID);
                return;
            }

            while (cParser.Peek())
            {
                var lTargetInvenSRL = cParser.GetLong(1);
                var lAttachInvenSRL = cParser.GetLong(2);

                var cFuncItem = (CFuncItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_FUNC, lAttachInvenSRL);
                if (cFuncItem == null)
                {
                    CServerDataManager.AExecuteGameQuery(
                        E_GDBGW_DEFS.QUERY_DELETE_USER_VVIP_ATTACHMENT_INFO, null, null,
                        cContext.tStatInfo.nUserID, lAttachInvenSRL);
                    continue;
                }

                var cWeaponItem = (CWeaponItem) cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, lTargetInvenSRL);
                if (cWeaponItem == null)
                {
                    CServerDataManager.AExecuteGameQuery(
                        E_GDBGW_DEFS.QUERY_DELETE_USER_VVIP_ATTACHMENT_INFO, null, null,
                        cContext.tStatInfo.nUserID, lAttachInvenSRL);
                    continue;
                }
                
                cFuncItem.GetSpecialData().AttachToTarget(lTargetInvenSRL);
            }
        }

        public void UpdateAttach()
        {
            
        }
    }
}