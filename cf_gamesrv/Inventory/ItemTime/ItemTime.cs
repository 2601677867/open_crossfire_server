using Network.Protocol;
using Network.ProtocolStruct;

namespace cf_gamesrv.Inventory.ItemTime
{
    public abstract class CItemTime
    {
        protected ITEM_TIME m_tItemTime;
        
        public CItemTime(ref ITEM_TIME ptItemTime)
        {
            m_tItemTime = ptItemTime;
        }
        
        public virtual ref ITEM_TIME GetTime(int caller)
        {
            return ref m_tItemTime;
        }
        
        public abstract void IncreaseTime(short wDay, short wMinute);

        public virtual void DecreaseMinute(short wMinute) { }
        
        public abstract bool IsExpired();

        public bool IsEternal()
        {
            return m_tItemTime.wYear == 3000 && 
                   m_tItemTime.wMonth == 12 && 
                   m_tItemTime.wDay == 31 && 
                   m_tItemTime.wHour == 23 && 
                   m_tItemTime.wMinute == 59;
        }

        public void SetToEternity()
        {
            m_tItemTime.wYear = 3000;
            m_tItemTime.wMonth = 12;
            m_tItemTime.wDay = 31;
            m_tItemTime.wHour = 23;
            m_tItemTime.wMinute = 59;
        }

        public void SetItemTime(ref ITEM_TIME ptItemTime)
        {
            m_tItemTime = ptItemTime;
        }
        
        public static CItemTime CreateItemTime(ref ITEM_TIME ptSystemTime)
        {
            if (P_SZ.g_eSavedItemInstType == SAVEDITEMINSTTYPE.SAVEDITEMINSTTYPE_SERVER)
                return new CServerItemTime(ref ptSystemTime);
            
            return new ClientItemTime(ref ptSystemTime);
        }
    }
}