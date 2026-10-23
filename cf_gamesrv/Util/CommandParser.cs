namespace cf_gamesrv.Util
{
    public class CCommandParser
    {
        private readonly string[] m_sCommandArr;
        private int m_nCurrentIndex;
        
        public CCommandParser(string sCommand)
        {
            m_sCommandArr = sCommand.Trim().Split(' ');

            m_nCurrentIndex = 0;
        }

        public string TakeNext() // skip command name
        {
            return __Take(++m_nCurrentIndex);
        }
        
        public bool HasNext()
        {
            return m_nCurrentIndex + 1 < m_sCommandArr.Length;
        }

        public string GetCommandName()
        {
            return m_sCommandArr[0].ToLower().Substring(1);
        }

        private string __Take(int nIndex) // 0 = commandName
        {
            return m_sCommandArr[nIndex];
        }
    }
}