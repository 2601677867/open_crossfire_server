using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x45)]
    public class CLANMGR_GET_DELETE_MEMBER : IPacketImplement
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
            // P_IGC.PROTO_CLANMGR_GET_DELETE_MEMBER
            var eRequestType = (P_IGC.CLAN_MEMBER_STAT) pPackage.ReadByte();

            var tGetDeleteMemberRet = new P_IGC.PROTO_CLANMGR_GET_DELETE_MEMBER_RESULT();
            tGetDeleteMemberRet.nResult = P_IGC.GET_DELETE_MEMBER_RESULT.GET_DELETE_MEMBER_SUCCESS;
            tGetDeleteMemberRet.RequestType = eRequestType;
            tGetDeleteMemberRet.wCountOfList = 1;
            tGetDeleteMemberRet.tClanMemberInfo = new P_IGC.MemberStatInfo[tGetDeleteMemberRet.wCountOfList];
            tGetDeleteMemberRet.tClanMemberInfo[0].clan_key_ = 1231;
            tGetDeleteMemberRet.tClanMemberInfo[0].usn_ = 10004;
            tGetDeleteMemberRet.tClanMemberInfo[0].member_name_ = "[V]Alex";
            tGetDeleteMemberRet.tClanMemberInfo[0].reg_date_ = "20200226140419";
            tGetDeleteMemberRet.tClanMemberInfo[0].stat_ = eRequestType;

            SendData(token, tGetDeleteMemberRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_GET_DELETE_MEMBER_RESULT tGetDeleteMemberRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x46);
                packet.CopyToUserDataArea( tGetDeleteMemberRet );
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