using System;
using System.Collections.Generic;
using System.IO;
using Commons.Log;
using Network.Packet;

/*
 * Author: Red_K
 */
namespace DBGWMGR
{
    public class CGDBGWParser
    {
        private string[,] m_aData;
        private long m_nResult;
        private uint m_nDataCount;
        private uint m_nCurRowIndex;
        private uint m_nColumnCount;
        private bool m_bPeeked;

        // only set by CGDBGWMock, used to name the query in the missing-column warning
        public string szMockSource;
            
        public long Result => m_nResult;
        public uint RowCount => m_nDataCount;
        public uint ColumnCount => m_nColumnCount;

        public bool Peek()
        {
            if (m_nCurRowIndex >= m_nDataCount) return false;

            if (m_bPeeked)
            {
                if (m_nCurRowIndex == m_nDataCount - 1) return false;
                m_nCurRowIndex++;
            }
            else
            {
                m_bPeeked = true;
            }
            
            return true;
        }
        
        public bool IsResultError() { return Result < 0; }

        public string GetString(int nColumnIndex) { return At(nColumnIndex); }

        public double GetDouble(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? 0 : double.Parse(szValue);
        }

        public uint GetUInt(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? 0 : uint.Parse(szValue);
        }

        public int GetInt(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? 0 : int.Parse(szValue);
        }

        public ulong GetULong(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? 0 : ulong.Parse(szValue);
        }

        public long GetLong(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? 0 : long.Parse(szValue);
        }

        public short GetShort(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? (short)0 : short.Parse(szValue);
        }

        public ushort GetUShort(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? (ushort)0 : ushort.Parse(szValue);
        }

        public byte GetByte(int nColumnIndex)
        {
            var szValue = At(nColumnIndex);
            return szValue == "" ? (byte)0 : byte.Parse(szValue);
        }

        // column indexes are 1 based, out of range reads return "" so a short fixture never crashes the caller
        private string At(int nColumnIndex)
        {
            if (nColumnIndex < 1 || nColumnIndex > m_nColumnCount || m_nCurRowIndex >= m_nDataCount)
            {
                if (szMockSource != null)
                    GDBGWUtils.PrintDBError(
                        "[MOCK] {0} read column {1} but the fixture only has {2} column(s)",
                        szMockSource, nColumnIndex, m_nColumnCount);
                return "";
            }

            return m_aData[m_nCurRowIndex, nColumnIndex - 1];
        }

        public bool DBReadData(CBufferReader cBufferReader)
        {
            m_nDataCount = cBufferReader.ReadUShort();
            m_nColumnCount = cBufferReader.ReadUShort();
            m_nResult = cBufferReader.ReadLong();

            m_aData = new string[m_nDataCount, m_nColumnCount];

            /*var szQueryData = pPackageReader.ReadString();
            var aQueryRawData = szQueryData.Split('|');
            for (var nRowIndex = 0; nRowIndex < nDataCount; nRowIndex++)
            {
                try
                {
                    for (var nColumnIndex = 0; nColumnIndex < nColumnCount; nColumnIndex++)
                    {
                        aData[nRowIndex, nColumnIndex] = aQueryRawData[nRowIndex * nColumnIndex + nColumnCount];
                    }
                }
                catch
                {
                    m_pDatabaseUtil.PrintDBError("[CGDBGWParser::dbreaddata] Error String : S|{0}", szQueryData);
                }
            }*/
            
            for (var nRowIndex = 0; nRowIndex < m_nDataCount; nRowIndex++)
            {
                //int nCurrentRow = pPackageReader.ReadUShort();
                for (var nColumnIndex = 0; nColumnIndex < m_nColumnCount; nColumnIndex++)
                {
                    try
                    { 
                        var szData = cBufferReader.ReadString();
//                        if (string.IsNullOrEmpty(sData))
//                        {
//                            m_pDatabaseUtil.PrintDBError($"[CGDBGWParser::dbreaddata] Error String : S|{sData}");
//                        }
                        m_aData[nRowIndex, nColumnIndex] = szData;
                    }
                    catch
                    {
                        GDBGWUtils.PrintDBError(
                            "m_nDataCount ({0}), nColumnIndex ({1})",
                            m_nDataCount, nColumnIndex);
                    }
                }
            }
            
            return true;
        }
    }
}