using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x0f)]
    public class CLANMGR_GET_MYCLAN_MEMBER : IPacketImplement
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
            // CLAN_UNIT_INFO
            var byUnitLevel01 = pPackage.ReadByte();
            var byUnitLevel02 = pPackage.ReadByte();
            var byUnitLevel03 = pPackage.ReadByte();
            var byUnitLevel04 = pPackage.ReadByte();
            
            var tGetMyClanMemberRet = new P_IGC.PROTO_CLANMGR_GET_MYCLAN_MEMBER_RESULT();
            tGetMyClanMemberRet.nResult = P_IGC.GET_UNIT_MEMBER_RESULT.GET_MYCLAN_MEMBER_SUCCESS;
            tGetMyClanMemberRet.ClanUnitInfo = new CLAN_UNIT_INFO();
            tGetMyClanMemberRet.wCountOfLIst = 2;
            tGetMyClanMemberRet.tClanMemberInfo = new P_IGC.IN_CLAN_MEMBER_INFO[2];
            tGetMyClanMemberRet.tClanMemberInfo[0].lUsn = 10003;
            tGetMyClanMemberRet.tClanMemberInfo[0].ClanKey = 1231;
            tGetMyClanMemberRet.tClanMemberInfo[0].ucLevel = 100;
            tGetMyClanMemberRet.tClanMemberInfo[0].nPower = 912831;
            tGetMyClanMemberRet.tClanMemberInfo[0].szLastDate = "20200225213411";
            tGetMyClanMemberRet.tClanMemberInfo[0].szRegDate = "20200225213411";
            tGetMyClanMemberRet.tClanMemberInfo[0].szMemberNick = "[DEV]Red_K";
            tGetMyClanMemberRet.tClanMemberInfo[0].UnitInfo = new CLAN_UNIT_INFO();
            tGetMyClanMemberRet.tClanMemberInfo[0].ucGrade = P_IGC.CLAN_GRADE.E_CLAN_GRADE_MASTER;
            
            tGetMyClanMemberRet.tClanMemberInfo[1].lUsn = 10004;
            tGetMyClanMemberRet.tClanMemberInfo[1].ClanKey = 1231;
            tGetMyClanMemberRet.tClanMemberInfo[1].szMemberNick = "[V]Alex";
            
            SendData(token, tGetMyClanMemberRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_GET_MYCLAN_MEMBER_RESULT tGetMyClanMemberRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x10);
                packet.CopyToUserDataArea( tGetMyClanMemberRet );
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