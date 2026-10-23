using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x0d)]
    public class AL_CREATELEAGUE_REQ : IPacketImplement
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
            //var tCreateReq = pPackage.ReadStruct<P_ATNM.PROTO_AUTOLEAGUE_CREATELEAGUE_REQ>();
            
            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                // PROTO_AUTOLEAGUE_CREATELEAGUE_RES
                var tCreateRet = new P_ATNM.PROTO_AUTOLEAGUE_CREATELEAGUE_RES();
                tCreateRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                
                var packet = new CPacketWriter(0x0a, 0x11, 0x0e);
                packet.CopyToUserDataArea(tCreateRet);
                CServer.SendMessage(token, packet);
                
                // PROTO_AUTOLEAGUE_CREATELEAGUE_CMD
                var tCreateCmd = new P_ATNM.PROTO_AUTOLEAGUE_CREATELEAGUE_CMD();
                
                packet = new CPacketWriter(0x0a, 0x11, 0x24);
                packet.CopyToUserDataArea(tCreateCmd);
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