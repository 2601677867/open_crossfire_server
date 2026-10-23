using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x4F)]
    public class CLANMGR_INCREASE_PERSON : IPacketImplement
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
            // P_IGC.PROTO_CLANMGR_INCREASE_PERSON
            var nInvenSrl = pPackage.ReadLong();
            var UseItemCount = pPackage.ReadUShort();
            var ssCurrentPerson = pPackage.ReadShort();
            var ssMaxPerson = pPackage.ReadShort();
            
            var tIncreasePersonRet = new P_IGC.PROTO_CLANMGR_INCREASE_PERSON_RESULT();
            tIncreasePersonRet.nResult = P_IGC.INCREASE_PERSON_RESULT.INCREASE_PERSON_SUCCESS;
            tIncreasePersonRet.nInvenSrl = nInvenSrl;
            tIncreasePersonRet.nGauge = 100; // Remained Item Count
            tIncreasePersonRet.ssMaxPerson = ssMaxPerson;
            tIncreasePersonRet.ucUnitCount = 30;
            
            SendData(token, tIncreasePersonRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_INCREASE_PERSON_RESULT tIncreasePersonRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x50);
                packet.CopyToUserDataArea( tIncreasePersonRet );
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