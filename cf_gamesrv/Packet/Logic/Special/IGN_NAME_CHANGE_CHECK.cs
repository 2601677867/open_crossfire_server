using System;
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
    [PacketImpl(0x0A, 0x17, 0x01)]
    public class IGN_NAME_CHANGE_CHECK : IPacketImplement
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
        
        public enum ECheckNameState
        {
            AVAILABLE,
            CONTINUOUS_SYMBOL,
            USED,
            NICK_IS_NULL,
            HAS_SPACE,
            BAD_SYMBOL,
            NICK_BANNED,
            TOO_SHORT,
            ERROR // not defined in CShell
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
            var nSrl = pPackage.ReadLong();

            //if (!CItemManager.SrlExistsInUserStorage(token.tStatInfo.lUSN, nSrl))
            {
                SendResultPacket(EResponse.ERROR, token);

                return;
            }
            
            var sNewIGN = pPackage.ReadString(13);

            var eResult = CheckNameAvailable(sNewIGN);

            if (eResult != ECheckNameState.AVAILABLE)
            {
                if (eResult == ECheckNameState.USED)
                {
                    SendResultPacket(EResponse.USED, token);
                }
                else if (eResult == ECheckNameState.BAD_SYMBOL)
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

            //MM_RETURN.SendResultPacket(token);
        }
        
        public static ECheckNameState CheckNameAvailable(string name)
        {
            var BAD_SYMBOL = new[]
            {
                '(', ',', '/', '?', ';', ':', '‘', '“', '{', '}', '+',
                '=', '(', ')', '!', '@', '#', '$', '%', '^', '&', '\\', '|', '`', '~', ')'
            };

            if (name.Length < 3) return ECheckNameState.TOO_SHORT;

            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_SELECT_ABUSE_NICKNAME_LIST, out var cParser, 
                name);
            if (!bSuccess) return ECheckNameState.ERROR;
            
            var nameByteArr = Encoding.Default.GetBytes(name);
            var name_base64 = Convert.ToBase64String(nameByteArr).Trim('=');
            while (cParser.Peek())
                if (name_base64 == cParser.GetString(1))
                    return ECheckNameState.NICK_BANNED;

            if (name.IndexOfAny(BAD_SYMBOL) != -1) return ECheckNameState.BAD_SYMBOL;
            if (name.IndexOf(' ') != -1) return ECheckNameState.HAS_SPACE;
            if (name == "") return ECheckNameState.NICK_IS_NULL;

            bSuccess = CServerDataManager.ExecuteGameSP(
                E_GDBGW_DEFS.STORE_CHECK_USER_NICK, out cParser,
                Convert.ToBase64String(nameByteArr));
            if (!bSuccess) return ECheckNameState.ERROR;
            
            switch (cParser.Result)
            {
                case -1:
                    CServerLog.GetLogger().warn("Execute Query Error [Q8]");
                    return ECheckNameState.ERROR;
                case -2:
                case -3:
                    return ECheckNameState.USED;
            }

            for (var i = 1; i < name.Length; i++)
                if (name[i] == name[i - 1] && name[i].ToString().IndexOfAny(BAD_SYMBOL) != -1)
                    return ECheckNameState.CONTINUOUS_SYMBOL;

            return ECheckNameState.AVAILABLE;
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(EResponse result, CMMUserContext token)
        {
            try
            {
                var packet = new CPacketWriter(0x0a, 0x17, 0x02);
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