using cf_gamesrv.Log;
using Commons;
using Network.ProtocolStruct;
using Network.SharedFolder;

namespace cf_gamesrv.System
{
    public class CAIMode : CSingleton<CAIMode>
    {
        private string m_szIntrusionCoinItemCode;
        
        public void SetIntrusionCoinItemCode(string szItemCode)
        {
            m_szIntrusionCoinItemCode = szItemCode;
        }

        public string GetIntrusionCoinItemCode()
        {
            return m_szIntrusionCoinItemCode;
        }

        public short CheckIntrusion(ROUNDTYPE eGameRule, DEATHMATCHTYPE eWinCondition, byte cRound, int nMapType)
        {
            if (eGameRule != ROUNDTYPE.ROUNDTYPE_AIMOD) 
                return 1;

            if (eWinCondition == DEATHMATCHTYPE.DEATHMATCHTYPE_EASY)
            {
                if (cRound >= 17)
                    return -13;
            }
            else if (eWinCondition == DEATHMATCHTYPE.DEATHMATCHTYPE_NORMAL ||
                     eWinCondition == DEATHMATCHTYPE.DEATHMATCHTYPE_HARD)
            {
                if (cRound >= 25)
                    return -14;
            }
            else
            {
                CServerLog.GetLogger().error("Not Defined AI difficulty level !!!");
            }
            
            return 1;
        }
    }
}