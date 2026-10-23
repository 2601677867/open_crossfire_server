using Commons;

namespace cf_gamesrv.Util
{
    public class CBuddyProfiler : CSingleton<CBuddyProfiler>
    {
#if USE_BUDDY_PROFILER
        public class CBuddyProfilingData
        {
            public string szKey;
            public int iStartTime;
            public int iTime;
            public int iTotalTime;
            public int iCalledCount;
            public int iMin;
            public int iMax;
            public int iAccumParam1;
            public int iAccumParam2;
        }

        private readonly Dictionary<string, CBuddyProfilingData> BUDDY_PROFILER_DATA_HIGH_PRIORITY;
        private readonly Dictionary<string, CBuddyProfilingData> BUDDY_PROFILER_DATA;
        private int m_iFatalCount;
        private int m_iErrorCount;
        private int m_iWarnCount;
        private Process m_proc;

        public CBuddyProfiler()
        {
            BUDDY_PROFILER_DATA_HIGH_PRIORITY = new Dictionary<string, CBuddyProfilingData>();
            BUDDY_PROFILER_DATA = new Dictionary<string, CBuddyProfilingData>();
            m_iFatalCount = 0;
            m_iErrorCount = 0;
            m_iWarnCount = 0;
            m_proc = Process.GetCurrentProcess();
        }

        public void AddFatalCount() { m_iFatalCount++; }
        public void AddErrorCount() { m_iErrorCount++; }
        public void AddWarnCount() { m_iWarnCount++; }

        public CBuddyProfilingData StartProfiling(string szCategory, int nFirstClass, int nSecondClass)
        {
            var cProfiling = new CBuddyProfilingData
            {
                szKey = $"{szCategory}({nFirstClass}/{nSecondClass})",
                iCalledCount = 1,
                iStartTime = CNativeUtil.timeGetTime()
            };

            return cProfiling;
        }
        
        public CBuddyProfilingData StartProfiling(string szCategory, int nFirstClass, int nSecondClass, int nThirdClass)
        {
            var cProfiling = new CBuddyProfilingData
            {
                szKey = $"{szCategory}({nFirstClass}/{nSecondClass}/{nThirdClass})",
                iCalledCount = 1,
                iStartTime = CNativeUtil.timeGetTime()
            };

            return cProfiling;
        }
        
        public CBuddyProfilingData StartProfiling(string szKey)
        {
            var cProfiling = new CBuddyProfilingData
            {
                szKey = szKey,
                iCalledCount = 1,
                iStartTime = CNativeUtil.timeGetTime()
            };

            return cProfiling;
        }

        public void EndProfiling(CBuddyProfilingData pcProfiling)
        {
            var pProfilerData = BUDDY_PROFILER_DATA;
            if (pcProfiling.szKey.StartsWith("-")) pProfilerData = BUDDY_PROFILER_DATA_HIGH_PRIORITY; 
            
            lock (pProfilerData)
            {
                pcProfiling.iTime = CNativeUtil.timeGetTime() - pcProfiling.iStartTime;
                pcProfiling.iMin = pcProfiling.iTime;
                pcProfiling.iMax = pcProfiling.iMax;
                pcProfiling.iTotalTime = pcProfiling.iTime;
                
                if (pProfilerData.ContainsKey(pcProfiling.szKey))
                {
                    pProfilerData[pcProfiling.szKey].iCalledCount++;
                    pProfilerData[pcProfiling.szKey].iTotalTime += pcProfiling.iTime;

                    if (pcProfiling.iTime < pProfilerData[pcProfiling.szKey].iMin)
                        pProfilerData[pcProfiling.szKey].iMin = pcProfiling.iTime;
                    if (pcProfiling.iTime > pProfilerData[pcProfiling.szKey].iMax)
                        pProfilerData[pcProfiling.szKey].iMax = pcProfiling.iTime;
                }
                else
                {
                    pProfilerData.Add(pcProfiling.szKey, pcProfiling);
                }
            }
        }

        private void ResetProfileData()
        {
            CServerLog.GetLogger().info("BuddyProfiler - reset profile data");
            
            BUDDY_PROFILER_DATA.Clear();
            BUDDY_PROFILER_DATA_HIGH_PRIORITY.Clear();
        }

        private void DumpErrors()
        {
            CServerLog.GetLogger().info("BuddyProfiler - begin dump error counts");
            CServerLog.GetLogger().info("    total FATALS: {0}", m_iFatalCount);
            CServerLog.GetLogger().info("    total ERRORS: {0}", m_iErrorCount);
            CServerLog.GetLogger().info("    total WARNS: {0}", m_iWarnCount);
            CServerLog.GetLogger().info("BuddyProfiler - end dump error counts");
        }

        private void DumpStatistics()
        {
            CServerLog.GetLogger().info("BuddyProfiler - begin statistics dump");
                
            foreach (var profiler in BUDDY_PROFILER_DATA_HIGH_PRIORITY.OrderBy(i => i.Key))
            {
                CServerLog.GetLogger().info(
                    "    key: {0}, avg: {1}, total: {2}, called: {3}, min: {4}, max: {5}, accumparam1: {6}, accumparam2: {7}",
                    profiler.Key, 
                    profiler.Value.iTotalTime / profiler.Value.iCalledCount,
                    profiler.Value.iTotalTime,
                    profiler.Value.iCalledCount, 
                    profiler.Value.iMin, profiler.Value.iMax,
                    profiler.Value.iAccumParam1, profiler.Value.iAccumParam2);
            }
                
            foreach (var profiler in BUDDY_PROFILER_DATA.OrderBy(i => i.Key))
            {
                CServerLog.GetLogger().info(
                    "    key: {0}, avg: {1}, total: {2}, called: {3}, min: {4}, max: {5}, accumparam1: {6}, accumparam2: {7}",
                    profiler.Key, 
                    profiler.Value.iTotalTime / profiler.Value.iCalledCount,
                    profiler.Value.iTotalTime,
                    profiler.Value.iCalledCount, 
                    profiler.Value.iMin, profiler.Value.iMax,
                    profiler.Value.iAccumParam1, profiler.Value.iAccumParam2);
            }
                
            CServerLog.GetLogger().info("BuddyProfiler - end statistics dump");
        }

        private long GetMemoryUsage()
        {
            return m_proc.PrivateMemorySize64;
        }
        
        private float GetCpuUsage()
        {
            if (CNativeUtil.IsUnix()) return 0;
            
            return 0;
        }
        
        public void DumpProcessInfo()
        {
            var iMemory = GetMemoryUsage();
            var fCpuPercentage = GetCpuUsage();
            CServerLog.GetLogger().trace("BuddyProfiler - process info - cpu: {0:F3}%, memory: {1}mb ({2}kb)",
                fCpuPercentage, iMemory / 1024 / 1024, iMemory / 1024);
        }
        
        public void DumpProfileData()
        {
            lock (BUDDY_PROFILER_DATA) lock (BUDDY_PROFILER_DATA_HIGH_PRIORITY)
            {
                DumpErrors();
                DumpStatistics();
                ResetProfileData();
            }
        }
#else
        public object StartProfiling(string szCategory, int nFirstClass, int nSecondClass, int nThirdClass) { return null; }
        public object StartProfiling(string szCategory, int nFirstClass, int nSecondClass) { return null; }
        public object StartProfiling(string szKey) { return null; }
        public void EndProfiling(object cProfiling) { }
        public void DumpProfileData() { }
#endif
    }
}
