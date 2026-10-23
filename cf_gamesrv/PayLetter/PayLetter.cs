using System;
using System.Threading;
using cf_gamesrv.Config;
using cf_gamesrv.Inventory.ItemInfo;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Commons;
using Commons.Log;
using Commons.Native;
using Network.Client;
using Network.Packet;
using Network.Protocol;

namespace cf_gamesrv.PayLetter
{
    internal class CPayLetter : CSingleton<CPayLetter>
    {
        private CGameServerClient m_client;
        private bool m_bStopped;
        private Thread m_tBillingHandler;
        private int m_dwSequence;

        public void Init()
        {
            m_dwSequence = 0;
            
            m_client = new CGameServerClient(CServerConfig.GetBillingAddr(), 
                CServerConfig.GetBillingPort(), CServerConfig.GetBillingTimeout());
            m_client.ReceiveClientDataEvent += CPayLetterNetworkHandler.OnNetworkMsg;
            
            CServerLog.PrintBillingLog("::Initialize() - Create Succece!! iocp_post_handle [{0}]", m_client.GetHandle());
        }

        public bool RequestBalance(CMMUserContext cContext)
        {
            if (!m_client.IsRunning())
            {
                CServerLog.PrintBillingLog("::RequestBalance() - FAIL tcp_session is Not Open");
                return false;
            }
            
            var tReqCash = new BILLING_PK.PROTO_BILLING_GET_CASH();
            tReqCash.tBillingBase.dwSeq = Interlocked.Increment(ref m_dwSequence);
            tReqCash.lUSN = cContext.tStatInfo.nUserID;
            tReqCash.szUserID = cContext.tStatInfo.szName;
            tReqCash.nClientKey = cContext.nClientKey;
            
            CServerLog.PrintBillingLog(
                "::RequestBalance() | usn[{0}], req_key[{1}]",
                tReqCash.lUSN, tReqCash.tBillingBase.dwSeq);
            
            return SendToBilling(BILLING_PK.PROTOCOL_PAYLETTER_GETMONEY, tReqCash);
        }
        
        public bool OnGetCash_PayLetter(CMMUserContext cContext)
        {
            var tReqCash = new BILLING_PK.PROTO_BILLING_GET_CASH();
            tReqCash.tBillingBase.dwSeq = Interlocked.Increment(ref m_dwSequence);
            tReqCash.lUSN = cContext.tStatInfo.nUserID;
            tReqCash.szUserID = cContext.tStatInfo.szName;
            tReqCash.nClientKey = cContext.nClientKey;
            
            var bSuccess = SendToBilling(BILLING_PK.PROTOCOL_PAYLETTER_GETMONEY, tReqCash);
            if (!bSuccess)
            {
                CServerLog.PrintBillingLog(
                    "::OnGetCash_PayLetter() disconnect | ERR | usn[{0}], req_key[{1}]",
                    tReqCash.lUSN, tReqCash.tBillingBase.dwSeq);
                return false;
            }

            return true;
        }

        public bool OnRollbackCash_PayLetter(long lUSN, int nClientKey, string szUserID, 
            string szChargeNo, string szItemId, int nPrice, int nNowCash)
        {
            var tRollback = new BILLING_PK.PROTO_BILLING_ROLLBACK_CASH();
            tRollback.tBillingBase.dwSeq = Interlocked.Increment(ref m_dwSequence);
            tRollback.lUSN = lUSN;
            tRollback.nClientKey = nClientKey;
            tRollback.szUserID = szUserID;
            tRollback.szChargeNo = szChargeNo;
            tRollback.nAmount = nPrice;
            
            var bSuccess = SendToBilling(BILLING_PK.PROTOCOL_PAYLETTER_ROLLBACK, tRollback);
            if (!bSuccess)
            {
                CServerLog.PrintBillingLog(
                    "::OnRollbackCash_PayLetter() | ERR | {0} | {1} | {2} | {3} | {4} | {5} | " +
                    "usn, userId, chargeNo, itemid, price, nowCash",
                    lUSN, szUserID, szChargeNo, szItemId, nPrice, nNowCash);
                return false;
            }

            CServerLog.PrintBillingLog(
                "::OnRollbackCash_PayLetter() | SUCC | {0} | {1} | {2} | {3} | {4} | {5} | " +
                "usn, userId, chargeNo, itemid, price, nowCash",
                lUSN, szUserID, szChargeNo, szItemId, nPrice, nNowCash);
            return true;
        }

        public bool RequestDeduct_BuyLeagueReward()
        {
            // TODO
            return false;
        }

        public bool RequestDeductGift(CMMUserContext cContext, string szItemId, int nPrice)
        {
            if (cContext == null) return false;
            
            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
            if (cItemInfo == null) return false;

            var tBuyItem = new BILLING_PK.PROTO_BILLING_BUYITEM();
            tBuyItem.tBillingBase.dwSeq = Interlocked.Increment(ref m_dwSequence);
            tBuyItem.nItemIndex = cItemInfo.nIndex;
            tBuyItem.nLevel = cContext.tStatInfo.nLevel;
            tBuyItem.nPrice = nPrice;
            tBuyItem.szItemId = szItemId;
            tBuyItem.szItemName = cItemInfo.szName;
            tBuyItem.lUSN = cContext.tStatInfo.nUserID;
            tBuyItem.szUserID = cContext.tStatInfo.szName;
            tBuyItem.nClientKey = cContext.nClientKey;
            tBuyItem.dwClientAddr = NativeUtil.inet_addr(cContext.IPAddress.ToString());
            tBuyItem.bItemPeriodContinue = false;
            tBuyItem.dwBuyTime = 0;
            tBuyItem.nLogType = 12;
            tBuyItem.nInvenSRL = -1;

            var bSuccess = SendToBilling(BILLING_PK.PROTOCOL_PAYLETTER_BUYITEM, tBuyItem);
            if (!bSuccess)
            {
                CServerLog.PrintBillingLog(
                    "::RequestDeductGift() | ERR | {0} | {1} | {2} | usn, itemid, price, Key({3})",
                    tBuyItem.lUSN, tBuyItem.szItemId, tBuyItem.nPrice, tBuyItem.tBillingBase.dwSeq);
                return false;
            }
            
            return true;
        }
        
        public bool RequestDeduct(CMMUserContext cContext, ref MM_PK.PROTO_BUY_ITEM tProtoBuyItem, 
            int nIndex, int nPrice, bool bItemPeriodContinue, short nLogType)
        {
            if (cContext == null) return false;
            
            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(tProtoBuyItem.aItemID[nIndex].szItemID);
            if (cItemInfo == null) return false;
            
            var tBuyItem = new BILLING_PK.PROTO_BILLING_BUYITEM();
            tBuyItem.tBillingBase.dwSeq = Interlocked.Increment(ref m_dwSequence);
            tBuyItem.nItemIndex = tProtoBuyItem.nItemIndex[nIndex];
            tBuyItem.nLevel = cContext.tStatInfo.nLevel;
            tBuyItem.nPrice = nPrice;
            tBuyItem.szItemId = tProtoBuyItem.aItemID[nIndex].szItemID;
            tBuyItem.szItemName = cItemInfo.szName;
            tBuyItem.lUSN = cContext.tStatInfo.nUserID;
            tBuyItem.szUserID = cContext.tStatInfo.szName;
            tBuyItem.nClientKey = cContext.nClientKey;
            tBuyItem.dwClientAddr = NativeUtil.inet_addr(cContext.IPAddress.ToString());
            tBuyItem.bItemPeriodContinue = bItemPeriodContinue;
            tBuyItem.dwBuyTime = tProtoBuyItem.dwBuyTime;
            tBuyItem.nLogType = nLogType;
            tBuyItem.nInvenSRL = tProtoBuyItem.nInvenSRL;

            var bSuccess = SendToBilling(BILLING_PK.PROTOCOL_PAYLETTER_BUYITEM, tBuyItem);
            if (!bSuccess)
            {
                CServerLog.PrintBillingLog(
                    "::RequestDeduct() | ERR | {0} | {1} | {2} | usn, itemid, price, Key({3})",
                    tBuyItem.lUSN, tBuyItem.szItemId, tBuyItem.nPrice, tBuyItem.tBillingBase.dwSeq);
                return false;
            }

            //if ((tBuyItem.dwBuyTime & 0x80000000) == 0)
            //    cContext.tStatInfo.bCouponEvents[tBuyItem.dwBuyTime] = false;
            return true;
        }

        public bool RequestDeductWW(CMMUserContext cContext, int nItemIndex, string szItemId,
            int nPrice, short nLogType)
        {
            if (cContext == null) return false;
            
            var cItemInfo = CItemSystem.GetInstance().GetInfoByID(szItemId);
            if (cItemInfo == null) return false;
            
            var tBuyItem = new BILLING_PK.PROTO_BILLING_BUYITEM();
            tBuyItem.tBillingBase.dwSeq = Interlocked.Increment(ref m_dwSequence);
            tBuyItem.nItemIndex = nItemIndex;
            tBuyItem.nLevel = cContext.tStatInfo.nLevel;
            tBuyItem.nPrice = nPrice;
            tBuyItem.szItemId = szItemId;
            tBuyItem.szItemName = cItemInfo.szName;
            tBuyItem.lUSN = cContext.tStatInfo.nUserID;
            tBuyItem.szUserID = cContext.tStatInfo.szName;
            tBuyItem.nClientKey = cContext.nClientKey;
            tBuyItem.dwClientAddr = NativeUtil.inet_addr(cContext.IPAddress.ToString());
            tBuyItem.bItemPeriodContinue = false;
            tBuyItem.dwBuyTime = 0;
            tBuyItem.nLogType = nLogType;
            tBuyItem.nInvenSRL = -1;

            var bSuccess = SendToBilling(BILLING_PK.PROTOCOL_PAYLETTER_BUYITEM, tBuyItem);
            if (!bSuccess)
            {
                CServerLog.PrintBillingLog(
                    "::RequestDeductWW() | ERR | {0} | {1} | {2} | usn, itemid, price, Key({3})",
                    tBuyItem.lUSN, tBuyItem.szItemId, tBuyItem.nPrice, tBuyItem.tBillingBase.dwSeq);
                return false;
            }

            //if ((tBuyItem.dwBuyTime & 0x80000000) == 0)
            //    cContext.tStatInfo.bCouponEvents[tBuyItem.dwBuyTime] = false;
            return true;
        }

        public bool IsConnected()
        {
            return m_client.IsRunning();
        }

        private bool SendToBilling<TObject>(byte chSecondClass, TObject tProto)
        {
            var cPacket = new CPacket();
            cPacket.SetFirstClass(BILLING_PK.PROTOCOL_BILLING);
            cPacket.SetSecondClass(chSecondClass);
            cPacket.CopyToUserDataArea(tProto);
            return m_client.SendPacket(cPacket);
        }

        public bool ConnectToBilling()
        {
            if (!m_client.Connect())
                return false;

            var tConnect = new BILLING_PK.PROTO_BILLING_CONNECT();
            tConnect.iAddrInet = CServerConfig.GetServerRemoteAddrInet();
            tConnect.iPort = CServerConfig.GetServerRemotePort();
            tConnect.iServerKey = CMainServer.GetServerNumber();

            return SendToBilling(BILLING_PK.PROTOCOL_PAYLETTER_CONNECT, tConnect);
        }

        private void ThreadBillingHandler()
        {
            CServerLog.PrintBillingLog("::ThreadBillingHandler() Handle {0}, Started {1}",
                m_client.GetHandle(), Thread.CurrentThread.ManagedThreadId);

            while (!m_bStopped)
            {
                if (!m_client.IsRunning())
                {
                    if (ConnectToBilling())
                    {
                        CServerLog.PrintBillingLog("Billing Server Connected... ip({0}), port({1})",
                            CServerConfig.GetBillingAddr(), CServerConfig.GetBillingPort());
                    }
                    else
                    {
                        CServerLog.PrintBillingLog("Billing Server Not Connected!! ip({0}), port({1})",
                            CServerConfig.GetBillingAddr(), CServerConfig.GetBillingPort());
                    }
                }
                
                Thread.Sleep(10000); // wait for another attempt
            }
        }

        public void Stop()
        {
            m_bStopped = true;
            m_tBillingHandler?.Abort();
        }

        public void Start()
        {
            Init();
            m_tBillingHandler = new Thread(ThreadBillingHandler) {IsBackground = true};
            m_tBillingHandler.Start();
        }
    }
}