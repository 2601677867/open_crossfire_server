using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.System.Gacha
{
    public class CGachaEvent : CSingleton<CGachaEvent>
    {
        private CPacket m_cGachaEventItemInfoPacket;
        
        public bool LoadEventItemInfo()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_GACHA_EVENT_ITEM_INFO, out var cParser);
            if (!bSuccess) return false;
            
            var tProtoGachaEvent = new MM_PK.PROTO_GACHA_EVENT();
            tProtoGachaEvent.aItems = new MM_PK.PROTO_GACHA_EVENT_ITEM[P_SZ.MAX_GACHA_EVENT_ITEM_COUNT];
            tProtoGachaEvent.nCount = 0;
            
            while (cParser.Peek())
            {
                tProtoGachaEvent.aItems[tProtoGachaEvent.nCount].nItemIndex = cParser.GetInt(1);
                NativeUtil.strncpy(
                    ref tProtoGachaEvent.aItems[tProtoGachaEvent.nCount].szItemName,
                    cParser.GetString(2), P_SZ.MAX_ITEM_NAME);
                
                tProtoGachaEvent.nCount++;
                if (tProtoGachaEvent.nCount >= P_SZ.MAX_GACHA_EVENT_ITEM_COUNT)
                {
                    CServerLog.GetLogger().error(
                        "LoadEventItemInfo : tProtoGachaEvent.nCount >= MAX_GACHA_EVENT_ITEM_COUNT");
                    return false;
                }
            }
            
            m_cGachaEventItemInfoPacket = new CPacket();
            m_cGachaEventItemInfoPacket.SetFirstClass(MM_PK.PROTOCOL_MM_FIRST);
            m_cGachaEventItemInfoPacket.SetSecondClass(MM_PK.PROTOCOL_GACHA_SECOND);
            m_cGachaEventItemInfoPacket.SetThirdClass(MM_PK.PROTOCOL_GACHA_EVENT_ITEM_INFO);
            m_cGachaEventItemInfoPacket.CopyToUserDataArea(tProtoGachaEvent);
            if (!m_cGachaEventItemInfoPacket.CheckValidPacket()) return false;
            
            return true;
        }
        
        public void SendGachaEventItemInfo(CMMUserContext cContext)
        {
            CServer.SendMessage(cContext, m_cGachaEventItemInfoPacket);
        }
    }
}