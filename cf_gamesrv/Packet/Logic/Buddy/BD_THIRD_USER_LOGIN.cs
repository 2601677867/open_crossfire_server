using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons.Native;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Buddy
{
    [PacketImpl(0x0a, 0x00, 0x00)]
    public class NEW_BUDDY_THIRD_USER_LOGIN : IPacketImplement
    {
        #region Shared
        
        private enum EResponse
        {
            NORMAL,
            ERROR
        }

        public void ProcessPacket(byte[] buff, CMMUserContext token)
        {
            if (token.tStatInfo.nUserID == -1) return;
    
            try
            {
                __DoInternalProcessPacket(new CBufferReader(buff), token);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion

        #region Internal Methods
        
        private void __DoInternalProcessPacket(CBufferReader pPackage, CMMUserContext cContext)
        {
            var tLocalLogin = new BUDDY_PK.PROTO_NEW_BUDDY_INTERNAL_SECOND_LOGIN();

            tLocalLogin.iCurTime = NativeUtil.GetTickCount();
            tLocalLogin.iClientKey = cContext.nClientKey;
            tLocalLogin.lUSN = cContext.tStatInfo.nUserID;
            tLocalLogin.byLevel = (byte) cContext.tStatInfo.nLevel;
            NativeUtil.strncpy(ref tLocalLogin.aszCallName, cContext.tStatInfo.szCallName, P_SZ.SF_MAX_CHARACTER_NAME_LENGTH);
            NativeUtil.strncpy(ref tLocalLogin.aszClanID, cContext.tStatInfo.szClanID, P_SZ.MAX_CLANID_LENGTH);
            NativeUtil.strncpy(ref tLocalLogin.tUserDetailInfo.aszNameCardItemCode, cContext.tStatInfo.szNameCardItemCode, P_SZ.MAX_ITEM_CODE);
            tLocalLogin.tUserDetailInfo.byMainBadgeType = 0;
            tLocalLogin.tUserDetailInfo.byMainBadgeLevel = 1;
            tLocalLogin.tUserDetailInfo.byCallNameColorIndex = (byte) cContext.tStatInfo.m_eNameColor;
            tLocalLogin.tUserDetailInfo.tAchieveDisplayInfo = cContext.tStatInfo.tAchieve.m_achieveDisplay[0];
            tLocalLogin.tUserDetailInfo.wFameGrade = 0;

            CServerLog.GetLogger().info("OnLocalUserLogin - USN: {0}", cContext.tStatInfo.nUserID); 
            CBuddyRelayClient.GetInstance().InternalPushPacket(BUDDY_PK.PROTOCOL_NEW_BUDDY_INTERNAL_SECOND_LOGIN, tLocalLogin);

            //SendResultPacket(cContext);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext token)
        {
            try
            {
                // buddy group info
                var CPacketWriter = new CPacketWriter(0xc4, 0x04, 0x4d);
                CPacketWriter.WriteByte(1); // bViewOffline
                // Default Grouping...
                CPacketWriter.WriteString("VE1Q\0JOIN CF_", 13);
                CPacketWriter.WriteByte(0);
                
                //CPacketWriter.CreateBuffer(140);
                
                //packet.WriteString("TestGroup", 13);
                //packet.WriteByte(0); // IsNotifyOnlineGroupMembers
                
                //CPacketWriter.FinishBuffer();
                
                CServer.SendMessage(token, CPacketWriter);
                
                // Buddy lists
                CPacketWriter = new CPacketWriter(0xc0, 0x00, 0xca);
                CPacketWriter.WriteLong(token.tStatInfo.nUserID);
                CPacketWriter.WriteInt(1); // Buddy Count
                
                //CPacketWriter.CreateBuffer(129); // 121
                
                CPacketWriter.WriteLong(10004); // lUSN
                CPacketWriter.WriteByte(102); // userlevel
                CPacketWriter.WriteString("[P]CFStar*", 13); // szNickName
                CPacketWriter.WriteLong(0); // clanKey
                
                CPacketWriter.WriteByte(0xFE); // Sometimes 0xf6, 
                CPacketWriter.WriteByte(0xFE);
                CPacketWriter.WriteByte(0xFE);
                
                CPacketWriter.WriteShort(1); // szNameCardIndex, have = 1??? (unconfirmed!!!)
                CPacketWriter.WriteString("", 6); // szNameCardItemCode
                
                CPacketWriter.WriteByte(0); // Badge Type
                CPacketWriter.WriteByte(0); // Badge Level
                
                CPacketWriter.WriteByte(0); // ColorNameIndex
                CPacketWriter.WriteByte(0); // bSpecialUser
                CPacketWriter.WriteByte(0); // bSpecialUserLev?
                CPacketWriter.WriteByte(0); // GreenCommunity?
                
                CPacketWriter.WriteInt(-1); // nAchieveCallNameEffectValue
                CPacketWriter.WriteInt(-1); // nAchieveNameCardEffectValue
                
                // achieveDisplayInfo
                CPacketWriter.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_NONE); // category
                CPacketWriter.WriteInt(0); // index
                CPacketWriter.WriteInt(0); // subindex
                
                // achieveDisplayInfo
                CPacketWriter.WriteInt(0); // category
                CPacketWriter.WriteInt(0); // index
                CPacketWriter.WriteInt(0); // subindex
                
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteInt(-1);
                CPacketWriter.WriteByte(20); // Ranking Level
                CPacketWriter.WriteByte(1); // bDisplayRankingLevel

                CPacketWriter.WriteInt(0); // Group Number
                CPacketWriter.WriteByte((byte) E_BUDDY_STATE.STATE_OFFLINE);
                CPacketWriter.WriteInt(60 * 60 * 24 * 3); // Offline Time
                CPacketWriter.WriteString("TestMemoName", 33);
                
                //CPacketWriter.FinishBuffer();

                CServer.SendMessage(token, CPacketWriter);

                // if player is offline, send this packet, or else use another packet header below
                // OR the player ticked the reminding option for groups
                CPacketWriter = new CPacketWriter(0xc0, 0x01, 0x2d);
                CPacketWriter.WriteLong(10004);
                CPacketWriter.WriteByte(0xFF);
                CPacketWriter.WriteByte(0xFF);
                CPacketWriter.WriteByte(0xFF);
                CPacketWriter.WriteByte((byte) E_BUDDY_STATE.STATE_OFFLINE);
                CPacketWriter.WriteInt(0); // Offline Time?
                CPacketWriter.WriteInt(60 * 60 * 24 * 3);
                CServer.SendMessage(token, CPacketWriter);
                
                CPacketWriter = new CPacketWriter(0xc0, 0x01, 0x36);
                CPacketWriter.WriteInt(589 | 1024); // Flag
                CPacketWriter.WriteLong(10004);
                
                CPacketWriter.WriteByte(0); // userlevel
                CPacketWriter.WriteString("", 13); // szNickName
                
                CPacketWriter.WriteLong(0); // Clan Key
                
                CPacketWriter.WriteByte(4); // ServerID
                CPacketWriter.WriteByte(4); // ChannelID
                CPacketWriter.WriteByte(6); // RoomID
                CPacketWriter.WriteShort(0);
                
                CPacketWriter.WriteString("I0066", 6); // szNameCardItemCode
                
                // Badge Info
                CPacketWriter.WriteByte(0); // Badge Type
                CPacketWriter.WriteByte(9); // Badge Level
                    
                CPacketWriter.WriteByte(0); // ColorNameIndex
                CPacketWriter.WriteByte(1); // bSpecialUser
                CPacketWriter.WriteByte(2); // bSpecialUserLev?
                CPacketWriter.WriteByte(0); // GreenCommunity?
                    
                CPacketWriter.WriteInt(3); // nAchieveCallNameEffectValue
                CPacketWriter.WriteInt(3); // nAchieveNameCardEffectValue
                
                // achieveDisplayInfo
                CPacketWriter.WriteInt((int) E_ACHIEVE_CATEGORY.E_AC_SYSTEM); // category
                CPacketWriter.WriteInt(0x1a); // index
                CPacketWriter.WriteInt(4); // subindex
                
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteInt(-1);
                
                // ranked match flag 512
                CPacketWriter.WriteByte(20); // Ranking Level + 73
                CPacketWriter.WriteByte(1); // bDisplayRankingLevel + 74
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                CPacketWriter.WriteByte(0);
                
                // useless
                CPacketWriter.WriteInt(-1);
                
                // flag 1024
                CPacketWriter.WriteByte(0); // bDisplayRankLevelNew
                CPacketWriter.WriteByte(0);
                
                CPacketWriter.WriteInt(1); // IsNotify
                CPacketWriter.WriteByte(0); // IsInGame
                CPacketWriter.WriteInt(0); // GameTime, seconds
                CPacketWriter.WriteString("", 33); // szGroupName, leave it blank
                CPacketWriter.WriteString("5078843", 21); // szClanId
                
                //CServer.SendMessage(token, CPacketWriter);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}