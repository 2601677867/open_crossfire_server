using System;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using Network.Packet;
using Network.Server;

namespace cf_gamesrv.Packet.Logic.Profile
{
    [PacketImpl(0x01, 0x5c, 0x00)]
    public class VIEW_IDCARD : IPacketImplement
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
            var sName = pPackage.ReadString(12, true);

            CMMUserContext pCorrectToken = null;
            foreach (var userTokenBase in CMainServer.GetNetworkManager().GetSocket().GetClients())
            {
                var pToken = (CMMUserContext) userTokenBase;
                if (pToken.tStatInfo.szCallName == sName)
                {
                    pCorrectToken = pToken;
                    break;
                }
            }

            if (pCorrectToken == null)
            {
                CServerLog.GetLogger().info($"[VIEW_PLAYER_PROFILE] sName {sName} FAIL!!! User not exist!");
                return;
            }
            
            CServerLog.GetLogger().info($"[VIEW_PLAYER_PROFILE] sName {sName}");

            SendResultPacket(token, pCorrectToken);
        }
        
        #endregion

        #region Send Result

        private void SendResultPacket(CMMUserContext toSendToken, CMMUserContext userToken)
        {
            try
            {
                var packet = new CPacketWriter(0x01, 0x5e, 0x00);
                packet.WriteString(userToken.tStatInfo.szCallName, 13);
                
                packet.WriteString(userToken.tStatInfo.szClanName, 26); // Clanname

                //ClanICON
                packet.WriteUShort(userToken.tStatInfo.nClanBackground); // BG 31
                packet.WriteUShort(userToken.tStatInfo.nClanOutline); // OUTLINE 172
                packet.WriteUShort(userToken.tStatInfo.nClanSymbol); // SYMBOL 138
                packet.WriteShort(0);

                packet.WriteByte(0);//??

                packet.WriteInt(userToken.tStatInfo.nLevel);//Level
                packet.WriteInt(0);//CurrentReputation(声誉,从将军升级到大元首)
                packet.WriteInt(0);//NeedReputation(声誉,从将军升级到大元首)
                packet.WriteInt(0);//CurrentReputation_Percent(声誉,从将军升级到大元首)

                packet.WriteInt(0);//Wins
                packet.WriteInt(0);//Losses
                packet.WriteInt(0);//Kills
                packet.WriteInt(0);//Deaths

                packet.WriteInt(0);//HeadShots
                packet.WriteInt(0);//GrenadeKills
                packet.WriteInt(0);//KnifeKills

                packet.WriteInt(0);//????
                packet.WriteInt(0);//Honor

                packet.WriteInt(0);//Desertion
                packet.WriteInt(0);//TeamKill

                packet.WriteInt(0);//S&D Wins
                packet.WriteInt(0);//S&D Losses
                packet.WriteInt(0);//S&D Kills
                packet.WriteInt(0);//S&D Deaths

                packet.WriteInt(0);//TeamDeath Wins
                packet.WriteInt(0);//TeamDeath Losses
                packet.WriteInt(0);//TeamDeath Kills
                packet.WriteInt(0);//TeamDeath Deaths

                packet.WriteInt(0);//Free For All Wins
                packet.WriteInt(0);//Free For All Losses
                packet.WriteInt(0);//Free For All Kills
                packet.WriteInt(0);//Free For All Deaths

                packet.WriteInt(0);//GhostMode Wins
                packet.WriteInt(0);//GhostMode Losses
                packet.WriteInt(0);//GhostMode Kills
                packet.WriteInt(0);//GhostMode Deaths

                packet.WriteInt(0);//???????? Wins
                packet.WriteInt(0);//???????? Losses
                packet.WriteInt(0);//???????? Kills
                packet.WriteInt(0);//???????? Deaths

                packet.WriteInt(0);//Elimination Wins
                packet.WriteInt(0);//Elimination Losses
                packet.WriteInt(0);//Elimination Kills
                packet.WriteInt(0);//Elimination Deaths

                packet.WriteInt(0);//???????? Wins
                packet.WriteInt(0);//???????? Losses
                packet.WriteInt(0);//???????? Kills
                packet.WriteInt(0);//???????? Deaths

                packet.WriteInt(0);   //Clan Match S&D Wins
                packet.WriteInt(0);   //Clan Match S&D Losses
                packet.WriteInt(0);   //Clan Match S&D Kills
                packet.WriteInt(0);   //Clan Match S&D Deaths

                packet.WriteInt(0);  //Clan Match TeamDeathMatch Wins
                packet.WriteInt(0);  //Clan Match TeamDeathMatch Losses
                packet.WriteInt(0);  //Clan Match TeamDeathMatch Kills
                packet.WriteInt(0);  //Clan Match TeamDeathMatch Deaths

                packet.WriteInt(0);  //Clan Match GhostMode Wins
                packet.WriteInt(0);  //Clan Match GhostMode Losses
                packet.WriteInt(0);  //Clan Match GhostMode Kills
                packet.WriteInt(0);  //Clan Match GhostMode Deaths

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);

                packet.WriteInt(0);    //Clan Match Elimination Wins
                packet.WriteInt(0);    //Clan Match Elimination Losses
                packet.WriteInt(0);    //Clan Match Elimination Kills
                packet.WriteInt(0);    //Clan Match Elimination Deaths

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);

                packet.WriteInt(0);  //Escape Mode Wins
                packet.WriteInt(0);  //Escape Mode Losses
                packet.WriteInt(0);  //Escape Mode Kills
                packet.WriteInt(0);  //Escape Mode Deaths

                packet.WriteInt(0);      //ZM Unearth Wins (Easy)
                packet.WriteInt(0);     //ZM Unearth Wins (Normal)
                packet.WriteInt(0);      //ZM Unearth Wins (Hard)

                packet.WriteInt(0);    //ZM Biohazard Wins (Easy)
                packet.WriteInt(0);   //ZM Biohazard Wins (Normal)
                packet.WriteInt(0);    //ZM Biohazard Wins (Hard)

                packet.WriteInt(0);  //ZM Venice Wins (Easy)
                packet.WriteInt(0);  //ZM Venice Wins (Normal)
                packet.WriteInt(0);   //ZM Venice Wins (Hard)

                packet.WriteInt(0);   //ZM Valkyrie Lab Wins (Easy)
                packet.WriteInt(0);  //ZM Valkyrie Lab Wins (Normal)
                packet.WriteInt(0);   //ZM Valkyrie Lab Wins (Hard)

                packet.WriteInt(0);   //ZM Crater Wins (Easy)
                packet.WriteInt(0);  //ZM Crater Wins (Normal)
                packet.WriteInt(0);  //ZM Crater Wins (Hard)

                packet.WriteInt(0);   //ZM Dinner Theater Wins (Easy)
                packet.WriteInt(0);  //ZM Dinner Theater Wins (Normal)
                packet.WriteInt(0);   //ZM Dinner Theater Wins (Hard)

                packet.WriteInt(0);  //ZM EMD Lab Wins (Easy)
                packet.WriteInt(0);//ZM EMD Lab Wins (Normal)
                packet.WriteInt(0); //ZM EMD Lab Wins (Hard)

                packet.WriteInt(0);   //ZM Devastated City Wins (Easy)
                packet.WriteInt(0);  //ZM Devastated City Wins (Normal)
                packet.WriteInt(0);  //ZM Devastated City Wins (Hard)

                packet.WriteInt(0);   //ZM Death Rally Wins (Easy)(无效????????)
                packet.WriteInt(0); //ZM Death Rally Wins (Normal)
                packet.WriteInt(0);   //ZM Death Rally Wins (Hard)(无效????????)

                packet.WriteInt(0);  //ZM Final Arena Wins (Easy)
                packet.WriteInt(0); //ZM Final Arena Wins (Normal)
                packet.WriteInt(0); //ZM Final Arena Wins (Hard)

                packet.WriteInt(0);    //WAVE Wins
                packet.WriteInt(0);    //WAVE Losses
                packet.WriteInt(0);  //WAVE Kills
                packet.WriteInt(0);   //WAVE Deaths


                packet.WriteInt(0);    //ShadowMode(EM) Wins
                packet.WriteInt(0);     //ShadowMode(EM) Losses
                packet.WriteInt(0);  //ShadowMode(EM) Kills
                packet.WriteInt(0);   //ShadowMode(EM) Deaths

                packet.WriteInt(0); //SuperSoldier TD Wins
                packet.WriteInt(0); //SuperSoldier TD Losses
                packet.WriteInt(0);   //SuperSoldier TD Kills
                packet.WriteInt(0);    //SuperSoldier TD Deaths

                packet.WriteInt(0);  //SuperSoldier S&D Wins
                packet.WriteInt(0);  //SuperSoldier S&D Losses
                packet.WriteInt(0);  //SuperSoldier S&D Kills
                packet.WriteInt(0);  //SuperSoldier S&D Deaths


                packet.WriteInt(0);  //SuppressionMode Wins
                packet.WriteInt(0);  //SuppressionMode Losses
                packet.WriteInt(0);     //SuppressionMode Kills
                packet.WriteInt(0);     //SuppressionMode Deaths



                packet.WriteInt(0);  //Ranked Match Team Death Match Wins   
                packet.WriteInt(0);  //Ranked Match Team Death Match Losses
                packet.WriteInt(0);  //?????        Team Death Match
                packet.WriteInt(0);  //Ranked Match Team Death Match Kills
                packet.WriteInt(0);  //Ranked Match Team Death Match Deaths

                packet.WriteInt(0);   //Ranked Match Team Death Mode Headshots
                packet.WriteInt(0);   //Ranked Match Team Death Mode Grenade Kills
                packet.WriteInt(0);   //Ranked Match Team Death Mode Knife Kills

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);//Medal1
                packet.WriteInt(0);

                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(0);

                packet.WriteInt(0); //Ranked Match Team Death Mode Score

                packet.WriteByte(0);

                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);

                packet.WriteShort(0);

                packet.WriteInt(0);        //Ranked Match S&D Wins      
                packet.WriteInt(0);        //Ranked Match S&D Losses
                packet.WriteInt(0);        //?????        S&D
                packet.WriteInt(0);        //Ranked Match S&D Kills
                packet.WriteInt(0);        //Ranked Match S&D Deaths

                packet.WriteInt(0);     //Ranked Match S&D Headshots
                packet.WriteInt(0);     //Ranked Match S&D Grenade Kills
                packet.WriteInt(0);     //Ranked Match S&D Knife Kills

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);//MEDAL
                packet.WriteInt(0);

                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(0);

                packet.WriteInt(0);  //Ranked Match S&D Score 

                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(0);

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);

                packet.WriteInt(0);

                packet.WriteInt(0);    //Ranked Match Knives Only Wins
                packet.WriteInt(0);    //Ranked Match Knives Only Losses
                packet.WriteInt(0);       // ???         Knives Only
                packet.WriteInt(0);    //Ranked Match Knives Only Kills
                packet.WriteInt(0);    //Ranked Match Knives Only Deaths

                packet.WriteInt(0);       //Ranked Match Knives Only Headshots
                packet.WriteInt(0);       //Ranked Match Knives Only Grenade Kills
                packet.WriteInt(0);       //Ranked Match Knives Only Knife Kills     

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);

                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(0);

                packet.WriteInt(0);       //Ranked Match Mutation Mode Score 
                packet.WriteByte(0);

                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);
                packet.WriteInt(1);

                packet.WriteInt(1);
                packet.WriteInt(1);

                packet.WriteInt(1);
                packet.WriteInt(1);

                packet.WriteByte(0);
                packet.WriteByte(0);



                packet.WriteInt(0);//Ranked Match Mutation Mode Wins
                packet.WriteInt(0); //Ranked Match Mutation Mode Losses
                packet.WriteInt(0);//?????
                packet.WriteInt(0);//Ranked Match Mutation Mode Kills
                packet.WriteInt(0);//Ranked Match Mutation Mode Deaths


                packet.WriteInt(0);     //Ranked Match Mutation Mode Headshots
                packet.WriteInt(0);     //Ranked Match Mutation Mode Grenade Kills
                packet.WriteInt(0);     //Ranked Match Mutation Mode Knife Kills

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);

                packet.WriteByte(0);
                packet.WriteByte(0);
                packet.WriteByte(0);

                packet.WriteInt(0); //Ranked Match Mutation Mode Score

                packet.WriteByte(0);

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);

                packet.WriteShort(0);
                
                packet.WriteInt(0);   //Spy Mode Wins
                packet.WriteInt(0);   //Spy Mode Losses
                packet.WriteInt(0);   //Spy Mode Kills
                packet.WriteInt(0);   //Spy Mode Deaths

                packet.WriteInt(0);       //Captain Mode Wins
                packet.WriteInt(0);       //Captain Mode Losses
                packet.WriteInt(0);       //Captain Mode Kills
                packet.WriteInt(0);       //Captain Mode Deaths

                packet.WriteInt(0);     //ZM Mode Shattered Station Easy Wins
                packet.WriteInt(0);     //ZM Mode Shattered Station Normal  Wins
                packet.WriteInt(0);     //ZM Mode Shattered Station Hard  Wins

                packet.WriteInt(0);         //ZM Mode Shipyard Easy Wins
                packet.WriteInt(0);         //ZM Mode Shipyard Normal  Wins
                packet.WriteInt(0);         //ZM Mode Shipyard Hard  Wins

                packet.WriteInt(0);      //ZM Mode Battleship Easy Wins
                packet.WriteInt(0);    //ZM Mode Battleship Normal  Wins
                packet.WriteInt(0);      //ZM Mode Battleship Hard  Wins

                packet.WriteInt(0);        //Clan Match Captain Mode Wins  
                packet.WriteInt(0);        //Clan Match Captain Mode Losses
                packet.WriteInt(0);        //Clan Match Captain Mode Kills
                packet.WriteInt(0);        //Clan Match Captain Mode Deaths


                packet.WriteInt(0);     //Event Mode  Sheep Mode Max.Score
                packet.WriteInt(0);     //Event Mode  Sheep Mode # of Obtained Sheep
                packet.WriteInt(0);     //Event Mode  Sheep Mode # of Stolen Sheep

                packet.WriteInt(0);     //Event Mode  King Mode # of times as King
                packet.WriteInt(0);     //Event Mode  King Mode King Candidates
                packet.WriteInt(0);     //Event Mode  King Mode Successful Missions

                packet.WriteInt(0);        //Bombing Mode Wins
                packet.WriteInt(0);        //Bombing Mode Losses
                packet.WriteInt(0);        //Bombing Mode Kills
                packet.WriteInt(0);        //Bombing Mode Deaths

                packet.WriteInt(0);   //Team Escape Mode Wins
                packet.WriteInt(0);   //Team Escape Mode Losses
                packet.WriteInt(0);   //Team Escape Mode Kills
                packet.WriteInt(0);   //Team Escape Mode Deaths

                packet.WriteInt(0);        //Clan Match Bombing Mode Wins      
                packet.WriteInt(0);        //Clan Match Bombing Mode Losses
                packet.WriteInt(0);    //Clan Match Bombing Mode Kills
                packet.WriteInt(0);        //Clan Match Bombing Mode Deaths

                packet.WriteInt(0);        //ZM Mode Deadly Tower Easy Wins
                packet.WriteInt(0);        //ZM Mode Deadly Tower Normal  Wins
                packet.WriteInt(0);        //ZM Mode Deadly Tower Hard  Wins
                packet.WriteInt(0);        //ZM Mode Deadly Tower Expert  Wins
                packet.WriteInt(0);        //ZM Mode Deadly Tower Night Mare  Wins

                packet.WriteInt(0);     //ZM Mode Fatal Canyon Easy Wins
                packet.WriteInt(0);     //ZM Mode Fatal Canyon Normal  Wins
                packet.WriteInt(0);    //ZM Mode Fatal Canyon Hard  Wins
                packet.WriteInt(0);    //ZM Mode Fatal Canyon Expert  Wins
                packet.WriteInt(0);   //ZM Mode Fatal Canyon Night Mare  Wins

                packet.WriteInt(0);//Event Mode Coin Battle Coin Collections
                packet.WriteInt(0); //Event Mode Coin Battle # of Obtained Coins
                packet.WriteInt(0);  //Event Mode Coin Battle # of Stolen Coins

                packet.WriteInt(0);   //Event Mode Big Head Mode Max. Gague
                packet.WriteInt(0);   //Event Mode Big Head Mode Head-Butting Kills
                packet.WriteInt(0);    //Event Mode Big Head Mode Kill VS Rage Heads

                packet.WriteInt(0);   //Weapon Master Wins
                packet.WriteInt(0);   //Weapon Master Losses
                packet.WriteInt(0);   //Weapon Master Kills
                packet.WriteInt(0);   //Weapon Master Deaths

                packet.WriteInt(0);    //Event Mode BossBattle Maximum Combo
                packet.WriteInt(0);    //Event Mode BossBattle Total kills
                packet.WriteInt(0);   //Event Mode BossBattle Total Revivals

                packet.WriteInt(0);   //Weapon Master TDM Wins
                packet.WriteInt(0);   //Weapon Master TDM Losses
                packet.WriteInt(0);   //Weapon Master TDM Kills
                packet.WriteInt(0);   //Weapon Master TDM Deaths

                packet.WriteInt(0);       //Event Mode Cops & Robbers No. of Survivals
                packet.WriteInt(0);  //Event Mode Cops & Robbers No. of bags stolen
                packet.WriteInt(0);    //Event Mode Cops & Robbers No. of thieves killed

                packet.WriteInt(0);
                packet.WriteInt(0);
                packet.WriteInt(0);

                packet.WriteInt(0);  //Ghost Mode S&D Wins
                packet.WriteInt(0);  //Ghost Mode S&D Losses
                packet.WriteInt(0);  //Ghost Mode S&D Kills
                packet.WriteInt(0);  //Ghost Mode S&D Deaths
                
                for (int i = 0; i < 73; i++)
                {
                    packet.WriteInt(2);
                }
                
                CServer.SendMessage(toSendToken, packet);
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
        }

        #endregion
    }
}