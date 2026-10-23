using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.ProtocolStruct;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Inventory
{
    [PacketImpl(0x01, 0xc8, 0x00)]
    public class INVEN_REQ : IPacketImplement
    {
        #region Shared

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
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext cContext)
        {
            var bInvenReset = pPackage.ReadUInt();
            //SendInventoryData(cContext);
        }
        
        #endregion

        #region Send Result

        private void SendInventoryData(CMMUserContext cContext)
        {
            try
            {
                /*var sColorQueryData = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_SELECT_USER_COLORSETTING,
                    cContext.tStatInfo.lUSN);
                if (sColorQueryData.iRowCount > 0)
                {
                    cContext.tStatInfo.m_eNameColor = (UCCCOLOR) Convert.ToInt32(sColorQueryData.data[0, 0]);
                    cContext.tStatInfo.m_eChattingColor = (UCCCOLOR) Convert.ToInt32(sColorQueryData.data[0, 1]);
                }*/

                // VVIP Upgraded Option
                var packet = new CPacketWriter(0x0a, 0x0e, 0x12);
                packet.WriteInt(1); // Count
                packet.WriteLong(15); // lSrl
                packet.WriteByte(10); // Eff 1 Lvl 
                packet.WriteByte(10); // Eff 2 Lvl
                packet.WriteByte(10); // Eff 3 Lvl
                packet.WriteShort(32); // Special effect id
                //CServer.SendMessage(token, packet);

                // Wave...? Card Item Id + Srl
                var packetd = new CPacketWriter(0x0e, 0x08, 0x01);
                packetd.WriteRaw("003930303030343133303100beb282ad000000003930303030343134303100bfb282ad000000003930303030343135303100c0b282ad000000003930303030343136303100c1b282ad000000003930303030343137303100c2b282ad000000003930303030343138303100c3b282ad000000003930303030343139303100c4b282ad000000003930303030343230303100c5b282ad000000003930303030343231303100c6b282ad000000003930303030353130303100c7b282ad000000003930303030353131303100c8b282ad00000000");
                //CServer.SendMessage(token, packetd);

                // Clan, unknown...
                // 5000....????
                
                // packet = new CPacketWriter(0x10, 0x01, 0x7f);
                // packet.WriteRaw("8813000000000000");
                // CServer.SendMessage(token, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}