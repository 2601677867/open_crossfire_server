using System;
using Commons;

namespace cf_gamesrv.Util
{
    public class CTimeMaker : CSingleton<CTimeMaker>
    {
        private object m_lockObj = new object();
        private int m_nTimeMakeKey = 801247;
        private int m_nLastSubTime;

        private int CreateLastSubTime()
        {
            m_nLastSubTime = 1103515245 * m_nLastSubTime + 12345;
            return m_nLastSubTime;
        }
        
        private double MakeSubTimeDouble()
        {
            var v1 = CreateLastSubTime();
            return (double) (v1 & 2147483647) / 2147483648;
        }
        
        private int MakeSubTime()
        {
            var dSubTime = MakeSubTimeDouble() * m_nTimeMakeKey;
            
            if ((int) dSubTime == m_nTimeMakeKey)
                return m_nTimeMakeKey + 1;

            return (int) dSubTime;
        }

        public int MakeTime(out string szDateNow)
        {
            lock (m_lockObj)
            {
                szDateNow = DateTime.Now.ToString("yyyyMMddHHmmss");
                return MakeSubTime() % 100000;
            }
        }
    }
}