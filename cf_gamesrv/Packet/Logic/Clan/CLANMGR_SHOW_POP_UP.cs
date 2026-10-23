using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x47)]
    public class CLANMGR_SHOW_POP_UP : IPacketImplement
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
            pPackage.ReadLong(); // USN
            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                var tShowPopUpResult = new P_IGC.PROTO_CLANMGR_SHOW_POP_UP_RESULT();
                tShowPopUpResult.nResult = P_IGC.SHOW_POP_UP_RESULT.SHOW_POP_UP_SUCCESS;
                tShowPopUpResult.wCountOfList = 0;
                tShowPopUpResult.PopUpInfo = new P_IGC.USER_POP_UP_INFO[100];
                tShowPopUpResult.PopUpInfo[0].PopUpType = P_IGC.E_CLAN_POPUP.E_CLAN_POPUP_KICKED;
                tShowPopUpResult.PopUpInfo[0].Param01 = 0;
                tShowPopUpResult.PopUpInfo[0].Param02 = 0;
                tShowPopUpResult.PopUpInfo[0].Param03 = 0;
                
                var packet = new CPacketWriter(0x10, 0x01, 0x48); // PROTO_CLANMGR_SHOW_POP_UP_RESULT
                packet.CopyToUserDataArea( tShowPopUpResult, tShowPopUpResult.GetSize() );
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