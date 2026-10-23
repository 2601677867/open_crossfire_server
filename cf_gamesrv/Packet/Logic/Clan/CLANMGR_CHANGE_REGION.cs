using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Clan
{
    [PacketImpl(0x10, 0x01, 0x29)]
    public class CLANMGR_CHANGE_REGION : IPacketImplement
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
            var nRegion = pPackage.ReadUShort();
            
            var tChangeRegionRet = new P_IGC.PROTO_CLANMGR_CHANGE_REGION_RESULT();
            tChangeRegionRet.nResult = P_IGC.CHANGE_REGION_RESULT.CHANGE_REGION_SUCCESS;
            tChangeRegionRet.nRegion = nRegion;
            
            SendData(token, tChangeRegionRet);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, P_IGC.PROTO_CLANMGR_CHANGE_REGION_RESULT tChangeRegionRet)
        {
            try
            {
                var packet = new CPacketWriter(0x10, 0x01, 0x2a);
                packet.CopyToUserDataArea( tChangeRegionRet );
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