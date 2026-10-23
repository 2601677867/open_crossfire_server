using cf_gamesrv.Log;
using Commons;

namespace cf_gamesrv.Tests
{
    public abstract class CTest
    {
        public virtual void Perform() { CServerLog.GetLogger().error("CTest::Perform() base class called"); }
    }
}