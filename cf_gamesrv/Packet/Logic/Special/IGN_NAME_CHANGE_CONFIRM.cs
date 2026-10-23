using System;
using System.Linq;
using System.Text;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using DBGWMGR;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Special
{
    [PacketImpl(0x0A, 0x17, 0x03)]
    public class IGN_NAME_CHANGE_CONFIRM : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR,
            USED,
            BAD_SYMBOL,
            UNAVAILABLE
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
            var sItemCode = pPackage.ReadString(6);
            var nSrl = pPackage.ReadLong();
            var sNewIGN = pPackage.ReadString(13);
            
            //if (!CItemManager.SrlExistsInUserStorage(token.tStatInfo.lUSN, nSrl))
            //{
            //    SendResultPacket(EResponse.ERROR, token);
            //    return;
            //}
            
            var eResult = IGN_NAME_CHANGE_CHECK.CheckNameAvailable(sNewIGN);

            if (eResult == IGN_NAME_CHANGE_CHECK.ECheckNameState.AVAILABLE)
            {
                var bSuccess = CServerDataManager.ExecuteGameSP(
                    E_GDBGW_DEFS.STORE_USE_CHANGE_NICK, out var cParser,
                    token.tStatInfo.nUserID, token.tStatInfo.szCallName, sNewIGN, sItemCode, nSrl);

                if (!bSuccess)
                {
                    SendResultPacket(EResponse.ERROR, token);
                    return;
                }

                if (cParser.Result != 1)
                {
                    CServerLog.GetLogger().error($"IGN_NAME_CHANGE_CONFIRM DataSet Result = {cParser.Result}!!!");
                    SendResultPacket(EResponse.ERROR, token);
                    return;
                }
                
                token.tStatInfo.szCallName = sNewIGN;
            }

            if (eResult != IGN_NAME_CHANGE_CHECK.ECheckNameState.AVAILABLE)
            {
                if (eResult == IGN_NAME_CHANGE_CHECK.ECheckNameState.USED)
                {
                    SendResultPacket(EResponse.USED, token);
                }
                else if (eResult == IGN_NAME_CHANGE_CHECK.ECheckNameState.BAD_SYMBOL)
                {
                    SendResultPacket(EResponse.BAD_SYMBOL, token);
                }
                else
                {
                    SendResultPacket(EResponse.UNAVAILABLE, token);
                }
                
                return;
            }

            SendResultPacket(EResponse.NORMAL, token);
        }

        #endregion

        #region Send Result

        private void SendResultPacket(EResponse result, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x17, 0x04);
                packet.WriteInt((int) result);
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