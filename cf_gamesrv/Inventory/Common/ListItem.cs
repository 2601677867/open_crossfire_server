using NotImplementedException = System.NotImplementedException;

namespace cf_gamesrv.Inventory.Common
{
    public abstract class CListItem
    {
        public static bool operator <(CListItem a, CListItem b)
        {
            return false;
        }

        public static bool operator >(CListItem a, CListItem b)
        {
            throw new NotImplementedException();
        }
    }
}