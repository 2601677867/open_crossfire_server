using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x2B)]
    public class CLANMGR_GET_WAIT_MEMBER : IPacketImplement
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
            var tGetWaitMemberRet = new P_IGC.PROTO_CLANMGR_GET_WAIT_MEMBER_RESULT();
            tGetWaitMemberRet.nResult = P_IGC.GET_WAIT_MEMBER_RESULT.GET_WAIT_MEMBER_SUCCESS;
            tGetWaitMemberRet.wCountOfList = 1;
            tGetWaitMemberRet.tClanMemberInfo = new P_IGC.IN_CLAN_MEMBER_INFO[tGetWaitMemberRet.wCountOfList];
            tGetWaitMemberRet.tClanMemberIntro = new P_IGC.WAIT_MEMBER_INTRO_INFO[tGetWaitMemberRet.wCountOfList];

            for (var i = 0; i < 1; i++)
            {
                tGetWaitMemberRet.tClanMemberIntro[i].usn = (ulong) (10005 + i);
                tGetWaitMemberRet.tClanMemberIntro[i].intro = "Hello. I want to join this clan. Please accept.";
                
                tGetWaitMemberRet.tClanMemberInfo[i].lUsn = (ulong) (10005 + i);
                tGetWaitMemberRet.tClanMemberInfo[i].szMemberNick = "[Bot] ClanAI" + (i + 1).ToString();
                tGetWaitMemberRet.tClanMemberInfo[i].ucLevel = 31;
            }

            SendData(token, tGetWaitMemberRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_GET_WAIT_MEMBER_RESULT tGetWaitMemberRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x2C);
                packet.CopyToUserDataArea( tGetWaitMemberRet );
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