using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Storage
{
    [PacketImpl(0x0a, 0x0d, 0x05)]
    public class STORAGE_ITEM_MOVEMENT: IPacketImplement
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
            var StorageSRL = pPackage.ReadLong();
            var szItemID = pPackage.ReadString(11);
            SendData(token, StorageSRL, szItemID);
        }
        
        #endregion

        #region Send Result

        private void SendData(CMMUserContext token, long StorageSRL, string szItemID)
        {
            try
            {
                // PROTO_STORAGE_LIST_RESULT
                var packet = new CPacketWriter(0x0a, 0x0d, 0x06);
                packet.WriteInt(0); // m_nResult
                packet.WriteInt(1); // m_nStorageCount
                
                // MM_PK.StorageItemInven
                packet.WriteString(szItemID, 11);
                packet.WriteLong(412381); // InvenSrl
                for (var i = 0; i < 7; i++) // m_arrDefaultDressInvenSrl[7]
                {
                    packet.WriteLong(0);
                }
                
                for (var i = 0; i < 10; i++) // m_arrDefaultFuncInvenSrl[10]
                {
                    packet.WriteLong(0);
                }
                
                packet.WriteString("20200309103248"); // m_szEndDate
                packet.WriteInt(1); // m_nContinueFlag
                packet.WriteLong(StorageSRL);
                packet.WriteInt(0); // m_bExist
                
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