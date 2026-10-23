using System;
using Network.ProtocolStruct;

namespace cf_gamesrv.Inventory.ItemTime
{
    public class CServerItemTime : CItemTime
    {
        private ITEM_TIME m_tClientSystemTime;

        public CServerItemTime(ref ITEM_TIME ptItemTime) : base(ref ptItemTime)
        {
            if (ptItemTime.wYear == 0 && ptItemTime.wMonth == 0)
            {
                var dt = DateTime.Now.AddDays(ptItemTime.wDay).AddHours(ptItemTime.wHour).AddMinutes(ptItemTime.wMinute);
                    
                m_tItemTime.wYear = (ushort)dt.Year;
                m_tItemTime.wMonth = (ushort)dt.Month;
                m_tItemTime.wDay = (ushort)dt.Day;
                m_tItemTime.wHour = (ushort)dt.Hour;
                m_tItemTime.wMinute = (ushort)dt.Minute;
            }
        }

        public override bool IsExpired()
        {
            if (IsEternal()) return false;
            
            var date = new DateTime(
                m_tItemTime.wYear, m_tItemTime.wMonth, m_tItemTime.wDay,
                m_tItemTime.wHour, m_tItemTime.wMinute, 0);

            return DateTime.Now > date;
        }

        public override ref ITEM_TIME GetTime(int caller)
        {
            if (caller == 1 || IsEternal()) return ref base.GetTime(2);

            if (m_tItemTime.wYear >= 2038)
            {
                m_tItemTime.wYear = 2037;
                m_tItemTime.wMonth = 12;
                m_tItemTime.wDay = 31;
                m_tItemTime.wHour = 23;
                m_tItemTime.wMinute = 59;
            }

            var date = new DateTime(
                m_tItemTime.wYear, m_tItemTime.wMonth, m_tItemTime.wDay,
                m_tItemTime.wHour, m_tItemTime.wMinute, 0);

            m_tClientSystemTime = new ITEM_TIME();
            if (DateTime.Now < date)
            {
                var span = date - DateTime.Now;
                m_tClientSystemTime.wMinute = (ushort)span.Minutes;
                m_tClientSystemTime.wHour = (ushort)span.Hours;
                m_tClientSystemTime.wDay = (ushort)span.TotalDays;
            }
            
            return ref m_tClientSystemTime;
        }
        
        public override void IncreaseTime(short wDay, short wMinute)
        {
            if (IsEternal()) return;
            
            var newDate = new DateTime(
                m_tItemTime.wYear, m_tItemTime.wMonth, m_tItemTime.wDay,
                m_tItemTime.wHour, m_tItemTime.wMinute, 0).AddDays(wDay).AddMinutes(wMinute);

            m_tItemTime.wYear = (ushort)newDate.Year;
            m_tItemTime.wMonth = (ushort)newDate.Month;
            m_tItemTime.wDay = (ushort)newDate.Day;
            m_tItemTime.wHour = (ushort)newDate.Hour;
            m_tItemTime.wMinute = (ushort)newDate.Minute;
        }
    }
}