using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x31)]
    public class AL_CREATELEAGUE_BEFINFO_REQ : IPacketImplement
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
                SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SERVER_ERROR, token);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext token)
        {
            //SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SERVER_NOT_CONNECTED, token);
            SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS, token);
        }
        
        #endregion

        #region Send Result

        private void memset(ref byte[] arr, byte val)
        {
            for (var i = 0; i < arr.Length; i++)
            {
                arr[i] = val;
            }
        }

        private void SendResult(P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE eResult, CMMUserContext token)
        {
            try
            {
                // PROTO_AUTOLEAGUE_CREATELEGUE_BEFINFO_RES
                var tBefInfoRet = new P_ATNM.PROTO_AUTOLEAGUE_CREATELEGUE_BEFINFO_RES();
                
                tBefInfoRet.m_arrEnableMatch = new byte[168];
                memset(ref tBefInfoRet.m_arrEnableMatch, 1);
                
                tBefInfoRet.m_arrEnableCreateCount = new uint[3];
                tBefInfoRet.m_arrEnableCreateCount[0] = 49; // 50
                tBefInfoRet.m_arrEnableCreateCount[1] = 97; // 100
                tBefInfoRet.m_arrEnableCreateCount[2] = 99; // 100
                tBefInfoRet.m_EnableCreateTime = new SYSTEMTIME()
                {
                    wYear = (ushort) DateTime.Now.Year,
                    wMonth = (ushort) DateTime.Now.Month,
                    wDay = (ushort) DateTime.Now.Day,
                };

                var packet = new CPacketWriter(0x0a, 0x11, 0x32);
                packet.CopyToUserDataArea(tBefInfoRet);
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