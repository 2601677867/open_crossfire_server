using System;

namespace cf_gamesrv.Util
{
    public class CRandomUtil
    {
        private static readonly Random sm_cRandom = new Random();

        public static int GetRandomNumber()
        {
            lock (sm_cRandom)
            {
                return sm_cRandom.Next();
            }
        }
    }
}