using Network.ProtocolStruct;

namespace cf_gamesrv.Inventory.ItemTime
{
    public class ClientItemTime : CItemTime
    {
        public ClientItemTime(ref ITEM_TIME ptItemTime) : base(ref ptItemTime) { }

        public override void IncreaseTime(short wDay, short wMinute)
        {
            if (IsEternal()) return;

            m_tItemTime.wDay += (ushort)wDay;
            m_tItemTime.wMinute += (ushort)wMinute;
        }

        public override void DecreaseMinute(short wMinute)
        {
            if (IsEternal() || IsExpired()) return;

            var nTime = m_tItemTime.wMinute + 60 * m_tItemTime.wHour + 1440 * m_tItemTime.wDay;
            if (nTime < wMinute)
                nTime = 0;
            else
                nTime -= wMinute;
            
            m_tItemTime.wMinute = (ushort) (nTime % 60);
            m_tItemTime.wHour = (ushort) (nTime / 60 % 24);
            m_tItemTime.wDay = (ushort) (nTime / 60 / 24);
        }

        public override bool IsExpired()
        {
            return m_tItemTime.wYear == 0 &&
                   m_tItemTime.wMonth == 0 &&
                   m_tItemTime.wDay == 0 &&
                   m_tItemTime.wHour == 0 &&
                   m_tItemTime.wMinute == 0;
        }
    }
}