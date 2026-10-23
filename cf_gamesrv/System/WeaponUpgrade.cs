using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Socket;
using Commons;
using Network.Protocol;

namespace cf_gamesrv.System
{
    public class CWeaponUpgrade : CSingleton<CWeaponUpgrade>
    {
        public void LoadUserWeaponUpgradeInfo(CMMUserContext cContext)
        {
            var tItemInst = new WEAPONITEM_INST();
            tItemInst.szItemId = "2010131801";
            tItemInst.szItemCode = "C1329";
            tItemInst.lInvenSrl = cContext.CreateVirtualInvenSrl();
            
            tItemInst.tItemTime.wYear = 3000;
            tItemInst.tItemTime.wMonth = 12;
            tItemInst.tItemTime.wDay = 31;
            tItemInst.tItemTime.wHour = 23;
            tItemInst.tItemTime.wMinute = 59;

            tItemInst.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
            tItemInst.nCurrentGauge = 0;

            //cContext.cInven.AddItem(tItemInst);
        }
    }
}