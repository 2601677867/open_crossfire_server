using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x4d)]
    public class CLANMGRSERVER_GET_CLAN_LOG : IPacketImplement
    {
       #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }

        public void ProcessPacket(byte[] buff, CMMUserContext token)
        {
            //if (buff.Length != ?) { SetLastResult(EPacketError.INCORRECT_PACKET_LENGTH); return; }
            if (token.tStatInfo.nUserID == -1)
            {
                return;
            }

            try
            {
                __DoInternalProcessPacket(new CBufferReader(buff), token);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                //SendResultPacket(EResponse.ERROR);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {

            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var tGetClanLogRet = new P_IGC.PROTO_CLANMGRSERVER_GET_CLAN_LOG_RESULT();
                tGetClanLogRet.nResult = P_IGC.GET_CLAN_LOG_RESULT.GET_CLAN_LOG_SUCCESS;
                tGetClanLogRet.wCountOfList = 10;
                tGetClanLogRet.tClanLogInfo = new P_IGC.IN_CLAN_LOG_INFO[tGetClanLogRet.wCountOfList];

                for (var i = 0; i < 10; i++)
                {
                    tGetClanLogRet.tClanLogInfo[i].szBossNick = "[DEV]Red_K";
                    tGetClanLogRet.tClanLogInfo[i].szNick = "[V]Alex";
                    tGetClanLogRet.tClanLogInfo[i].szDate = "20200225220712";
                
                    // nGroupType_nActionKey
                    // 1_0 Player Exit, 1_1 Player Join
                    // 2_0 Refuse Join, 2_1 Accept Join
                    // 3_0 Banish ,     3_1 Forever Banish, 3_2 Cancel Forever Banish
                    // 4_X Expand to nParam01, 
                    // 5_0 Change Clan Name to szParam02, 5_1 Change Clan Medal, 5_2 Change Active Area, 5_3 Change Clan Intro
                    // 6_X, 7_X Change Level Setting
                    // 8_X Change Unit
                    // 9_0 Transfer Leader 7 Day, 9_1 Transfer Leader
                    // 10_X Auto Transfer Leader
                    // 11_X Change Join Requirement -> Not requiring identification
                    // 12_X Change Join Requirement -> Requiring identification
                    // 13_X Buy Clan Medal
                    // 14_X Level Up
                    // 15_X Level Down
                
                    tGetClanLogRet.tClanLogInfo[i].nActionKey01 = 0;
                    tGetClanLogRet.tClanLogInfo[i].Grade = P_IGC.CLAN_GRADE.E_CLAN_GRADE_STAFF_01;
                    tGetClanLogRet.tClanLogInfo[i].ucGroupType = 8;
                
                    tGetClanLogRet.tClanLogInfo[i].nParam01 = 123;
                    tGetClanLogRet.tClanLogInfo[i].szParam02 = "";
                }
                
                var packet = new CPacketWriter(0x10, 0x01, 0x4e);
                packet.CopyToUserDataArea( tGetClanLogRet );
                CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}