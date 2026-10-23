using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Achievement
{
    [PacketImpl(0x0a, 0x10, 0x0a)]
    public class ACHIEVEMENT_GET_ACHIEVE_REQ : IPacketImplement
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
            // PROTOCOL_ACHIEVEMENT_GET_ACHIEVE_REQ
            CServerLog.GetLogger().info($"[{token.tStatInfo.nUserID}] ACHIEVEMENT_GET_ACHIEVE_REQ");

            //SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                // ACHIEVEMENT_GET_ACHIEVE_RES
                var pPacket = new CPacketWriter(0x0a, 0x10, 0x0c);
                
                pPacket.CopyToUserDataArea(token.tStatInfo.tAchieve.m_achieveDisplay);

                // achieveDisplayInfo
                //pPacket.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_SYSTEM); // category
                //pPacket.WriteInt(0x1a); // index
                //pPacket.WriteInt(4); // subindex
                
                // target achieveDisplayInfo
                //pPacket.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_SYSTEM); // category
                //pPacket.WriteInt(0x1a); // index
                //pPacket.WriteInt(4); // subindex
                
                // 2 achievement displays... same as in MMCONNECT
                
                CServer.SendMessage(token, pPacket);
                
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}