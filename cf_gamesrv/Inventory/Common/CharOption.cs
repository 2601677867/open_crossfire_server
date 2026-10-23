using Network.Protocol;

namespace cf_gamesrv.Inventory.Common
{
    public class CCharOption
    {
        public int[] options;
        public int[] levels;

        public CCharOption()
        {
            options = new int[P_SZ.MAX_CHAR_OPTION];
            levels = new int[P_SZ.MAX_CHAR_OPTION];

            for (var i = 0; i < P_SZ.MAX_CHAR_OPTION; i++)
            {
                options[i] = -1;
                levels[i] = -2;
            }
        }
    }
}