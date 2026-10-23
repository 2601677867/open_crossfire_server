using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Commons;
using Commons.Log;
using Network.Packet;

/*
 * In-process replacement for the gDBGW database gateway.
 * Answers every query from a CSV fixture directory so the server can run without SQL Server.
 */
namespace DBGWMGR
{
    public class CGDBGWMock
    {
        #region Structs

        private struct Fixture
        {
            public long nResult;
            public int nColumnCount;
            public string[][] aRows;
        }

        private struct AsyncQueryRequest
        {
            public int nQueryID;
            public object[] aParams;
            public CGDBGWRunner.AsyncExecuteQueryCallback Callback;
            public object objPassThruParam;
        }

        #endregion

        #region Properties

        private readonly Dictionary<int, Fixture> m_dFixtures = new Dictionary<int, Fixture>();
        private readonly HashSet<int> m_setWarned = new HashSet<int>();
        private readonly object m_cLock = new object();

        private readonly BlockingCollection<AsyncQueryRequest> m_queueQuery =
            new BlockingCollection<AsyncQueryRequest>();

        private volatile bool m_bRunning;

        #endregion

        #region Construction

        /// <summary>
        ///     Fixtures are loaded before the manager wraps this mock, so the console channels used while
        ///     loading and warning are registered here.
        /// </summary>
        public CGDBGWMock()
        {
            var pFormatter = CPublicLogger.GetLogger().GetFormatter();
            pFormatter.AddChannel("DBMOCK", "MOCK", LOGLEVEL.LEVEL_WARN, ConsoleColor.DarkYellow);
            pFormatter.AddChannel("DBGWM_LOG", "DB", LOGLEVEL.LEVEL_INFO, ConsoleColor.DarkYellow);
            pFormatter.AddChannel("DELAYQUERY", "DB", LOGLEVEL.LEVEL_WARN, ConsoleColor.DarkYellow);
        }

        #endregion

        #region Loading

        public int LoadFixtureDirectory(string szDirectory)
        {
            if (!Directory.Exists(szDirectory))
            {
                GDBGWUtils.PrintDBError("[MOCK] fixture directory not found : {0}", szDirectory);
                return 0;
            }

            var nLoaded = 0;
            foreach (var szFile in Directory.GetFiles(szDirectory, "*.csv"))
            {
                if (LoadFixture(Path.GetFileNameWithoutExtension(szFile), szFile)) nLoaded++;
            }

            GDBGWUtils.PrintManagerInfo("[MOCK] loaded {0} fixture(s) from {1}", nLoaded, szDirectory);
            return nLoaded;
        }

        private bool LoadFixture(string szName, string szFile)
        {
            if (!Enum.TryParse(szName, true, out E_GDBGW_DEFS eQuery))
            {
                GDBGWUtils.PrintDBError("[MOCK] {0} is not an E_GDBGW_DEFS name, ignored", szName);
                return false;
            }

            var nResult = 0L;
            var aLines = new List<string[]>();
            foreach (var szRawLine in File.ReadAllLines(szFile, Global.Encoding))
            {
                var szLine = szRawLine.TrimEnd('\r');
                if (szLine.StartsWith("#"))
                {
                    if (szLine.StartsWith("#result="))
                    {
                        long.TryParse(szLine.Substring(8), NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out nResult);
                    }

                    continue;
                }

                if (szLine.Trim() == "") continue;
                aLines.Add(SplitCsv(szLine));
            }

            if (aLines.Count == 0)
            {
                GDBGWUtils.PrintDBError("[MOCK] {0} has no header line, ignored", szFile);
                return false;
            }

            // the first line only names the columns, it is never returned to the caller
            var nColumnCount = aLines[0].Length;
            var aData = aLines.GetRange(1, aLines.Count - 1);
            if (aData.Count > ushort.MaxValue)
            {
                GDBGWUtils.PrintDBError("[MOCK] {0} has {1} rows, only the first {2} are used",
                    szFile, aData.Count, ushort.MaxValue);
                aData = aData.GetRange(0, ushort.MaxValue);
            }

            var aRows = new string[aData.Count][];
            for (var i = 0; i < aData.Count; i++)
            {
                aRows[i] = new string[nColumnCount];
                for (var j = 0; j < nColumnCount; j++)
                    aRows[i][j] = j < aData[i].Length ? aData[i][j] : "";
            }

            m_dFixtures[(int) eQuery] = new Fixture
            {
                nResult = nResult,
                nColumnCount = nColumnCount,
                aRows = aRows
            };

            return true;
        }

        // double quotes escape commas : "a,b",c
        private static string[] SplitCsv(string szLine)
        {
            var aFields = new List<string>();
            var cBuilder = new StringBuilder();
            var bInQuotes = false;

            for (var i = 0; i < szLine.Length; i++)
            {
                var c = szLine[i];
                if (c == '"')
                {
                    if (bInQuotes && i + 1 < szLine.Length && szLine[i + 1] == '"')
                    {
                        cBuilder.Append('"');
                        i++;
                    }
                    else bInQuotes = !bInQuotes;
                    continue;
                }

                if (c == ',' && !bInQuotes)
                {
                    aFields.Add(cBuilder.ToString());
                    cBuilder.Length = 0;
                    continue;
                }

                cBuilder.Append(c);
            }

            aFields.Add(cBuilder.ToString());
            return aFields.ToArray();
        }

        #endregion

        #region Sync Methods

        public bool Execute(int nQueryID, object[] aParams, out CGDBGWParser cParser)
        {
            cParser = Build(nQueryID, aParams);
            return true;
        }

        #endregion

        #region Async Methods

        public void Start()
        {
            m_bRunning = true;
            new Thread(WorkerThread) { IsBackground = true }.Start();
        }

        public void Stop()
        {
            if (!m_bRunning) return;
            m_bRunning = false;
            m_queueQuery.CompleteAdding();
        }

        public void AExecute(int nQueryID, CGDBGWRunner.AsyncExecuteQueryCallback pCallback,
            object objPassThruParam, params object[] aParams)
        {
            if (!m_bRunning) return;

            m_queueQuery.Add(new AsyncQueryRequest
            {
                nQueryID = nQueryID,
                aParams = aParams,
                Callback = pCallback,
                objPassThruParam = objPassThruParam
            });
        }

        private void WorkerThread()
        {
            while (!m_queueQuery.IsAddingCompleted)
            {
                try
                {
                    var tRequest = m_queueQuery.Take();
                    var cParser = Build(tRequest.nQueryID, tRequest.aParams);
                    tRequest.Callback?.Invoke(tRequest.objPassThruParam, cParser, 0);
                }
                catch (InvalidOperationException)
                {
                    break;
                }
                catch (Exception e)
                {
                    CPublicLogger.GetLogger().error("[MOCK] async query error : {0}", e.Message);
                }
            }
        }

        #endregion

        #region Result Building

        private CGDBGWParser Build(int nQueryID, object[] aParams)
        {
            Fixture tFixture;
            lock (m_cLock)
            {
                if (!m_dFixtures.TryGetValue(nQueryID, out tFixture))
                {
                    WarnMissing(nQueryID, aParams);
                    tFixture = new Fixture();
                }
            }

            var cStream = new MemoryStream();
            using (var cWriter = new BinaryWriter(cStream, Global.Encoding, true))
            {
                var nRowCount = tFixture.aRows == null ? 0 : tFixture.aRows.Length;
                cWriter.Write((ushort) nRowCount);
                cWriter.Write((ushort) tFixture.nColumnCount);
                cWriter.Write(tFixture.nResult);

                if (tFixture.aRows != null)
                {
                    foreach (var aRow in tFixture.aRows)
                    foreach (var szValue in aRow)
                    {
                        var gValue = Global.Encoding.GetBytes(szValue ?? "");
                        cWriter.Write(gValue);
                        cWriter.Write((byte) 0);
                    }
                }
            }

            var cParser = new CGDBGWParser { szMockSource = Describe(nQueryID) };
            cParser.DBReadData(new CBufferReader(cStream.ToArray()));
            return cParser;
        }

        private void WarnMissing(int nQueryID, object[] aParams)
        {
            if (!m_setWarned.Add(nQueryID)) return;

            var szParams = aParams == null || aParams.Length == 0
                ? ""
                : " | params : " + string.Join(", ", Array.ConvertAll(aParams,
                    obj => obj?.ToString() ?? ""));

            CPublicLogger.GetLogger().PrintToConsole(
                "No fixture for Q{0} ({1}){2}, returning 0 rows", "DBMOCK",
                nQueryID, (E_GDBGW_DEFS) nQueryID, szParams);
        }

        private static string Describe(int nQueryID)
        {
            return $"Q{nQueryID} ({(E_GDBGW_DEFS) nQueryID})";
        }

        #endregion
    }
}
