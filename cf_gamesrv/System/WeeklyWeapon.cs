using System;
using System.Collections.Generic;
using cf_gamesrv.Inventory.Item;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.System
{
    public class CWeeklyWeapon : CSingleton<CWeeklyWeapon>
    {
        public class WEEKLY_WEAPON_SERVER
        {
            public CWeeklyWeaponInfo cInfo;
            public int iBoxSrl;
            public long lClientInvenSrl;
            public long lSrl;
            public bool bTransferred;
        }
        
        public class CWeeklyWeaponInfo
        {
            public CItemInfo cItemInfo;
            public int nGachaType;
            public int nPrice;
            public int nMinProb;
            public int nMaxProb;
        }

        private const DayOfWeek WEEKLY_WEAPON_RESET_DAY = DayOfWeek.Monday;
        private const int WEEKLY_WEAPON_RESET_HOUR = 6;
        
        private DateTime m_dtNextResetTime;
        private DateTime m_dtLastResetTime;
        private bool m_bResetDay;
        private readonly MM_PK.WEEKLY_WEAPON_TYPE[] m_aWeeklyWeaponTypeInfos =
            new MM_PK.WEEKLY_WEAPON_TYPE[P_SZ.MAX_WEEKLY_WEAPON_COUNT];
        private readonly Dictionary<int, List<CWeeklyWeaponInfo>> m_dicWeeklyWeaponInfos =
            new Dictionary<int, List<CWeeklyWeaponInfo>>();

        public int GetNextArrivalTime()
        {
            return (int) (m_dtNextResetTime - DateTime.Now).TotalSeconds;
        }

        private void SetNextResetDateTime()
        {
            m_dtNextResetTime = new DateTime(
                DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day,
                WEEKLY_WEAPON_RESET_HOUR, 0, 0);

            do 
                m_dtNextResetTime = m_dtNextResetTime.AddDays(1);
            while (m_dtNextResetTime.DayOfWeek != WEEKLY_WEAPON_RESET_DAY);
        }
        
        private void SetLastResetDateTime()
        {
            m_dtLastResetTime = new DateTime(
                DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day,
                WEEKLY_WEAPON_RESET_HOUR, 0, 0);

            do
            {
                m_dtLastResetTime = m_dtLastResetTime.AddDays(-1);
            } while (m_dtLastResetTime.DayOfWeek != WEEKLY_WEAPON_RESET_DAY);
        }

        public MM_PK.WEEKLY_WEAPON_TYPE[] GetWeeklyWeaponTypeInfos()
        {
            return m_aWeeklyWeaponTypeInfos;
        }
        
        private bool LoadWeeklyWeaponBoxTypeInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_WEEKLY_WEAPON_BOX_TYPE_INFO, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var id = cParser.GetInt(1);
                if (id < 0 || id >= P_SZ.MAX_WEEKLY_WEAPON_COUNT)
                {
                    CServerLog.GetLogger().error("LoadWeeklyWeaponBoxTypeInfo - id exceeds MAX_WEEKLY_WEAPON_COUNT!");
                    CServerLog.LogWeeklyWeapon("LoadWeeklyWeaponBoxTypeInfo failed");
                    return false;
                }
                
                m_aWeeklyWeaponTypeInfos[id].iPosition = cParser.GetInt(2);
                m_aWeeklyWeaponTypeInfos[id].byGachaType = cParser.GetByte(3);
            }

            return true;
        }
        
        private bool LoadWeeklyWeaponInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_WEEKLY_WEAPON_INFO, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var szItemCode = cParser.GetString(1);
                var iGachaType = cParser.GetInt(2);
                var nPrice = cParser.GetInt(3);
                var nPrizeRate = cParser.GetInt(4);

                if (!m_dicWeeklyWeaponInfos.ContainsKey(iGachaType))
                    m_dicWeeklyWeaponInfos.Add(iGachaType, new List<CWeeklyWeaponInfo>());
                
                var cItemInfo = CItemSystem.GetInstance().GetInfoByCode(szItemCode);
                if (cItemInfo == null)
                {
                    CServerLog.LogWeeklyWeapon("LoadWeeklyWeaponInfo fail - cannot get item info!");
                    return false;
                }

                var nMinProb = 1;
                var nMaxProb = nPrizeRate;
                if (m_dicWeeklyWeaponInfos[iGachaType].Count > 0)
                {
                    nMinProb = m_dicWeeklyWeaponInfos[iGachaType][m_dicWeeklyWeaponInfos[iGachaType].Count - 1].nMaxProb;
                    nMaxProb += m_dicWeeklyWeaponInfos[iGachaType][m_dicWeeklyWeaponInfos[iGachaType].Count - 1].nMaxProb;
                }
                
                m_dicWeeklyWeaponInfos[iGachaType].Add(new CWeeklyWeaponInfo
                {
                    cItemInfo = cItemInfo,
                    nGachaType = iGachaType,
                    nPrice = nPrice,
                    nMinProb = nMinProb,
                    nMaxProb = nMaxProb
                });
            }
            
            return true;
        }

        public bool Init()
        {
            if (!LoadWeeklyWeaponBoxTypeInfo()) return false;
            if (!LoadWeeklyWeaponInfo()) return false;

            SetNextResetDateTime();
            SetLastResetDateTime();

            CServerLog.LogWeeklyWeapon("next arrive time: {0}", GetNextArrivalTime());
            CServerLog.LogWeeklyWeapon("last reset time: {0}", m_dtLastResetTime);
            
            return true;
        }

        public bool LoadUserWeeklyWeaponInfo(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                QUERY_LOAD_USER_WEEKLY_WEAPON, out var cParser,
                cContext.tStatInfo.nUserID);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                // BOX_SRL -> (INVENTORY_SRL, ITEM_CODE)
                var iBoxSrl = cParser.GetInt(1);
                if (iBoxSrl < 0 || iBoxSrl > P_SZ.MAX_WEEKLY_WEAPON_COUNT)
                {
                    CServerLog.LogWeeklyWeapon(
                        "LoadUserWeeklyWeaponInfo failed - iBoxSrl {0} exceeds MAX_WEEKLY_WEAPON_COUNT!", iBoxSrl);
                    return false;
                }

                var lSrl = cParser.GetLong(2);
                var szItemCode = cParser.GetString(3);
                var szEffEndDate = cParser.GetString(4);
                var szFuncUseYN = cParser.GetString(5);
                var nSackSrl = cParser.GetInt(6);
                var nGachaType = cParser.GetInt(7);
                var nTransferred = cParser.GetInt(8);

                var cWeeklyWeaponInfo = m_dicWeeklyWeaponInfos[nGachaType].Find(x => x.cItemInfo.szItemCode == szItemCode);
                if (cWeeklyWeaponInfo == null)
                {
                    CServerLog.LogWeeklyWeapon(
                        "LoadUserWeeklyWeaponInfo failed - cannot find weekly weapon info! szItemCode {0}", szItemCode);
                    return false;
                }

                if (nTransferred == 1)
                {
                    cContext.tStatInfo.lstWeeklyWeapons.Add(
                        new WEEKLY_WEAPON_SERVER
                        {
                            cInfo = cWeeklyWeaponInfo,
                            iBoxSrl = iBoxSrl,
                            lClientInvenSrl = -1,
                            lSrl = lSrl,
                            bTransferred = true
                        });
                }
                else
                {
                    var lInvenSrl = cContext.CreateVirtualInvenSrl();
                    
                    cContext.tStatInfo.lstWeeklyWeapons.Add(
                        new WEEKLY_WEAPON_SERVER
                        {
                            cInfo = cWeeklyWeaponInfo,
                            iBoxSrl = iBoxSrl,
                            lClientInvenSrl = lInvenSrl,
                            lSrl = lSrl
                        });
                    
                    var tItemInst = cContext.cInven.CreateAddItemInstance(cWeeklyWeaponInfo.cItemInfo.eType);
                    if (cWeeklyWeaponInfo.cItemInfo.eType == ITEM_TYPE.IT_FUNC)
                    {
                        ((FUNCITEM_INST) tItemInst).bFuncUse = szFuncUseYN == "Y";
                    }
                    tItemInst.szItemId = cWeeklyWeaponInfo.cItemInfo.szItemId;
                    tItemInst.szItemCode = szItemCode;
                    tItemInst.lInvenSrl = lInvenSrl;
                    CSharedMethod.CopyToItemTime(szEffEndDate, ref tItemInst.tItemTime);
                    tItemInst.nGaugeBar = P_SZ.MAX_ITEM_GAUGE;
                    tItemInst.nCurrentGauge = 0;
                    tItemInst.bWeeklyWeapon = true;
                    var cItem = cContext.cInven.AddItem(tItemInst);
                
                    // TODO: BagSet here
                    var cSack = cContext.cInven.GetSack(nSackSrl);
                    if (cSack != null && cSack.IsEnabled() && cWeeklyWeaponInfo.cItemInfo.eType == ITEM_TYPE.IT_WEAPON)
                    {
                        cSack.PutInWeapon((CWeaponItem) cItem);
                    }
                }
            }

            return true;
        }

        private CWeeklyWeaponInfo GetRandomWeapon(int iGachaType)
        {
            if (!m_dicWeeklyWeaponInfos.ContainsKey(iGachaType))
            {
                CServerLog.LogWeeklyWeapon(
                    "GetRandomWeapon failed! iGachaType {0}",
                    iGachaType);
                return null;
            }

            if (m_dicWeeklyWeaponInfos[iGachaType].Count == 0)
            {
                CServerLog.LogWeeklyWeapon(
                    "GetRandomWeapon failed! no random weapon! iGachaType {0}", 
                    iGachaType);
                return null;
            }

            var randomValue = CRandomUtil.GetRandomNumber() % 10001 + 1;
            if (randomValue >= 10000) randomValue = 10000;
            if (randomValue < 1) randomValue = 1;
            
            for (var i = 0; i < m_dicWeeklyWeaponInfos[iGachaType].Count; i++)
            {
                var nMin = m_dicWeeklyWeaponInfos[iGachaType][i].nMinProb;
                var nMax = m_dicWeeklyWeaponInfos[iGachaType][i].nMaxProb;
                
                if (randomValue >= nMin && randomValue <= nMax)
                {
                    return m_dicWeeklyWeaponInfos[iGachaType][i];
                }
            }

            CServerLog.LogWeeklyWeapon("CWeeklyWeapon::GetRandomWeapon() {0}", randomValue);
            return null;

            //var iRandomIndex = CRandomUtil.GetRandomNumber() % m_dicWeeklyWeaponInfos[iGachaType].Count;
            //return m_dicWeeklyWeaponInfos[iGachaType][iRandomIndex];
        }

        public bool CheckBoxSrl(int iBoxSrl)
        {
            if (iBoxSrl < 0 || iBoxSrl >= P_SZ.MAX_WEEKLY_WEAPON_COUNT)
            {
                CServerLog.LogWeeklyWeapon(
                    "CheckBoxSrl: invalid iBoxSrl {0}", 
                    iBoxSrl);
                return false;
            }

            return true;
        }

        public bool CanBoxBeOpen(int iBoxSrl)
        {
            return m_aWeeklyWeaponTypeInfos[iBoxSrl].byGachaType != 0;
        }

        public bool IsGachaTypeItem(int iBoxSrl)
        {
            return m_aWeeklyWeaponTypeInfos[iBoxSrl].byGachaType == 8 ||
                   m_aWeeklyWeaponTypeInfos[iBoxSrl].byGachaType == 9 ||
                   m_aWeeklyWeaponTypeInfos[iBoxSrl].byGachaType == 10;
        }

        public CWeeklyWeaponInfo GetRandomWeaponByBoxSrl(int iBoxSrl)
        {
            if (iBoxSrl < 0 || iBoxSrl >= P_SZ.MAX_WEEKLY_WEAPON_COUNT)
            {
                CServerLog.LogWeeklyWeapon(
                    "GetRandomWeaponByBoxSrl failed! box srl exceeds MAX_WEEKLY_WEAPON_COUNT! iBoxSrl {0}", 
                    iBoxSrl);
                return null;
            }
            
            return GetRandomWeapon(m_aWeeklyWeaponTypeInfos[iBoxSrl].byGachaType);
        }

        public bool CheckOpenTime()
        {
            // player cannot open during 1 hr period before box arrival
            return !(DateTime.Now.DayOfWeek == WEEKLY_WEAPON_RESET_DAY &&
                     DateTime.Now.Hour >= WEEKLY_WEAPON_RESET_HOUR - 1 && 
                     DateTime.Now.Hour <= WEEKLY_WEAPON_RESET_HOUR);
        }
        
        public bool GiveWeeklyWeapon(CMMUserContext cContext, int iBoxSrl, CWeeklyWeaponInfo cWeeklyWeaponInfo,
            out long lInvenSrl, out DateTime dtExpire)
        {
            lInvenSrl = -1;
            dtExpire = m_dtNextResetTime;
            
            if (iBoxSrl < 0 || iBoxSrl >= P_SZ.MAX_WEEKLY_WEAPON_COUNT)
            {
                CServerLog.LogWeeklyWeapon(
                    "GiveWeeklyWeapon failed! box srl exceeds MAX_WEEKLY_WEAPON_COUNT! iBoxSrl {0}", 
                    iBoxSrl);
                return false;
            }
            
            if (IsGachaTypeItem(iBoxSrl))
            {
                // For items, give only 1 day
                dtExpire = DateTime.Now.AddDays(1);
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_GIVE_WEEKLY_WEAPON, out var cParser,
                cContext.tStatInfo.nUserID, iBoxSrl, cWeeklyWeaponInfo.nGachaType, cWeeklyWeaponInfo.cItemInfo.szItemId,
                dtExpire.ToString("yyyyMMddHHmmss"));

            if (!bSuccess)
            {
                CServerLog.LogWeeklyWeapon("GiveWeeklyWeapon DBFailed");
                return false;
            }
            
            if (cParser.IsResultError())
            {
                CServerLog.LogWeeklyWeapon("GiveWeeklyWeapon DBFailed: nSPErr {0}", cParser.Result);
                return false;
            }

            lInvenSrl = cContext.CreateVirtualInvenSrl();
            
            cContext.tStatInfo.lstWeeklyWeapons.Add(new WEEKLY_WEAPON_SERVER
            {
                cInfo = cWeeklyWeaponInfo,
                iBoxSrl = iBoxSrl,
                lClientInvenSrl = lInvenSrl,
                lSrl = cParser.Result
            });

            return true;
        }

        public bool CheckReset(DateTime dtPast)
        {
            return dtPast < m_dtLastResetTime;
        }

        public void RemoveUserWeeklyWeapons(CMMUserContext cContext)
        {
            CServerDataManager.ExecuteGameQuery(
                QUERY_DELETE_USER_WEEKLY_WEAPON, out _,
                cContext.tStatInfo.nUserID);
            
            cContext.tStatInfo.lstWeeklyWeapons.Clear();
        }
        
        public void SetUserDBLastResetTime(long lUSN)
        {
            CServerDataManager.ExecuteGameQuery(
                QUERY_SET_USER_LAST_WEEKLY_WEAPON_RESET_TIME, out _,
                DateTime.Now.ToString("yyyyMMddHHmmss"),
                lUSN);
        }

        private void ResetAllUserWeeklyWeaponStatus()
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_WEEKLY_WEAPON);
            cPacket.SetThirdClass(MM_PK.PROTOCOL_WEEKLY_WEAPON_ARRIVED_NTY);
            
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var cContext = (CMMUserContext) userTokenBase;
                if (cContext.tStatInfo.nUserID != -1)
                {
                    RemoveUserWeeklyWeapons(cContext);
                    CServer.SendMessage(cContext, cPacket);
                }
            }
        }

        public void OnNewDayStarts()
        {
            SetNextResetDateTime();
            SetLastResetDateTime();

            if (DateTime.Now.DayOfWeek == WEEKLY_WEAPON_RESET_DAY)
                m_bResetDay = true;
        }

        public void CheckNewBoxArrival()
        {
            if (m_bResetDay && DateTime.Now.Hour == WEEKLY_WEAPON_RESET_HOUR)
            {
                CServerLog.LogWeeklyWeapon("new box arrival - remove all weekly weapons");
                ResetAllUserWeeklyWeaponStatus();
                m_bResetDay = false;
            }
        }
        
        public string OnPacket(CMMUserContext cContext, CPacket cPacket)
        {
            switch (cPacket.GetThirdClass())
            {
                case MM_PK.PROTOCOL_REQUEST_WEEKLY_WEAPON_INFO:
                    CGameNetworkHandler.OnRequestWeeklyWeaponInfo(cContext, cPacket);
                    return "REQUEST_WEEKLY_WEAPON_INFO";
                case MM_PK.PROTOCOL_REQUEST_WEEKLY_WEAPON_BOX_OPEN:
                    CGameNetworkHandler.OnRequestWeeklyWeaponBoxOpen(cContext, cPacket);
                    return "REQUEST_WEEKLY_WEAPON_BOX_OPEN";
                case MM_PK.PROTOCOL_REQUEST_WEEKLY_WEAPON_BOX_OPEN_ALL:
                    CGameNetworkHandler.OnRequestWeeklyWeaponBoxOpenAll(cContext, cPacket);
                    return "REQUEST_WEEKLY_WEAPON_BOX_OPEN_ALL";
                case MM_PK.PROTOCOL_REQUEST_WEEKLY_WEAPON_EXTEND:
                    CGameNetworkHandler.OnRequestWeeklyWeaponExtend(cContext, cPacket);
                    return "REQUEST_WEEKLY_WEAPON_EXTEND";
                default:
                    CServerLog.LogWeeklyWeapon(
                        "[CWeeklyWeapon::OnPacket] invalid client packet, third class = {0}",
                        cPacket.GetThirdClass());
                    return "";
            }
        }
    }
}