using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.ProtocolStruct.Achievement;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Achievement
{
    [PacketImpl(0x0a, 0x10, 0x07)]
    public class ACHIEVEMENT_SET_ACHIEVE_REQ : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }

        private enum eErrorCode
        {
            EC_SUCCESS,
            EC_ALREADY_SET = -1,
            EC_DONT_HAVE_ACHIEVE = -2,
            EC_NOT_INPROCESS = -3,
            EC_DATABASE_ERROR = -4,
            EC_UNKNOWN_ERROR = -5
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
            // PROTO_ACHIEVEMENT_SET_ACHIEVE_REQ
            var eType = (E_DISPLAY_ACHIEVE_TYPE) pPackage.ReadInt();
            var achievement_type = pPackage.ReadInt();
            var achievement_level = pPackage.ReadInt();
            CServerLog.GetLogger().info($"[REQ_ACHIEVE_CHANGE] USN {token.tStatInfo.nUserID}");
            SendGachaList(token, eType, achievement_type, achievement_level);
        }
        
        #endregion

        #region Send Result

        private void SendGachaList(CMMUserContext token, E_DISPLAY_ACHIEVE_TYPE eType, 
            int nAchieveIndex, int nAchieveSubIndex)
        {
            try
            {
                // PROTO_ACHIEVEMENT_SET_ACHIEVE_RES
                var packet = new CPacketWriter(0x0a, 0x10, 0x08);
                packet.WriteByte(1); // m_bSuccess
                packet.WriteInt((int) eErrorCode.EC_SUCCESS);
                packet.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_COMBAT);
                // PROTO_ACHIEVEMENT_SET_ACHIEVE_REQ
                packet.WriteInt((int) eType);
                packet.WriteInt(nAchieveIndex);
                packet.WriteInt(nAchieveSubIndex);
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