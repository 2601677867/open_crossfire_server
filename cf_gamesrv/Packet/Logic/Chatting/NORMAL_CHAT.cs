using System;
using System.Runtime.InteropServices;
using cf_gamesrv.Config;
using cf_gamesrv.Log;
using cf_gamesrv.Manager;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Network.Packet;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;
using Network.Server;
using Network.SharedFolder;

namespace cf_gamesrv.Packet.Logic.Chatting
{
    [PacketImpl(0x02, 0x00, 0x00)]
    public class NORMAL_CHAT : IPacketImplement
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

        private void DecryptProtoPacket(ref byte[] aData, byte[] aKey, int nLength)
        {
            var byLast = aData[0];
            aData[0] ^= aKey[0];
            for (var i = 1; i < nLength; i ++)
            {
                var byTemp = aData[i];
                aData[i] ^= (byte) (aKey[i & 7] ^ byLast);
                byLast = byTemp;
            }
        }
        
        private unsafe TStruct ByteArrToStruct<TStruct>(byte[] aData) where TStruct : struct
        {
            fixed (byte* ptr = &aData[0])
            {
                return (TStruct)Marshal.PtrToStructure((IntPtr)ptr, typeof(TStruct));
            }
        }
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext cContext)
        {
            // TODO: Chatting gap & block

            /*var szContent = "";
            var aData = pPackage.GetData();
            if (aData[aData.Length - 1] == 0x00)
            {    
                var tChatting = pPackage.CopyDataFromUserArea<CHATTING_PK.PROTO_NORMAL_CHATTING>();
                szContent = tChatting.szContent;
            }
            else // encrypted
            {
                cContext.SetChattingKey(112234164);
                DecryptProtoPacket(ref aData, cContext.aChattingKey, aData.Length);
                string Func()
                {
                    return CServer.ByteArr2Hex(aData);
                }

                CServerLog.GetLogger().packet_trace(Func);
                cContext.lChattingKey += (ulong) (pPackage.GetLength() - 15);
                var tChattingEnc = ByteArrToStruct<CHATTING_PK.PROTO_ENCRYPTED_CHATTING>(aData);
                if (tChattingEnc.byFirst == 0x02 && tChattingEnc.bySecond == 0x00 && tChattingEnc.byThird == 0x00)
                {
                    szContent = NativeUtil.BArrToStr(tChattingEnc.m_szContent);
                }
            }*/

            pPackage.ReadByte(); // length
            var szContent = pPackage.ReadString(200);
            
            //Console.WriteLine(szContent);
                
            //var content = pPackage.ReadString();

            CServerLog.PrintChatHistory("[NORMAL] ({0},{1},{2}) {3} : {4}", 
                cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID,
                cContext.tStatInfo.bJoined ? "Y" : "N", cContext.tStatInfo.szCallName, szContent);

            try
            {
                if (szContent.StartsWith("/"))
                {
                    string szCommandResult;
                    if (cContext.tStatInfo.bSupervisor)
                    {
                        szCommandResult = CCommandSystem.ProcessSupervisorCommand( cContext, szContent );
                    }
                    else
                    {
                        szCommandResult = CCommandSystem.ProcessCommand( cContext, szContent );
                    }

                    if (!string.IsNullOrEmpty(szCommandResult))
                    {
                        SendCommandResult(szCommandResult, cContext);
                    }
                }
            }
            catch (Exception e)
            {
                SendCommandResult("Command Parse ERROR!!!", cContext);
                CServerLog.GetLogger().error("{0} Error: {1}\r\n{2}", szContent, e.Message, e.StackTrace);
            }

            SendToAnother(szContent, cContext);
        }
        
        #endregion

        #region Send Result

        private void SendCommandResult(string sContent, CMMUserContext token)
        {
            var packet = new CPacketWriter(0x02, 0x01, 0x00);
            packet.WriteByte(0);
            packet.WriteByte(0); // greenCommunity = 1, vip = 2
            packet.WriteByte(0); // vipLevel
            packet.WriteByte((byte) UCCCOLOR.LIGHT_PINK);
            packet.WriteByte((byte) UCCCOLOR.LIGHT_PINK);
            packet.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_NONE);
            packet.WriteInt(0);
            packet.WriteInt(0);
            packet.WriteLong(-1);
            packet.WriteString("Server", 13);
            packet.WriteString(sContent);

            CServer.SendMessage(token, packet);
        }

        public static void SendToAnother(string sContent, CMMUserContext cContext, bool bSendToAll = false)
        {
            try
            {
                var packet = new CPacketWriter(0x02, 0x01, 0x00);
                packet.WriteByte(cContext.tStatInfo.bSupervisor ? (byte) 1 : (byte) 0);
                packet.WriteByte(cContext.tStatInfo.bSpecialUser ? (byte)2 : (byte)0);
                packet.WriteByte(cContext.tStatInfo.byVIPLevel); // vipLevel
                packet.WriteByte((byte)cContext.tStatInfo.m_eChattingColor);
                packet.WriteByte((byte)cContext.tStatInfo.m_eNameColor);
                packet.WriteInt((int)cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_category);
                packet.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nIndex); // achieve index
                packet.WriteInt(cContext.tStatInfo.tAchieve.m_achieveDisplay[0].m_nSubIndex); // achieve level
                packet.WriteLong(cContext.tStatInfo.nUserID); // USN, can be 0
                packet.WriteString(cContext.tStatInfo.szCallName, 13);
                packet.WriteString(sContent);

                if (bSendToAll)
                {
                    foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                    {
                        var pToken = (CMMUserContext) userTokenBase;
                        if (pToken != null && pToken.tStatInfo.nUserID != -1)
                            CServer.SendMessage(pToken, packet);
                    }

                    return;
                }

                foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                {
                    var pToken = (CMMUserContext) userTokenBase;
                    if (pToken.tStatInfo.nChannelID == cContext.tStatInfo.nChannelID && 
                        pToken.tStatInfo.nRoomID == cContext.tStatInfo.nRoomID &&
                        pToken.tStatInfo.bJoined == cContext.tStatInfo.bJoined && // current game status
                        pToken.tStatInfo.nUserID != cContext.tStatInfo.nUserID)
                        CServer.SendMessage(pToken, packet);
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}