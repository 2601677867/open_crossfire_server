using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using DBGWMGR;
using Network.Packet;
using Network.Server;
using Network.SharedFolder;

using static Network.Protocol.SV_PK;
using static Network.Protocol.LG_PK;
using static Network.Protocol.MM_PK;
using static Network.Protocol.CHATTING_PK;
using static Network.Protocol.SP_PK;
using static Network.Protocol.P_IGC;
using static Network.Protocol.BUDDY_PK;
using static Network.Protocol.MMACTION;
using static Network.Protocol.SPECTATING_PK;
using static Network.Protocol.GMS_PK;
using static Network.Assert.ProtocolAssert;

using static DBGWMGR.E_GDBGW_DEFS;

namespace cf_gamesrv.NetworkHandler
{
    public partial class CBaseGameNetworkHandler
    {
        protected static void OnVVIPKillDeathRollBack(CMMUserContext cContext, CPacket cPacket)
        {
            if (cContext.tStatInfo.nUserID == -1) return;
            
            PROTO_VVIP_KILL_DEATH_ROLL_BACK_REQ tVVIPKillDeathRollBackReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tVVIPKillDeathRollBackReq) );
            
            if (tVVIPKillDeathRollBackReq.m_bRollback == 0)
            {
                SendVVIPKillDeathRollBackResult(cContext, ROLL_BACK_TYPE.ROLL_BACK_CANCEL_OK);
                cContext.ResetUserHostStat();
                return;
            }
            
            if (cContext.tStatInfo.nRollbackTime == 0)
            {
                CServerLog.GetLogger().info(
                    "OnVVIPKillDeathRollBack() ROLL_BACK_ABNORMAL_USER USN : {0}",
                    cContext.tStatInfo.nUserID);
                
                SendVVIPKillDeathRollBackResult(cContext, ROLL_BACK_TYPE.ROLL_BACK_ABNORMAL_USER);
                cContext.ResetUserHostStat();
                return;
            }

            var nCurKill = cContext.tStatInfo.nKill;
            var nCurDeath = cContext.tStatInfo.nDeath;
            var nRollbackKill = cContext.tStatInfo.nRollbackKill;
            var nRollbackDeath = cContext.tStatInfo.nRollbackDeath;
            var nCurModeKill = cContext.tStatInfo.nModeKill;
            var nCurModeDeath = cContext.tStatInfo.nModeDeath;
            
            var bDBSuccess = VVIPKillDeathRollBack_UpdateDB(cContext, 
                nRollbackKill, nRollbackDeath, cContext.tStatInfo.nRollbackModeType,
                out var nAftKill, out var nAftDeath, out var nAftModeKill, out var nAftModeDeath);

            if (bDBSuccess)
            {
                cContext.tStatInfo.nKill -= nRollbackKill;
                cContext.tStatInfo.nDeath -= nRollbackDeath;

                if (cContext.tStatInfo.nKill == nAftKill && cContext.tStatInfo.nDeath == nAftDeath)
                {
                    SetGameModeKillDeathRollBack(cContext);
                }
                else
                {
                    CServerLog.GetLogger().error(
                        "USN : {0}, VVIP RollBack Error : Memory( Kill - {1}, Death - {2}), DB Result( Kill - {3}, Death - {4})",
                        cContext.tStatInfo.nUserID, 
                        cContext.tStatInfo.nKill, cContext.tStatInfo.nDeath,
                        nAftKill, nAftDeath);
                }
            }

            AddVVIPKillDeathRollBackLog(cContext.tStatInfo.nUserID, cContext.tStatInfo.szRollbackGameLogSrl,
                cContext.tStatInfo.nRollbackModeType, 
                nCurKill, nCurDeath, nAftKill, nAftDeath,
                nRollbackKill, nRollbackDeath,
                nCurModeKill, nCurModeDeath, nAftModeKill, nAftModeDeath, 
                bDBSuccess);
            cContext.ResetUserHostStat();
            
            if (bDBSuccess)
                SendVVIPKillDeathRollBackResult(cContext, ROLL_BACK_TYPE.ROLL_BACK_SUCCESS);
            else
                SendVVIPKillDeathRollBackResult(cContext, ROLL_BACK_TYPE.ROLL_BACK_DB_ERROR);
        }

        private static bool SetKillDeathRollBackGameMode(CMMUserContext cContext, ROUNDTYPE eRoundType)
        {
            cContext.tStatInfo.nRollbackModeType = (int) eRoundType;
            
            return cContext.tStatInfo.nRollbackModeType != 0;
        }

        private static void SetGameModeKillDeathRollBack(CMMUserContext cContext)
        {
            if (!CheckGameModeKillDeathRollBack(cContext))
            {
                CServerLog.GetLogger().info(
                    "USN : {0}, SetGameModeKillDeathRollBack Error : Kill - {1}, Death - {2}, Mode No : {3}",
                    cContext.tStatInfo.nUserID, 
                    cContext.tStatInfo.nRollbackKill,
                    cContext.tStatInfo.nRollbackDeath,
                    cContext.tStatInfo.nRollbackModeType);
                return;
            }

            cContext.tStatInfo.nModeKill -= cContext.tStatInfo.nRollbackKill;
            cContext.tStatInfo.nModeDeath -= cContext.tStatInfo.nRollbackDeath;
        }

        private static bool CheckGameModeKillDeathRollBack(CMMUserContext cContext)
        {
            return cContext.tStatInfo.nModeKill != 0;
        }

        private static bool VVIPKillDeathRollBack_UpdateDB(CMMUserContext cContext,
            int nRollbackKill, int nRollbackDeath, int nModeType,
            out int nOutKill, out int nOutDeath, out int nOutModeKill, out int nOutModeDeath)
        {
            nOutKill = 0;
            nOutDeath = 0;
            nOutModeKill = 0;
            nOutModeDeath = 0;
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                STORE_ROLLBACK_VVIP_KILLDEATH, out var cParser,
                cContext.tStatInfo.nUserID, nRollbackKill, nRollbackDeath, nModeType);

            if (!bSuccess) return false;
            if (cParser.IsResultError()) return false;

            nOutKill = cParser.GetInt(1);
            nOutDeath = cParser.GetInt(2);
            nOutModeKill = cParser.GetInt(3);
            nOutModeDeath = cParser.GetInt(4);

            return true;
        }

        public static void SendVVIPKillDeathRollBackResult(CMMUserContext cContext, ROLL_BACK_TYPE eRollbackType)
        {
            var tResult = new PROTO_VVIP_KILL_DEATH_ROLL_BACK_RESULT();
            tResult.m_Result = eRollbackType;
            tResult.m_nCurrentKill = cContext.tStatInfo.nKill;
            tResult.m_nCurrentDeath = cContext.tStatInfo.nDeath;

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_VVIP_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_VVIP_KILL_DEATH_ROLL_BACK_RESULT);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);
        }

        private static void VVIPKillDeathRollBack(CMMUserContext cContext,
            int nRollbackKill, int nRollbackDeath, string szGameLogSrl, ROUNDTYPE eRoundType)
        {
            if (nRollbackKill <= 0 && nRollbackDeath <= 0) return;
            if (!SetKillDeathRollBackGameMode(cContext, eRoundType)) return;
            
            var tResult = new PROTO_VVIP_KILL_DEATH_ROLL_BACK();
            tResult.m_nRollbackKill = nRollbackKill;
            tResult.m_nRollbackDeath = nRollbackDeath;

            var cPacket = new CPacket();
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_VVIP_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_VVIP_KILL_DEATH_ROLL_BACK);
            cPacket.CopyToUserDataArea(tResult);
            CServer.SendMessage(cContext, cPacket);

            cContext.tStatInfo.nRollbackKill = nRollbackKill;
            cContext.tStatInfo.nRollbackDeath = nRollbackDeath;
            cContext.tStatInfo.szRollbackGameLogSrl = szGameLogSrl;
            cContext.tStatInfo.nRollbackTime = NativeUtil.GetTimestamp();
        }

        public static void AddVVIPKillDeathRollBackLog(long lUSN, string szGameLogSrl, int nModeType,
            int nCurKill, int nCurDeath, int nAftKill, int nAftDeath, int nRollBackKill, int nRollBackDeath,
            int nCurModeKill, int nCurModeDeath, int nAftModeKill, int nAftModeDeath, bool bRollBackSuccess)
        {
            var bSuccess = CServerDataManager.AExecuteGameQuery(
                QUERY_LOG_VVIP_KILLDEATH_ROLLBACK, null, null,
                lUSN, szGameLogSrl, nModeType, 
                nCurKill, nCurDeath, nAftKill, nAftDeath, nRollBackKill, nRollBackDeath,
                nCurModeKill, nCurModeDeath, nAftModeKill, nAftModeDeath,
                bRollBackSuccess ? 1 : 0);

            if (!bSuccess)
            {
                CServerLog.GetLogger().error(
                    "[ExecuteQuery Failed] AddVVIPKillDeathRollBackLog | usn {0}",
                    lUSN);
            }
        }
    }
}