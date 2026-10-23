using System;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Special
{
    [PacketImpl(0x01, 0xf9, 0x04)]
    public class SET_CHATTING_COLOR : IPacketImplement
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
            // PROTO_COLOR_CHATTING_ITEM_C_REQ

            var nColor = pPackage.ReadByte();
            
            //var nSrl = CItemManager.GetItemSrlByFunction4(token.tStatInfo.lUSN, 14);
            var nSrl = -1;
            
            //var nSrl = pPackageReader.ReadLong();
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_UPDATE_PLAYER_COLOR, out var cParser,
                token.tStatInfo.nUserID, nSrl, nColor, 2);
            if (!bSuccess || cParser.Result != 1)
            {
                SendResultPacket(EResponse.ERROR, token);
                return;
            }
            
            if (!Enum.IsDefined(typeof(UCCCOLOR), nColor))
            {
                CServerLog.GetLogger().info($"[SET_CHATTING_COLOR] No Defined Color nColor {nColor}");
                return;
            }
            
            //var pPlayer = CPlayerManager.GetPlayer(token.tStatInfo.nUserID);
            token.tStatInfo.m_eChattingColor = (UCCCOLOR) nColor;
            CServerLog.GetLogger().info($"SET_CHATTING_COLOR USN {token.tStatInfo.nUserID} new color {(UCCCOLOR) nColor}");
            
            SendResultPacket(EResponse.NORMAL, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse result, CMMUserContext token)
        {
            try
            {
                // PROTO_COLOR_CHATTING_ITEM_RET
                var packet = new CPacketWriter(0x01, 0xf9, 0x05);
                packet.WriteInt((int)result);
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