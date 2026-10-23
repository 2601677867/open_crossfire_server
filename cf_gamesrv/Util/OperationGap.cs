using System;
using System.Collections.Generic;

namespace cf_gamesrv.Util
{
    public class COperationGap
    {
        public enum EOpCode
        {
            MM_GENERATE_COMM_KEY,
            ROOM_CREATE,
            COLOR_BACKPACK_SET
        }
        
        private struct UserGapFilter
        {
            public int m_nSocketKey;
            public EOpCode nOperationID;
        }
        
        private static readonly Dictionary<UserGapFilter, long> m_gGapTime = new Dictionary<UserGapFilter, long>();

        public static void Clear(int nSocketKey)
        {
            lock (m_gGapTime)
            {
                var m_gGapTimeClone = new Dictionary<UserGapFilter, long>(m_gGapTime);
                
                foreach (var nGap in m_gGapTimeClone)
                {
                    if (nGap.Key.m_nSocketKey == nSocketKey)
                    {
                        m_gGapTime.Remove(nGap.Key);
                    }
                }
            }
        }
        
        public static bool CheckGap(int nSocketKey, EOpCode nOpCode, int nGapSeconds)
        {
            var pGap = new UserGapFilter() {m_nSocketKey = nSocketKey, nOperationID = nOpCode};

            lock (m_gGapTime)
            {
                if (!m_gGapTime.ContainsKey(pGap))
                {
                    m_gGapTime.Add(pGap, GetTimestamp() + nGapSeconds);
                }
                else
                {
                    if (GetTimestamp() < m_gGapTime[pGap])
                    {
                        return false;
                    }
                
                    // Add new gap
                    m_gGapTime[pGap] = GetTimestamp() + nGapSeconds;
                }
            }

            return true;
        }
        
        private static long GetTimestamp()
        {
            return (DateTime.Now.ToUniversalTime().Ticks - 621355968000000000) / 10000000;
        }
    }
}