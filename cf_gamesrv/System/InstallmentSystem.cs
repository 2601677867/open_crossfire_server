using System;
using System.Collections.Generic;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.PayLetter;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.System
{
    public class CInstallmentItemInfo
    {
        public CItemInfo cPermanenceItemInfo;
        public CItemInfo cPeriodItemInfo;
        
        public string szItemIDPermanence;
        public string szItemIDPeriod;

        public int[,] aInstallmentPrice;

        public CInstallmentItemInfo()
        {
            aInstallmentPrice = new int[P_SZ.MAX_INSTALMENT_PAY_COUNT, P_SZ.MAX_INSTALMENT_PAY_COUNT];
        }
    }

    public class CInstallmentUserWeaponInfo
    {
        public long lInvenSRL;
        public string szItemID;
        public int nTotalCount;
        public int nPaidCount;
    }

    public class CInstallmentUserInfo
    {
        private readonly List<CInstallmentUserWeaponInfo> m_lstInstallmentInfo;

        public CInstallmentUserInfo()
        {
            m_lstInstallmentInfo = new List<CInstallmentUserWeaponInfo>();
        }

        public bool Add(long lInvenSRL, string szItemID, int nTotalCount, int nPaidCount)
        {
            if (m_lstInstallmentInfo.Count >= 2) return false;
            
            m_lstInstallmentInfo.Add(new CInstallmentUserWeaponInfo
            {
                lInvenSRL = lInvenSRL,
                szItemID = szItemID,
                nTotalCount = nTotalCount,
                nPaidCount = nPaidCount
            });

            return true;
        }

        public int Count()
        {
            return m_lstInstallmentInfo.Count;
        }
        
        public CInstallmentUserWeaponInfo Find(string szItemID)
        {
            return m_lstInstallmentInfo.Find(x => x.szItemID == szItemID);
        }

        public void Remove(CInstallmentUserWeaponInfo info)
        {
            m_lstInstallmentInfo.Remove(info);
        }
    }
    
    public class CInstallmentSystem : CSingleton<CInstallmentSystem>
    {
        private readonly List<CInstallmentItemInfo> m_lstInstallmentItemInfo;

        public CInstallmentSystem()
        {
            m_lstInstallmentItemInfo = new List<CInstallmentItemInfo>();
        }

        private CInstallmentItemInfo GetInstallmentItemInfo(string szPermanenceItemID)
        {
            return m_lstInstallmentItemInfo.Find(x => x.szItemIDPermanence == szPermanenceItemID);
        }

        private void AddInstallmentItemInfo(string szItemIDPermanence, string szItemIDPeriod)
        {
            var cItemInfoPermanence = CItemSystem.GetInstance().GetInfoByID(szItemIDPermanence);
            if (cItemInfoPermanence == null)
            {
                CServerLog.GetLogger().error(
                    "installment load error : permanence item id {0} not exists item info!", 
                    szItemIDPermanence);
                return;
            }
            
            var cItemInfoPeriod = CItemSystem.GetInstance().GetInfoByID(szItemIDPeriod);
            if (cItemInfoPeriod == null)
            {
                CServerLog.GetLogger().error(
                    "installment load error : period item id {0} not exists item info!", 
                    szItemIDPermanence);
                return;
            }
            
            var cInfo = new CInstallmentItemInfo
            {
                cPermanenceItemInfo = cItemInfoPermanence,
                cPeriodItemInfo = cItemInfoPeriod,
                szItemIDPermanence = szItemIDPermanence,
                szItemIDPeriod = szItemIDPeriod
            };

            var cSaleInfo = cItemInfoPermanence.GetSaleInfo(szItemIDPermanence);
            if (cSaleInfo == null)
            {
                CServerLog.GetLogger().error(
                    "installment load error : permanence item id {0} not exists sale info!", 
                    szItemIDPermanence);
                return;
            }
            
            var nTotalPrice = cSaleInfo.nPrice;

            for (var i = 2; i <= P_SZ.MAX_INSTALMENT_PAY_COUNT; i++)
            {
                var nPrice = nTotalPrice / i;
                
                if (nTotalPrice % i != 0)
                {
                    nPrice -= nPrice % 10;
                }

                var nRemainPrice = nTotalPrice;
                for (var j = 0; j < i - 1; j++)
                {
                    cInfo.aInstallmentPrice[i - 1, j] = nPrice;
                    nRemainPrice -= nPrice;
                }
                
                cInfo.aInstallmentPrice[i - 1, i - 1] = nRemainPrice;
            }
            
            m_lstInstallmentItemInfo.Add(cInfo);
        }
        
        public bool Load()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_INSTALLMENT_ITEM_LIST, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var szItemIDPermanence = cParser.GetString(1);
                var szItemIDPeriod = cParser.GetString(2);

                AddInstallmentItemInfo(szItemIDPermanence, szItemIDPeriod);
            }

            return true;
        }
        
        private void SendBuyResult(CMMUserContext cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT eResult)
        {
            var tResult = new MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED();
            tResult.eResult = eResult;
            
            var cPacket = new CPacket();
            cPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_INSTALMENT_SYSTEM);
            cPacket.SetThirdClass(MM_PK.PROTOCOL_INSTALMENT_BUY_RESULT_FAILED);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }
        
        public bool ProcessBuy(CMMUserContext cContext, int nInstallmentCount, bool bInstallmentAll,
            string szItemID, int nItemIndex, short nLogType, long nInvenSRL)
        {
            var cInstallmentInfo = GetInstallmentItemInfo(szItemID);
            if (cInstallmentInfo == null)
            {
                // not installment item
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }

            if (nInstallmentCount < 2 || nInstallmentCount > P_SZ.MAX_INSTALMENT_PAY_COUNT)
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }
            
            var cInstallmentUserWeaponInfo = cContext.tStatInfo.cInstallmentInfo.Find(szItemID);
            // count == max && user info not exists (new item purchase and not extending installment item)
            if (cContext.tStatInfo.cInstallmentInfo.Count() == P_SZ.MAX_INSTALMENT_ITEM_COUNT &&
                cInstallmentUserWeaponInfo == null)
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.REACHED_MAX);
                return false;
            }

            // already exists info but user is not extending!!!
            if (cInstallmentUserWeaponInfo != null && nInvenSRL == -1)
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }
            
            // info not match!!!
            if (cInstallmentUserWeaponInfo != null && cInstallmentUserWeaponInfo.nTotalCount != nInstallmentCount)
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }

            // user cannot installment all while they do not even buy the first time!!!
            if (cInstallmentUserWeaponInfo == null && bInstallmentAll)
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }

            var szItemType = cInstallmentInfo.cPeriodItemInfo.GetItemTypeString();
            
            var nPaidCnt = 1;
            if (cInstallmentUserWeaponInfo != null)
            {
                nPaidCnt = cInstallmentUserWeaponInfo.nPaidCount + 1;
            }
            
            int nPrice;
            if (bInstallmentAll)
            {
                nPrice = 0;
                for (var i = nPaidCnt; i <= P_SZ.MAX_INSTALMENT_PAY_COUNT; i++)
                {
                    nPrice += cInstallmentInfo.aInstallmentPrice[nInstallmentCount - 1, i - 1];
                }
                
                nPaidCnt = cInstallmentUserWeaponInfo.nTotalCount;
            }
            else
            {
                nPrice = cInstallmentInfo.aInstallmentPrice[nInstallmentCount - 1, nPaidCnt - 1];
            }

            var tResult = new MM_PK.PROTO_INSTALMENT_BUY_RESULT();
            tResult.eResult = MM_PK.PROTO_INSTALMENT_BUY_RESULT.RESULT.FAIL;
            tResult.tInstalmentInfo.szItemID = szItemID;
            tResult.tInstalmentInfo.nTotalCount = nInstallmentCount;

            if (nPaidCnt == nInstallmentCount)
            {
                tResult.tPurchaseInfo.szItemID = cInstallmentInfo.szItemIDPermanence;
                tResult.tPurchaseInfo.nItemIndex = cInstallmentInfo.cPermanenceItemInfo.nIndex;
            }
            else
            {
                tResult.tPurchaseInfo.szItemID = cInstallmentInfo.szItemIDPeriod;
                tResult.tPurchaseInfo.nItemIndex = cInstallmentInfo.cPeriodItemInfo.nIndex;
            }

            var bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_BUY_INSTALLMENT_ITEM, out var cParser,
                cContext.tStatInfo.nUserID, nLogType.ToString("00"),
                tResult.tPurchaseInfo.szItemID, szItemType, "-", "-", 
                tResult.tInstalmentInfo.szItemID, nInstallmentCount, nPaidCnt,
                cContext.tStatInfo.bSpecialUser ? "Y" : "N", nInvenSRL);
            if (!bSuccess)
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }

            if (cParser.IsResultError())
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }

            tResult.eResult = MM_PK.PROTO_INSTALMENT_BUY_RESULT.RESULT.SUCCESS;
            tResult.tInstalmentInfo.lInvenSRL = nInvenSRL;

            if (cInstallmentInfo.cPeriodItemInfo.eType == ITEM_TYPE.IT_CHAR)
            {
                if (nInvenSRL < 0) tResult.tInstalmentInfo.lInvenSRL = 0;
                tResult.tPurchaseInfo.lInvenSRL = 0;
                var b1 = CItemSystem.CopyDefaultDressInvenSrl(cInstallmentInfo.cPeriodItemInfo.szItemId, cContext,
                    ref tResult.tPurchaseInfo.nDefaultDressInvenSrl);
                var b2 = CItemSystem.CopyDefaultFuncInvenSrl(cInstallmentInfo.cPeriodItemInfo.szItemId, cContext,
                    ref tResult.tPurchaseInfo.nDefaultFuncInvenSrl);

                if (!b1 || !b2)
                {
                    SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                    return false;
                }
            }
            else
            {
                if (nInvenSRL < 0) tResult.tInstalmentInfo.lInvenSRL = cParser.Result;
                tResult.tPurchaseInfo.lInvenSRL = cParser.Result;
            }

            // update server user installment info
            if (cInstallmentUserWeaponInfo == null)
            {
                if (!cContext.tStatInfo.cInstallmentInfo.Add(cParser.Result, szItemID, nInstallmentCount, nPaidCnt))
                {
                    SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                    return false;
                }
            }
            else
            {
                cInstallmentUserWeaponInfo.nPaidCount = nPaidCnt;
            }

            if (nPaidCnt == nInstallmentCount)
            {
                tResult.lInstallmentInvenSRL = nInvenSRL; // this would be the item to be removed in inventory
                cContext.tStatInfo.cInstallmentInfo.Remove(cInstallmentUserWeaponInfo);
            }
            
            tResult.tInstalmentInfo.nPaidCount = nPaidCnt;

            CServerLog.GetLogger().info("usn {0}, installment paid price {1}", cContext.tStatInfo.nUserID, nPrice);

            if (!CPayLetter.GetInstance().RequestDeductWW(cContext, nItemIndex, szItemID, nPrice, nLogType))
            {
                SendBuyResult(cContext, MM_PK.PROTO_INSTALMENT_BUY_RESULT_FAILED.RESULT.UNKNOWNERROR);
                return false;
            }
            
            cContext.tStatInfo.nCash -= nPrice;
            tResult.nRemainCash = cContext.tStatInfo.nCash;

            if (nPaidCnt == nInstallmentCount)
            {
                var cItem = cContext.cInven.GetItemBySrl(ITEM_TYPE.IT_WEAPON, tResult.lInstallmentInvenSRL);
                cContext.cInven.DeleteItem(ITEM_TYPE.IT_WEAPON, cItem.m_nInvenIndex);
            }

            cContext.cInven.BuyItem(
                tResult.tPurchaseInfo.szItemID,
                tResult.tPurchaseInfo.lInvenSRL,
                tResult.tPurchaseInfo.nDefaultDressInvenSrl,
                tResult.tPurchaseInfo.nDefaultFuncInvenSrl,
                tResult.tPurchaseInfo.nItemIndex,
                0,
                false);

            SEND_RESULT:
            var cPacket = new CPacket();
            cPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(MM_PK.PROTOCOL_INSTALMENT_SYSTEM);
            cPacket.SetThirdClass(MM_PK.PROTOCOL_INSTALMENT_BUY_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
            
            return true;
        }
    }
}