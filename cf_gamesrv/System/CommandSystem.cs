//#define GACHA_TEST

using System;
using cf_gamesrv.Manager;
using cf_gamesrv.NetworkHandler;
using cf_gamesrv.Packet.Logic.Chatting;
using cf_gamesrv.Socket;
using cf_gamesrv.System.Gacha;
using cf_gamesrv.Util;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.Server;
using Network.SharedFolder;

namespace cf_gamesrv.System
{
    public static class CCommandSystem
    {
        private enum FORCEFINISH_RESULT
        {
            FORCEFINISH_SUCCESS,
            FORCEFINISH_NOTGAME,
            FORCEFINISH_UNKNOWNERROR
        }

        public static string ProcessCommand(CMMUserContext cContext, string szContent)
        {
            var parser = new CCommandParser(szContent);

            switch (parser.GetCommandName())
            {
#if GACHA_TEST
                case "reload":
                    if (!CGachaSystem.GetInstance().Reload())
                        return "Gacha_Reload_Fail";
                    return null;
#endif
                default:
                    return null;
            }
        }
        
        public static string ProcessSupervisorCommand(CMMUserContext cContext, string szContent)
        {
            var parser = new CCommandParser(szContent);
            var pRoomInfo = CRoomManager.GetRoomInfo(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID);

            switch (parser.GetCommandName())
            {
#if DEBUG
                case "watch":
                {
                    var cPacket = new CPacketWriter();
                    cPacket.SetFirstClass(0x12);
                    cPacket.SetSecondClass(0x01);
                    cPacket.SetThirdClass(0x02);
                    cPacket.WriteInt(2);
                    CServer.SendMessage(cContext, cPacket);
                    return null;
                }
                case "feverreward":
                {
                    var tReward = new MM_PK.PROTO_REQUEST_FEVER_REWARD_RESULT();
                    var cPacket = new CPacketWriter();
                    cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(MM_PK.PROTOCOL_FEVER);
                    cPacket.SetThirdClass(MM_PK.PROTOCOL_REQUEST_FEVER_REWARD_RESULT);

                    tReward.eResult = MM_PK.PROTO_REQUEST_FEVER_REWARD_RESULT.RESULT.SUCCESS;
                    tReward.eType = MM_PK.FEVERREWARDTYPE.REWARD_MP;
                    tReward.iRewardValue = 3000;
                    tReward.byFeverStep = 1;
                    tReward.byFeverLevel = 3;
                    
                    cPacket.CopyToUserDataArea(tReward);
                    CServer.SendMessage(cContext, cPacket);
                    
                    break;
                }
                case "feverluckytime":
                {
                    var tLuckyTime = new MM_PK.PROTO_FEVER_LUCKY_RESULT();
                    var cPacket = new CPacketWriter();
                    cPacket.SetFirstClass(MM_PK.PROTOCOL_MATCHMAKING);
                    cPacket.SetSecondClass(MM_PK.PROTOCOL_FEVER);
                    cPacket.SetThirdClass(MM_PK.PROTOCOL_FEVER_LUCKY_RESULT);
                    
                    tLuckyTime.byFeverLevel = 3;
                    tLuckyTime.iFeverTime = 40;
                    tLuckyTime.iFeverLucky = 10;
                    
                    cPacket.CopyToUserDataArea(tLuckyTime);
                    CServer.SendMessage(cContext, cPacket);
                    
                    break;
                }
                case "newday":
                    CAttendanceSystem.GetInstance().OnNewDayStarts();
                    return "NewDay Starts.";
                case "setday":
                    var iDayOfWeek = (short)DateTime.Now.DayOfWeek;
                    if (parser.HasNext())
                    {
                        iDayOfWeek = Convert.ToInt16(parser.TakeNext());
                    }
                    
                    CAttendanceSystem.GetInstance().SetDayOfWeek(iDayOfWeek);
                    return "DayOfWeek Changed.";
                case "fever":
                    var iFever = 3;
                    if (parser.HasNext())
                    {
                        iFever = Convert.ToInt32(parser.TakeNext());
                    }
                    CFeverSystem.GetInstance().AddFeverGauge(cContext, iFever);
                    CGameNetworkHandler.SendFeverInfo(cContext);
                    return null;
                case "enc":
                    //CServer.SendMessage(cContext, "f1110001ec0000000f000033274d7182000d00000003030008f2");
                    //CServer.SendMessage(cContext, "f1660201ed0000006402000002640260000200000000ab6f34bdd48376b794014001050e691be810f31ca37494667f717e1197f0720301344001009dbffeff014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100014001000140010001400100534101000040010001400100014001000140010001400100014001000140010001400100014001000140f3f2");

                    return null;
                case "fri":
                    var packet_forceroominfo = new CPacketWriter(0x0a, 0x31, 0x00);
                    packet_forceroominfo.WriteBytes(0, 631);
                    CServer.SendMessage(cContext, packet_forceroominfo);

                    return null;
                case "swap":
                    var packet_testdd = new CPacketWriter(0x01, 0x2a, 0x00);
                    packet_testdd.WriteString("[DEV]Red_K", 13);
                    packet_testdd.WriteShort(1); // NewTeamIndex
                    packet_testdd.WriteShort(5); // NewSlotIndex
                    packet_testdd.WriteByte(1); // 
                    CServer.SendMessage(cContext, packet_testdd);

                    return null;
                case "rankmatchinvitation":
                    var packet_invitation = new CPacketWriter(0x01, 0x16, 0x26);
                    packet_invitation.WriteLong(12333);
                    packet_invitation.WriteShort(4);
                    packet_invitation.WriteString("[V]Alex");
                    packet_invitation.WriteByte(2);
                    CServer.SendMessage(cContext, packet_invitation);

                    return null;
                    
                case "inviteret":
                    var inviteret = new CPacketWriter(0x01, 0x4c, 0x00);
                    inviteret.WriteString("", 26);
                    inviteret.WriteString("[V]TEST", 13);
                    inviteret.WriteInt((int) INVITE_RESULT.INVITE_NOTINWAITINGROOM);
                    CServer.SendMessage(cContext, inviteret);
                    
                    return null;
                case "donthack":
                    var packet_dontHack = new CPacketWriter(1, 231, 0);
                    packet_dontHack.WriteInt((int)HACKTYPE.HACKTYPE_HS_GUID_UNMATCH);
                    CServer.SendMessage(cContext, packet_dontHack);
                    
                    return null;
                case "blockkick": // PopUpBlock & ExitClient
                    var packet_blockKick = new CPacketWriter(0x01, 0x0d, 0x00);
                    packet_blockKick.WriteInt(2 * 24 * 60 + 3 * 60 + 4); // BlockTime (unit: minute)
                    CServer.SendMessage(cContext, packet_blockKick);
                    
                    return null;
                // 0x2c
                case "get_reward":
                    var packet_get_reward_mail = new CPacketWriter(0x0a, 0x2c, 0x04);
                    packet_get_reward_mail.WriteLong(121231); // MsgSrl?
                    packet_get_reward_mail.WriteInt(0); // Type? 0 Obtain 1 AddMsg?
                   
                    //packet_get_reward_mail.CreateBuffer(167);
                
                    packet_get_reward_mail.WriteInt(3); // Type, 3 = Weapon, 4 = 
                    packet_get_reward_mail.WriteInt(2248); // ItemIndex
                    packet_get_reward_mail.WriteLong(444); // InvenSrl...
                    packet_get_reward_mail.WriteInt(0); // RewardValue
                
                    //packet_get_reward_mail.FinishBuffer();
                    
                    CServer.SendMessage(cContext, packet_get_reward_mail);
                    
                    return null;

                
                case "obtainrewardbox":
                    var packet_delete_reward_mail = new CPacketWriter(0x0a, 0x2c, 0x02);
                    packet_delete_reward_mail.WriteLong(121231); // MsgSrl?
                    packet_delete_reward_mail.WriteByte(3); // Type? 1.. 3
                    packet_delete_reward_mail.WriteInt(0); // Result, 1/2/3/5 Error, 4 Cannot delete with reward
                    CServer.SendMessage(cContext, packet_delete_reward_mail);
                    
                    return null;
                
                // 0x2a
                case "rewardcard":
                    var rewardcard = new CPacketWriter(0x0a, 0x2a, 0x01);
                    rewardcard.WriteBytes(0, 100);
                    CServer.SendMessage(cContext, rewardcard);
                    
                    return null;
                case "mpdistribute": // (ingame), 0a 2a 05 REQ (如果没有收到则客户端会发送这个)
                    var packet_mpdistribute = new CPacketWriter(0x0a, 0x2a, 0x03);
                    CServer.SendMessage(cContext, packet_mpdistribute);
                    
                    return null;
                
                //////
                
                case "autoswapstat":
                    // WAITING, FIRST_HALF, SECOND_HALF
                    var packet_autoSwapStat = new CPacketWriter(0x0a, 0x34, 0x01);
                    packet_autoSwapStat.WriteByte(1);
                    CServer.SendMessage(cContext, packet_autoSwapStat);
                    
                    return null;
                case "testtradeboxchar": // <- BattleRoyal Reward Box Open Res
                    // Item Use Fail 1,2,4,5,6,7 | TradeBox Full 3
                    var packet_test6 = new CPacketWriter(0x0a, 0x3c, 0x02);
                    packet_test6.WriteByte(3);
                    packet_test6.WriteBytes(0, 232);
                    CServer.SendMessage(cContext, packet_test6);
                    
                    return null;
                case "test_clanchat":
                    // Clan Chat, Only Clan Member???
                    var packet_test5 = new CPacketWriter(0xc0, 0x02, 0x5b);
                    packet_test5.WriteByte(8);
                    packet_test5.WriteString("[V]Alex", 13);
                    packet_test5.WriteString("content");
                    CServer.SendMessage(cContext, packet_test5);
                    
                    return null;
                case "test3":
                    // When Int = 0, Change buddy server online stat -> offline???
                    var packet_test4 = new CPacketWriter(0xc0, 0x00, 0x6e);
                    packet_test4.WriteInt(2);
                    packet_test4.WriteByte(0);
                    CServer.SendMessage(cContext, packet_test4);
                    
                    return null;
                case "testopenbox??":
                    // 0a 25 0a = open box, result 6 = insufficient storage capacity
                    var packet_test3 = new CPacketWriter(0x0a, 0x25, 0x0a);
                    packet_test3.WriteShort(6);
                    packet_test3.WriteBytes(0, 167);
                    CServer.SendMessage(cContext, packet_test3);
                    
                    return null;
                case "codehunter_roomleave":
                    // g_pMMSock->m_clientLib.GCL_CHRoomLeave() ---> PROTOCOL_CODE_HUNTER
                    var packet_chsLeaveRoom = new CPacketWriter(0x0a, 0x1c, 0x02);
                    packet_chsLeaveRoom.WriteShort(-2); // CmdType = -2
                    packet_chsLeaveRoom.WriteShort(0);
                    CServer.SendMessage(cContext, packet_chsLeaveRoom);
                    
                    return null;
                case "testpacket":
                    var packet_test = new CPacketWriter(0x0a, 0x1b, 0x00);
                    packet_test.WriteByte(1);
                    CServer.SendMessage(cContext, packet_test);
                    
                    return null;
                case "kickpacket":
                    // KickClient Packet, 0 = Return to ServerList, 1 = Close Client
                    var packet_serverKick = new CPacketWriter(0x0a, 0x1D, 0x00);
                    packet_serverKick.WriteByte(0);
                    CServer.SendMessage(cContext, packet_serverKick);
                    
                    return null;
                case "matchpopup":
                    var packet_matchPopup = new CPacketWriter(0x0a, 0x44, 0x00);
                    packet_matchPopup.WriteInt(1);
                    CServer.SendMessage(cContext, packet_matchPopup);
                    
                    return null;
                case "magicpacket": // Mysterious Packet
                    var packet_magicPkt = new CPacketWriter(0x0a, 0x01, 0x0C);
                    packet_magicPkt.WriteString("Test");
                    CServer.SendMessage(cContext, packet_magicPkt);
                    
                    return null;
                case "kickhacktable": // Not working???
                    var packet_HackTable = new CPacketWriter(0x0a, 0x03, 0x15);
                    packet_HackTable.WriteString("Hello, Test", 51);
                    CServer.SendMessage(cContext, packet_HackTable);
                    
                    return null;
                case "forcegameendret":
                    var packet_forceGameEndRet = new CPacketWriter(0x01, 0x69, 0x00);
                    packet_forceGameEndRet.WriteInt((int) FORCEFINISH_RESULT.FORCEFINISH_SUCCESS);
                    CServer.SendMessage(cContext, packet_forceGameEndRet);
                    
                    return null;
                case "youbanned": // 投票踢出提示
                    var packet_youBanned = new CPacketWriter(0x01, 0xAF, 0x00);
                    CServer.SendMessage(cContext, packet_youBanned);
                    
                    return null;
                case "startgame":
                    //DoStartGame(cContext);
                    
                    return null;
                case "protoalivecheck":
                    // reply 01 02 00, this is possibly a out-dated check method as it has been replaced by 01 ab 00 -> 01 ac 00,
                    // which contains timestamp to check alive...
                    
                    var packet_aliveCheck = new CPacketWriter(0x01, 0x02, 0x00);
                    CServer.SendMessage(cContext, packet_aliveCheck);
                    
                    return null;
                case "connalarm": // This ACTION is going to reconnect server again. So gotta to disconnect the client
                    var packet_connAlarm = new CPacketWriter(0x01, 0x0c, 0x00);
                    packet_connAlarm.WriteByte(1); // byAlarmType
                    CServer.SendMessage(cContext, packet_connAlarm);
                    
                    return null;
                
                case "sameidforceleave": // This ACTION is going to reconnect server again. So gotta to disconnect the client
                    var packet_sameIdForceLeave = new CPacketWriter(0x01, 0x04, 0x00);
                    CServer.SendMessage(cContext, packet_sameIdForceLeave);
                    
                    // Different from 01 03 00, which shows popup, however this won't
                    CMainServer.GetNetworkManager().GetSocket().CloseClient(cContext);

                    return null;
                
                case "shopitemnty":
                    
                    // PROTO_SHOP_ITEMINFO_NTY
                    var packet_shopItemInfoNty = new CPacketWriter(0x0a, 0x09, 0x01);
                    packet_shopItemInfoNty.WriteInt(1); // nShopListInfo, Count, max = 200
                    // MM_PK.SHOP_LIST
                    for (var i = 0; i < 1; i++)
                    {
                        packet_shopItemInfoNty.WriteUShort(205); // nItemIndex
                        packet_shopItemInfoNty.WriteString("N"); // cItemInfo
                        packet_shopItemInfoNty.WriteShort(-1); // nItemRank
                        packet_shopItemInfoNty.WriteShort(0);
                        // sale type, 1 = D-6534 sale, 2 = D-6534, !3 = sale, 4 = limited, 6 = limited + D-6534,
                        // 7 = limited + D-6534, 8 = limited, !9 = limited sale
                        packet_shopItemInfoNty.WriteInt(9);
                        packet_shopItemInfoNty.WriteInt(0);
                        packet_shopItemInfoNty.WriteShort(6533); // D-XXXX Number-1
                        packet_shopItemInfoNty.WriteShort((short)DateTime.Now.Day); // bDayPart
                        packet_shopItemInfoNty.WriteInt(3);
                        packet_shopItemInfoNty.WriteInt(1); // 0 = Sold out
                        packet_shopItemInfoNty.WriteInt(0);
                        packet_shopItemInfoNty.WriteInt(1); // bDiscount
                        packet_shopItemInfoNty.WriteInt(600); // sale/discount price
                        packet_shopItemInfoNty.WriteBytes(0, 28);
                    }
                    CServer.SendMessage(cContext, packet_shopItemInfoNty);

                    return null;
                case "tabnotify":
                    // PROTO_ITEM_TAB_INFO_NTY
                    var packet_tabInfoNty = new CPacketWriter(0x0a, 0x09, 0x02);
                    packet_tabInfoNty.WriteInt(200); // nItemTabListInfo, Count, max = 200
                    // MM_PK.ITEM_TAB_LIST
                    for (var i = 0; i < 200; i++)
                    {
                        packet_tabInfoNty.WriteShort(2);
                        packet_tabInfoNty.WriteShort((short)(i + 1));
                    }
                    CServer.SendMessage(cContext, packet_tabInfoNty);

                    return null;
                case "getaifuncitem":
                    // PROTO_AI_GET_FUNCITEM_NTY
                    var packet_aiReward = new CPacketWriter(0x0a, 0x08, 0x01);
                    packet_aiReward.WriteLong(1209); // nInvenSrl
                    packet_aiReward.WriteInt(3589); // nItemIndex
                    packet_aiReward.WriteString("I1163", 6);
                    packet_aiReward.WriteUShort(2); // nCnt
                    CServer.SendMessage(cContext, packet_aiReward);

                    return null;
                case "updateaidailylife":
                    var packet_aiDailyLife = new CPacketWriter(0x0a, 0x08, 0x03);
                    packet_aiDailyLife.WriteInt(1); // nNumOfDailyLives
                    CServer.SendMessage(cContext, packet_aiDailyLife);

                    return null;
                case "additem":
                    var packet_addItem = new CPacketWriter(0x0a, 0x0a, 0x05);
                    packet_addItem.WriteShort(1); // nCount
                    for (var i = 0; i < 5; i++)
                    {
                        packet_addItem.WriteInt(3555); // nItemIndex
                    }
                    for (var i = 0; i < 5; i++)
                    {
                        packet_addItem.WriteString("2010164901", 11); // szItemID
                    }
                    for (var i = 0; i < 5; i++)
                    {
                        packet_addItem.WriteLong(12512 + i); // nInvenSrl
                    }
                    CServer.SendMessage(cContext, packet_addItem);

                    return null;
                    
                case "kdrollback":
                    var packet_kdRollBack = new CPacketWriter(0x0a, 0x0e, 0x03);
                    packet_kdRollBack.WriteInt(200); // m_nRollbackKill
                    packet_kdRollBack.WriteInt(300); // m_nRollbackDeath
                    CServer.SendMessage(cContext, packet_kdRollBack);

                    return null;
                case "vviproomchange": // change of state, WIP
                    var packet_vvipRoomChange = new CPacketWriter(0x0a, 0x0e, 0x02);
                    packet_vvipRoomChange.WriteInt(0); // m_nRoomID
                    packet_vvipRoomChange.WriteUInt(0); // m_dwVVIPUserCount
                    CServer.SendMessage(cContext, packet_vvipRoomChange);

                    return null;
                case "testwinner":
                    var pWinnerPacket = new CPacketWriter(0x0a, 0x03, 0x03);
                    
                    pWinnerPacket.WriteString("2010071001", 12);
                    pWinnerPacket.WriteString("[V]Alex", 13);
                    pWinnerPacket.WriteInt(37); // nGachaID?
                    // 22, 38, 37, 36, msz 33301
                    // 11, 3, 8, 13 gameflow...? msz 23002
                    
                    CServer.SendMessage(cContext, pWinnerPacket);
                    
                    return null;
                case "testkick":
                    //CSharedMethod.SendKickMessage(cContext, 
                    //    "经TP安全检测，由于您的客户端或网络环境存在异常，已被隔离至小黑屋观察1小时并加重检测，" +
                    //    "如期间确认存在作弊行为，将被追加封号处罚。编号[16-2]");
                    
                    return null;
#endif
                
                case "喇叭":
                case "大喇叭":
                case "all":
                    var sBigMegaponeContent = parser.TakeNext();

                    var sender = cContext.tStatInfo.szCallName;
                    var msg = sBigMegaponeContent;

                    var pBigMegaponePacket = new CPacketWriter(0x02, 0x0e, 0x00);
                    pBigMegaponePacket.WriteShort(1); // or -1
                    pBigMegaponePacket.WriteShort(1); // or -1 System??
                    pBigMegaponePacket.WriteShort((short) msg.Length);
                    pBigMegaponePacket.WriteString(msg, 200);
                    pBigMegaponePacket.WriteString(sender, 14); // System = 0
                    pBigMegaponePacket.WriteInt(2); // 2 = big, 1 = small
                    pBigMegaponePacket.WriteInt(1);

                    foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                    {
                        var pToken = (CMMUserContext) userTokenBase;
                        if (pToken != null && pToken.tStatInfo.nUserID != -1)
                            CServer.SendMessage(pToken, pBigMegaponePacket);
                    }

                    return null;
                case "喊话":
                case "say":
                    var sSayContent = parser.TakeNext();

                    NORMAL_CHAT.SendToAnother(sSayContent, cContext, true);

                    return null;
                case "公告":
                case "annu":
                case "announce":
                    var sAnnouncementContent = parser.TakeNext();

                    var pAnnouncementPacket = new CPacketWriter(0x04, 0x24, 0x00);
                    pAnnouncementPacket.WriteShort((short) sAnnouncementContent.Length);
                    pAnnouncementPacket.WriteString(sAnnouncementContent);

                    foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                    {
                        var pToken = (CMMUserContext) userTokenBase;
                        if (pToken != null && pToken.tStatInfo.nUserID != -1)
                            CServer.SendMessage(pToken, pAnnouncementPacket);
                    }

                    return null;
                case "踢人":
                case "kick":
                    var sKickUserName = parser.TakeNext();

                    CMMUserContext pCorrectToken = null;
                    foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
                    {
                        var t = (CMMUserContext) userTokenBase;
                        if (t.tStatInfo.szCallName == sKickUserName)
                        {
                            pCorrectToken = t;
                            break;
                        }
                    }

                    if (pCorrectToken == null)
                    {
                        return "User does not exist / user is not currently online!";
                    }

                    //pCorrectToken.tStatInfo.bLogin = false;
                    pCorrectToken.tStatInfo.nUserID = -10000;
                    
                    //var pPacketWriter = new CPacketWriter(0x01, 0x01, 0x00);
                    //pPacketWriter.WriteInt(cContext.tStatInfo.nUserID);
                    //CMainServer.GetLoginMgmtClient().SendToMgmt(pPacketWriter);
                    
                    //CSharedMethod.SendKickMessage(pCorrectToken, "您被管理员强制踢出了服务器");
                    // to be implemented next, add to kick thread pool
                    //CSocketController.GetServer().GetSocket().CloseClient(pCorrectToken);
                    return null;
                case "addbot":  // ####### this is not controlled by config bot = 1
                    if (cContext.tStatInfo.nRoomID == -1)
                    {
                        return "Please run /addbot command after entering a room!";
                    }
                    
                    if (pRoomInfo.m_bStarted) return null;
                    
                    if (pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH ||
                        pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH ||
                        pRoomInfo.m_eRoundType == ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX) return null;
                    
                    var pBotToken = new CMMUserContext();
                    pBotToken.tStatInfo.nUserID = -1;
                    //pBotToken.iPlayer.bPrepared = true;
                    var (nTeamIndex, nSlotIndex) = CRoomManager.InsertPlayer(cContext.tStatInfo.nChannelID, cContext.tStatInfo.nRoomID, pBotToken);
        
                    var packet = new CPacketWriter(0x01, 0x53, 0x00);
                    packet.WriteShort(0);
                    packet.WriteShort(0); // bot index?
                    packet.WriteShort(nTeamIndex);
                    packet.WriteShort(nSlotIndex);
        
                    for (var i = 0; i < P_SZ.SF_MAX_USER_IN_ROOM; i++)
                    {
                        var pPlayerToken = pRoomInfo.m_gPlayers[i];
                        if (pPlayerToken != null)
                        {
                            CServer.SendMessage(pPlayerToken, packet);
                        }
                    }
                    
                    return null;
                case "chskick":
                    var chs_packet = new CPacketWriter(0x02, 0x16, 0x00);

                    chs_packet.WriteInt(0); // MM Server ID, to be implemented later on
                    chs_packet.WriteInt(cContext.tStatInfo.nChannelID);
                    chs_packet.WriteInt(cContext.tStatInfo.nRoomID);
                    chs_packet.WriteInt(cContext.tStatInfo.nUserID);
                    
                    CGMSConnHandlerList.GetInstance().SendPacket(pRoomInfo.m_nGameMgmtServerKey, chs_packet);

                    return null;
                case "封禁":
                case "ban":
                    var sBanUserName = parser.TakeNext();
                    
                    return null;
                case "game":
                {
                    if (!pRoomInfo.m_bStarted) return "Not in room / Room is not started!";
                    
                    var sCommandName = parser.TakeNext();
                    var tRunCommandPacketData = new GMS_PK.PROTO_GMGMT_RUN_COMMAND();
                    
                    switch (sCommandName)
                    {
                        case "closeserver":
                            tRunCommandPacketData.eCommandId = GMS_PK.GAME_COMMAND_ID.GAME_COMMAND_CLOSE_SERVER;
                            break;
                        case "limitfps":
                            tRunCommandPacketData.eCommandId = GMS_PK.GAME_COMMAND_ID.GAME_COMMAND_LIMIT_SERVER_FPS;
                            break;
                        case "unlimitfps":
                            tRunCommandPacketData.eCommandId = GMS_PK.GAME_COMMAND_ID.GAME_COMMAND_UNLIMIT_SERVER_FPS;
                            break;
                        case "setupdaterate":
                            tRunCommandPacketData.eCommandId = GMS_PK.GAME_COMMAND_ID.GAME_COMMAND_SET_UPDATE_RATE;
                            tRunCommandPacketData.szParam = parser.TakeNext();
                            if (string.IsNullOrEmpty(tRunCommandPacketData.szParam))
                                return "You must specify a number of rate for this command!";
                            break;
                        case "resetupdaterate":
                            tRunCommandPacketData.eCommandId = GMS_PK.GAME_COMMAND_ID.GAME_COMMAND_RESET_UPDATE_RATE;
                            break;
                        case "setmassgame":
                            tRunCommandPacketData.eCommandId = GMS_PK.GAME_COMMAND_ID.GAME_COMMAND_SET_MASSGAME;
                            break;
                        case "unsetmassgame":
                            tRunCommandPacketData.eCommandId = GMS_PK.GAME_COMMAND_ID.GAME_COMMAND_UNSET_MASSGAME;
                            break;
                    }

                    tRunCommandPacketData.lUSN = cContext.tStatInfo.nUserID;
                    tRunCommandPacketData.nChannelId = cContext.tStatInfo.nChannelID;
                    tRunCommandPacketData.nRoomId = cContext.tStatInfo.nRoomID;

                    var cPacket = new CPacketWriter();
                    cPacket.SetFirstClass(GMS_PK.PROTOCOL_MM);
                    cPacket.SetSecondClass(GMS_PK.PROTOCOL_GMGMT_RUN_COMMAND);
                    cPacket.CopyToUserDataArea( tRunCommandPacketData );
                    CGMSConnHandlerList.GetInstance().SendPacket(pRoomInfo.m_nGameMgmtServerKey, cPacket);
                    
                    return null;
                }
                default:
                    break;
            }
            
            return null;
        }
    }
}