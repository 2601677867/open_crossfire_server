using System;
using System.Collections.Generic;
using System.Linq;
using cf_gamesrv.Log;
using cf_gamesrv.Util;
using Network.ProtocolStruct;
using Network.SharedFolder;

namespace cf_gamesrv.Manager
{
    public static class CModeManager
    {
        private class CModeObjective
        {
            public DEATHMATCHTYPE m_eObjectiveType;
            public int[] m_aObjectiveValues;

            public CModeObjective(DEATHMATCHTYPE eObjectiveType, int[] aObjectiveValues)
            {
                m_eObjectiveType = eObjectiveType;
                m_aObjectiveValues = aObjectiveValues;
            }
        }

        private class CMode
        {
            public List<CModeObjective> m_aObjectives;
            public List<CModeObjective> m_aSpecialObjectives;
            public float[] m_gSpawnTimes;
            public bool m_bAllowIntrusion;
            public bool[] m_gAllowedViews; 

            public CMode()
            {
                m_aObjectives = new List<CModeObjective>();
                m_aSpecialObjectives = new List<CModeObjective>();
                m_bAllowIntrusion = true;
                m_gSpawnTimes = new float[] {2, 4, 6, 11};
                m_gAllowedViews = new[] {false, true};
            }
        }

        private static CMode[] sm_aModeSettings;

        private static void __InternalInit()
        {
            sm_aModeSettings = new CMode[(int) ROUNDTYPE.ROUNDTYPE_MAX];

            // 团队竞技 ########################################################################################

            var nCurrentMode = ROUNDTYPE.ROUNDTYPE_TEAMDEATHMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode();
            // 杀敌数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_KILL, new[] {40, 60, 80, 100, 150}));
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {5, 8, 10, 12}));
            // special 跳跳乐时间
            sm_aModeSettings[nCurrentMode].m_aSpecialObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {20}));

            // 爆破模式 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_TEAMMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {4}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {6, 8, 10, 12, 14}));
            // special 回合数 - 更换阵容 OFF
            sm_aModeSettings[nCurrentMode].m_aSpecialObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));

            // 全能枪王个人赛 ###################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_WEAPONMASTER_DEATHMATCH.ToInt();
            
            sm_aModeSettings[nCurrentMode] = new CMode();
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_WEAPON_MASTER_TIME, new[] {5, 8, 10}));
            
            // 全能枪王团队赛 ###################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_WEAPONMASTER_TEAMDEATHMATCH.ToInt();
            
            sm_aModeSettings[nCurrentMode] = new CMode();
            // 分数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_WEAPON_MASTER_TD_SCORE, new[] {1000, 1500, 2000}));
            
            // 疾速爆破模式 ####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_LIGHT_TEAMMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {4}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));
            
            // 幽灵模式 #######################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_HIDDEN.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {4}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));
            
            // 歼灭模式 #######################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_TEAMMATCH_DEATH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {4}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));
            
            // 个人竞技 #######################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_DEATHMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode();
            // 杀敌数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_KILL, new[] {10, 15, 20, 25, 30}));
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {5, 8, 10, 12}));
            
            // 突围模式 #######################################################################################

            nCurrentMode = ROUNDTYPE.ROUND_TYPE_ESCAPE.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {4}};
            // 突围数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TEAM_CHANGE, new[] {6, 8, 10, 12, 16}));
            
            // 新幽灵爆破 ######################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {2}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {6, 8, 10, 12, 14}));
            // sepcial 回合数 - autoswap off
            sm_aModeSettings[nCurrentMode].m_aSpecialObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));

            // 刺杀模式 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_ESCAPE_TEAMMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {4}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));
            
            // 擂台模式 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_CAPTAIN_MATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {0}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {3, 5, 7}));

            // 挑战模式 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_AIMOD.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode()
            {
                m_gSpawnTimes = new float[] {1}//, m_gAllowedViews = new byte[] {0}
            };
            // 简单
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_EASY, new[] {0}));
            // 普通
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NORMAL, new[] {0}));
            // 困难
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_HARD, new[] {0}));
            
            // 守卫挑战 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_AIMOD2.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode()
            {
                m_gSpawnTimes = new float[] {1}//, m_gAllowedViews = new byte[] {0}
            };
            // 简单
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_EASY, new[] {0}));
            // 普通
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NORMAL, new[] {0}));
            // 困难
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_HARD, new[] {0}));
            
            // 试炼挑战 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_AIMOD3.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode()
            {
                m_gSpawnTimes = new float[] {3}//, m_gAllowedViews = new byte[] {1}
            };
            // 简单
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_AI3_EASY, new[] {0}));
            // 一般
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_AI3_NORMAL, new[] {0}));
            // 困难
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_AI3_HARD, new[] {0}));
            // 噩梦
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_AI3_EXPERT, new[] {0}));
            // 地狱
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_AI3_NIGHTMARE, new[] {0}));
            
            // 战场模式 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_WAVE.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode()
            {
                m_gSpawnTimes = new float[] {2}, m_gAllowedViews = new[] {true}
            };
            // 战场
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_EASY, new[] {0}));
            
            // 终结者模式 ######################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_NANO4.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {4} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {9, 11, 13, 15, 17}));
            
            // 生化剑客 ########################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_NANO6.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {4} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {9, 11, 13, 15, 17}));
            
            // 生化VS佣兵幽灵 ###################################################################################
            
            nCurrentMode = ROUNDTYPE.ROUNDTYPE_NANO5.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {4} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {9, 11, 13, 15, 17}));
            
            // 生化模式 #########################################################################################
            
            nCurrentMode = ROUNDTYPE.ROUNDTYPE_NANO.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {4} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {9, 11, 13, 15, 17}));
            
            // 救世主模式 #######################################################################################
            
            nCurrentMode = ROUNDTYPE.ROUNDTYPE_NANO3.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {4} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {9, 11, 13, 15, 17}));
            
            // 暗影模式 #########################################################################################
            
            nCurrentMode = ROUNDTYPE.ROUNDTYPE_HIDDEN2_ELIMINATION.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {4} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_ELIMINATION, new[] {5, 7, 9, 11, 13}));
            
            nCurrentMode = ROUNDTYPE.ROUNDTYPE_HIDDEN2_INFECTION.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {4} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_INFECT, new[] {5, 7, 9, 11, 13}));
            
            // 超级佣兵TD #######################################################################################
            
            nCurrentMode = ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TD.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode();
            // 杀敌数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_KILL, new[] {40, 60, 80, 100, 150}));
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {5, 8, 10, 12}));
            
            // 超级佣兵爆破 #####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_SUPERSOLDIER_TM.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {2} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));
            
            // 人机爆破模式 #####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() { m_gSpawnTimes = new float[] {2} };
            // 回合
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));
            
            // 人机团队模式 #####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode();
            // 杀敌数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_KILL, new[] {40, 60, 80, 100, 150}));
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {5, 8, 10, 12}));
            
            // 人机混合模式 #####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_AIBOT_TEAMDEATHMATCH_MIX.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode();
            // 杀敌数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_KILL, new[] {40, 60, 80, 100, 150}));
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {5, 8, 10, 12}));
            
            // 小丑模式 ####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_GUESSME_MODE.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode() {m_gSpawnTimes = new float[] {4}};
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {5, 7, 9, 11, 13}));
            
            // 巨兽对决 ####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_BOSS_BATTLE.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode()
            {
                m_gSpawnTimes = new float[] {0},
                m_bAllowIntrusion = false
            };
            // 回合数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_NONE, new[] {3, 5, 7}));
            
            // 暴走大头模式 #####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_BIG_HEAD.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode();
            // 杀敌数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_KILL, new[] {40, 60, 80, 100, 150}));
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {5, 8, 10, 12}));
            
            // 国王游戏 #######################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_KINGS_DEATHMATCH.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode();
            // 国王
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_KING, new[] {1}));
            
            // 萌宠大作战 #####################################################################################

            nCurrentMode = ROUNDTYPE.ROUNDTYPE_SHEEP_MODE.ToInt();

            sm_aModeSettings[nCurrentMode] = new CMode()
            {
                m_gSpawnTimes = new float[] {2}
            };
            // 分数
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_SHEEP_SCORE, new[] {50000, 80000, 100000, 120000}));
            // 时间
            sm_aModeSettings[nCurrentMode].m_aObjectives
                .Add(new CModeObjective(DEATHMATCHTYPE.DEATHMATCHTYPE_TIME, new[] {5, 8, 10, 12}));
        }

        public static bool Init()
        {
            try
            {
                __InternalInit();
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
                return false;
            }

            return true;
        }

        public static bool CheckValidate(ROUNDTYPE eModeType, int nMapIndex,
            DEATHMATCHTYPE eObjective, int nObjectiveValue, float fRespawnTime,
            bool bAllowIntrusion, bool bIsFreeCamera, bool bAutoSwap)
        {
            return true;
            
            /*var bObjectiveValid = false;
            var bRespawnValid = false;
            
            if (sm_aModeSettings[eModeType.ToInt()].m_aObjectives == null)
            {
                CServerLog.GetLogger().debug($"CModeManager::CheckValidate() NOT FOUND eModeType {eModeType}");
                return false;
            }

            try
            {
                if (CMapManager.sm_aParkourMaps.Contains(nMapIndex) ||
                    (eModeType == ROUNDTYPE.ROUNDTYPE_TEAMMATCH && !bAutoSwap) ||
                    (eModeType == ROUNDTYPE.ROUNDTYPE_STEALTH_BOMBING && !bAutoSwap)) // special modes
                {
                    foreach (var iObjective in sm_aModeSettings[eModeType.ToInt()].m_aSpecialObjectives)
                    {
                        if (iObjective.m_eObjectiveType == eObjective &&
                            iObjective.m_aObjectiveValues.Contains(nObjectiveValue))
                        {
                            bObjectiveValid = true;
                            break;
                        }
                    }
                }
                else
                {
                    foreach (var iObjective in sm_aModeSettings[eModeType.ToInt()].m_aObjectives)
                    {
                        if (iObjective.m_eObjectiveType == eObjective &&
                            iObjective.m_aObjectiveValues.Contains(nObjectiveValue))
                        {
                            bObjectiveValid = true;
                            break;
                        }
                    }
                }

                foreach (var m_fRespawnTime in sm_aModeSettings[eModeType.ToInt()].m_gSpawnTimes)
                {
                    if (m_fRespawnTime == fRespawnTime)
                    {
                        bRespawnValid = true;
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error(e);
            }
            
            // parkour, time, 20 mins
            if (CMapManager.sm_aParkourMaps.Contains(nMapIndex) && eObjective == DEATHMATCHTYPE.DEATHMATCHTYPE_TIME
                                                                && nObjectiveValue == 20)
            {
                bObjectiveValid = true;
            }

            if (!bObjectiveValid)
            {
                CServerLog.GetLogger().debug($"CModeManager::CheckValidate() invalid eObjective {eObjective} nObjectiveValue {nObjectiveValue} eModeType {eModeType}");
                return false;
            }
            
            if (!bRespawnValid)
            {
                CServerLog.GetLogger().debug($"CModeManager::CheckValidate() invalid fRespawnTime {fRespawnTime} eModeType {eModeType}");
                return false;
            }

            if (!sm_aModeSettings[eModeType.ToInt()].m_bAllowIntrusion &&
                bAllowIntrusion)
            {
                CServerLog.GetLogger().debug($"CModeManager::CheckValidate() sm_gModeSettings[eModeType]->m_bAllowIntrusion {sm_aModeSettings[eModeType.ToInt()].m_bAllowIntrusion} " +
                                          $"bAllowIntrusion {bAllowIntrusion} eModeType {eModeType}");
                return false;
            }
            
            if (!sm_aModeSettings[eModeType.ToInt()].m_gAllowedViews.Contains(bIsFreeCamera))
            {
                CServerLog.GetLogger().debug($"CModeManager::CheckValidate() bIsFreeCamera {bIsFreeCamera} eModeType {eModeType}");
                return false;
            }
            
            // parkour, no intrusion
            if (CMapManager.sm_aParkourMaps.Contains(nMapIndex) && bAllowIntrusion)
            {
                CServerLog.GetLogger().debug($"CModeManager::CheckValidate() PARKOUR bAllowIntrusion {bAllowIntrusion} eModeType {eModeType}");
                return false;
            }
            
            return true;*/
        }
    }
}