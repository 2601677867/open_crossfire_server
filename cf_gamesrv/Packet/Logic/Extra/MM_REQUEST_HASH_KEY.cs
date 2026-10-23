using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Extra
{
    [PacketImpl(0x0a, 0x1f, 0x00)]
    public class MM_REQUEST_HASH_KEY : IPacketImplement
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
            var cFirst = pPackage.ReadByte();
            var cSecond = pPackage.ReadByte();
            var cThird = pPackage.ReadByte();
            pPackage.ReadByte(); // 1
            CServerLog.GetLogger().info("OnReqMMHashKey cFirst {0} , cSecond {1} , cThird {2}", 
                cFirst, cSecond, cThird);

            if (cFirst == 0 && cSecond == 0 && cThird == 0) return;
            
            SendResultPacket(token, cFirst, cSecond, cThird);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token, byte cFirst, byte cSecond, byte cThird)
        {
            try
            {
                var CPacketWriter = new CPacketWriter(0x0a, 0x1f, 0x01);
                CPacketWriter.WriteByte(cFirst);
                CPacketWriter.WriteByte(cSecond);
                CPacketWriter.WriteByte(cThird);
                //CPacketWriter.WriteInt(0x093be171);
                CPacketWriter.WriteInt(CRandomUtil.GetRandomNumber());
                
                CServer.SendMessage(token, CPacketWriter);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}