using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x2d)]
    public class AL_USER_REWARD_STORAGE_REQ : IPacketImplement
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
            
            SendData(token);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token)
        {
            try
            {
                // PROTO_STORAGE_LIST_RESULT
                var tUserRewardStorageRet = new P_ATNM.PROTO_AUTOLEAGUE_USER_REWARD_STORAGE_RES();
                tUserRewardStorageRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tUserRewardStorageRet.m_dwStorageItemCnt = 1;
                tUserRewardStorageRet.m_arrRewardStorageItem = new P_ATNM.UserLeagueRewardStorage[512];
                
                for (var i = 0; i < 512; i++)
                {
                    tUserRewardStorageRet.m_arrRewardStorageItem[i].m_StorageSrl = (uint) (21311 + i);
                    tUserRewardStorageRet.m_arrRewardStorageItem[i].m_SubSrl = (uint) (231 + i);
                    tUserRewardStorageRet.m_arrRewardStorageItem[i].m_ItemID = "2010014801";
                    tUserRewardStorageRet.m_arrRewardStorageItem[i].m_IsReg = 1; // Reg = 1 Tour Reward / Cannot obtain
                    tUserRewardStorageRet.m_arrRewardStorageItem[i].m_dwLeagueIndex = 213;
                }
                
                
                var packet = new CPacketWriter(0x0a, 0x11, 0x2e);
                packet.CopyToUserDataArea(tUserRewardStorageRet);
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