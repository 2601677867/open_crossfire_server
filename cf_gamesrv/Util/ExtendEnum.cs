using System;

namespace cf_gamesrv.Util
{
    public static class ExtendEnum
    {
        public static int ToInt(this Enum e)
        {
            return Convert.ToInt32(e);
        }
        
        public static short ToShort(this Enum e)
        {
            return Convert.ToInt16(e);
        }
    }
}