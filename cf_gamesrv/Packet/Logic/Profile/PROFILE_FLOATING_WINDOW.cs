using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.System;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Profile
{
    [PacketImpl(0x01, 0xfb, 0x00)]
    public class PROFILE_FLOATING_WINDOW : IPacketImplement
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
            CServerLog.GetLogger().info("[PROFILE_FLOATING_WINDOW]");

            SendResultPacket(token);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext cContext)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0xfc, 0x00);
                packet.WriteInt(cContext.tStatInfo.nUserID);
                packet.WriteInt(0);
                packet.WriteString(cContext.tStatInfo.szCallName, 13);
                packet.WriteInt(cContext.tStatInfo.nKill); // Kill
                packet.WriteInt(cContext.tStatInfo.nDeath); // Death
                packet.WriteInt(cContext.tStatInfo.nWin); // Win
                packet.WriteInt(cContext.tStatInfo.nLose); // Lose
                
                packet.WriteInt(1); // Rank Match Type
                packet.WriteInt(0); // Grade Level
                packet.WriteInt(0); // Place
                packet.WriteInt(0); // Total Places
                
                packet.WriteInt(2); // Rank Match Type
                packet.WriteInt(0); // Grade Level
                packet.WriteInt(0); // Place
                packet.WriteInt(0); // Total Places
                
                packet.WriteInt(3); // Rank Match Type
                packet.WriteInt(0); // Grade Level
                packet.WriteInt(0); // Place
                packet.WriteInt(0); // Total Places
                
                packet.WriteInt(1); // ZM Level MAX = 50
                packet.WriteInt(0); // Current EXP
                packet.WriteInt(1);
                packet.WriteInt(32); // Aim EXP
                packet.WriteInt(CAchievementSystem.GetInstance().GetAchievementCount()); // Total achievements
                packet.WriteInt(cContext.tStatInfo.tAchieve.m_achieves.Count); // Current Achievement count
                
                CServer.SendMessage(cContext, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}