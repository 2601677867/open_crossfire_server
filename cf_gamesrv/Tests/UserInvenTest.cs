using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;

namespace cf_gamesrv.Tests
{
    public class CUserInvenTest : CTest
    {
        public override void Perform()
        {
            var cContext = new CMMUserContext();
            cContext.tStatInfo.nUserID = 1940003;

            CBaseGameNetworkHandler.GetUserDataFromDBServer(cContext);
            CBaseGameNetworkHandler.GetInvenDataFromDBServerToSepQuery(cContext, out var eErrorDetailInfo);
            
        }
    }
}