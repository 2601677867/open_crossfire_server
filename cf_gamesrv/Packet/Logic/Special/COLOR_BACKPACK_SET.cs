using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Special
{
    [PacketImpl(0x01, 0xf9, 0x0b)]
    public class COLOR_BACKPACK_SET : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR,
            UNK2,
            UNK3,
            UNK4,
            UNK5,
            PLEASE_WAIT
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
            if (!COperationGap.CheckGap(token.nClientKey, COperationGap.EOpCode.COLOR_BACKPACK_SET, 60))
            {
                SendResultPacket(EResponse.PLEASE_WAIT, token);
                return;
            }
            
            var nSrl = pPackage.ReadLong();
            var nChattingColor = pPackage.ReadByte();
            var nNameColor = pPackage.ReadByte();
            
            //var nSrl = CItemManager.GetItemSrlByFunction4(token.iPlayer.nUSN, 144);
            
            //var nSrl = pPackageReader.ReadLong();

            if (!Enum.IsDefined(typeof(UCCCOLOR), (int)nNameColor))
            {
                CServerLog.GetLogger().info($"[NEW_SET_NAME_COLOR] No Defined Color nNameColor {nNameColor}");
                return;
            }
            
            if (!Enum.IsDefined(typeof(UCCCOLOR), (int)nChattingColor))
            {
                CServerLog.GetLogger().info($"[NEW_SET_CHATTING_COLOR] No Defined Color nChattingColor {nChattingColor}");
                return;
            }
            
            var bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_UPDATE_PLAYER_COLOR, out var cParser,
                token.tStatInfo.nUserID, nSrl, nNameColor, 1);
            if (!bSuccess || cParser.Result != 1)
            {
                SendResultPacket(EResponse.ERROR, token);
                return;
            }
            
            bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_UPDATE_PLAYER_COLOR, out cParser,
                token.tStatInfo.nUserID, nSrl, nChattingColor, 2);
            if (!bSuccess || cParser.Result != 1)
            {
                SendResultPacket(EResponse.ERROR, token);
                return;
            }
            
            //var pPlayer = CPlayerManager.GetPlayer(token.tStatInfo.nUserID);
            token.tStatInfo.m_eNameColor = (UCCCOLOR) nNameColor;
            token.tStatInfo.m_eChattingColor = (UCCCOLOR) nChattingColor;
            CServerLog.GetLogger().info($"NEW_SET_COLOR USN {token.tStatInfo.nUserID}" +
                                     $" new nameColor {(UCCCOLOR) nNameColor} chatting {(UCCCOLOR) nChattingColor}");
            
            SendResultPacket(EResponse.NORMAL, token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse result, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0xf9, 0x0c);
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