using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Protocol;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.AutoLeague
{
    [PacketImpl(0x0a, 0x11, 0x39)]
    public class AL_STORAGE_TO_MASTER_INVENTORY_REQ : IPacketImplement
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
            var lSrl = pPackage.ReadUInt();
            SendData(token, lSrl);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, uint lSrl)
        {
            try
            {
                var tToMasterInvenRet = new P_ATNM.PROTO_AUTOLEAGUE_STORAGE_TO_MASTER_INVENTORY_RES();
                tToMasterInvenRet.eResult = P_ATNM.PROTOCOL_MM_AUTOLEAGUE_RESULT_TYPE.MM_AUTOLEAGUE_RESULT_SUCCESS;
                tToMasterInvenRet.m_dwStorageSrl = lSrl;
                tToMasterInvenRet.m_dwRewardInvenCount = 0;
                tToMasterInvenRet.m_RewardItem = new P_ATNM.GiveRewardItem[30];
                tToMasterInvenRet.m_RewardItem[0].m_nItemIndex = 205;
                tToMasterInvenRet.m_RewardItem[0].m_nInvenSrl = 12341;
                tToMasterInvenRet.m_RewardItem[0].m_szItemID = "2010013601";
                tToMasterInvenRet.m_RewardItem[0].m_nDefaultDressInvenSrl = new long[7];
                tToMasterInvenRet.m_RewardItem[0].m_nDefaultFuncInvenSrl = new long[10];
                
                var packet = new CPacketWriter(0x0a, 0x11, 0x3a);
                packet.CopyToUserDataArea(tToMasterInvenRet);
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