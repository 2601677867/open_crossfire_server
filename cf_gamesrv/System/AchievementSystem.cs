using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using cf_gamesrv.Log;
using cf_gamesrv.Socket;
using cf_gamesrv.Util;
using Commons;
using DBGWMGR;
using Network.Packet;
using Network.Protocol;
using Network.ProtocolStruct;
using Network.ProtocolStruct.Achievement;
using Network.Server;

using static Network.Protocol.P_SZ;
using static Network.Assert.ProtocolAssert;
using static Network.Protocol.MM_PK;

namespace cf_gamesrv.System
{
    public class CAchievementSystem : CSingleton<CAchievementSystem>
    {
        private readonly Dictionary<int, ST_ACHIEVE_OBJECT> m_dicAchievements;
        private PROTO_ACHIEVEMENT_PASSIVE_LIST_RES m_tPassiveList;
        private int m_nAchievementCount;

        public CAchievementSystem()
        {
            m_tPassiveList = new PROTO_ACHIEVEMENT_PASSIVE_LIST_RES();
            m_tPassiveList.m_passiveList = new ST_ACHIEVE_PASSIVE[MAX_ACHIEVEMENT_PASSIVE_LIST];
            m_dicAchievements = new Dictionary<int, ST_ACHIEVE_OBJECT>();
        }

        public int GetAchievementCount()
        {
            return m_nAchievementCount;
        }
        
        public void GetAchieveList(E_ACHIEVE_CATEGORY eCategory,
            ref PROTO_ACHIEVEMENT_LIST_RES tList, 
            ref Dictionary<int, ST_ACHIEVE_OBJECT>.Enumerator enumerator, int nCount)
        {
            if (eCategory == E_ACHIEVE_CATEGORY.E_AC_NONE) return;

            var i = 0;
            while (i < nCount && enumerator.MoveNext())
            {
                var tObject = enumerator.Current.Value;
                
                if (tObject.m_category != eCategory) continue;
                tList.m_objects[i].m_nIndex = tObject.m_nIndex;
                tList.m_objects[i].m_section = tObject.m_section;
                tList.m_objects[i].m_cCondition = tObject.m_cCondition;

                tList.m_objects[i].m_subObjects = new ST_ACHIEVE_OBJECT.ST_SUB_OBJECT[5];
                if (tObject.m_subObjects.Count != 0)
                {
                    var j = 0;
                    foreach (var tSubObj in tObject.m_subObjects)
                    {
                        tList.m_objects[i].m_subObjects[j] = tSubObj;
                        j++;
                    }
                }

                tList.m_objects[i].m_passiveMainCode = tObject.m_passiveMainCode[0];
                
                i++;
            }

            tList.m_category = eCategory;
            tList.m_nCount = i;
        }

        public void GetAchieveListPacket(E_ACHIEVE_CATEGORY category)
        {
            var tList = new PROTO_ACHIEVEMENT_LIST_RES();
            tList.m_objects = new sObject[MAX_ACHIEVEMENT_LIST];
            
            var nSentCount = 0;
            var enumerator = m_dicAchievements.GetEnumerator();
            
            do
            {
                GetAchieveList(category, ref tList, ref enumerator, MAX_ACHIEVEMENT_LIST);

                if (nSentCount == 0 || tList.m_nCount > 0)
                {
                    var cPacket = new CPacket();
                    cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacket.SetSecondClass(PROTOCOL_ACHIEVEMENT_SYSTEM);
                    cPacket.SetThirdClass(PROTOCOL_ACHIEVEMENT_LIST_RES);
                    cPacket.CopyToUserDataArea(tList, tList.GetSize());
                    
                    var data = cPacket.GetPacketData();
                    var ostream = new BinaryWriter(File.Open($"./achieve_list_{category}_{nSentCount}", FileMode.OpenOrCreate));
                    ostream.Write(data);
                    ostream.Close();
                   
                    nSentCount++;
                }
            } while (tList.m_nCount != 0);
        }

        private void DebugWriteData(string szName, byte[] data)
        {
            var ostream = new BinaryWriter(File.Open($"./achieve_data_{szName}", FileMode.OpenOrCreate));
            ostream.Write(data);
            ostream.Close();
        }
        
        public void Test_AchieveListPacket()
        {
            GetAchieveListPacket(E_ACHIEVE_CATEGORY.E_AC_COMBAT);
            GetAchieveListPacket(E_ACHIEVE_CATEGORY.E_AC_SYSTEM);
            GetAchieveListPacket(E_ACHIEVE_CATEGORY.E_AC_HIDDEN);

            var tUserDataList = new ST_OBJECT();
            CServerLog.GetLogger().info("AchieveUserDataList Size = {0}", Marshal.SizeOf(tUserDataList));
        }
        
        public void onPacket_AchieveList(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_ACHIEVEMENT_LIST_REQ tReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReq) );
            
            var tList = new PROTO_ACHIEVEMENT_LIST_RES();
            tList.m_objects = new sObject[MAX_ACHIEVEMENT_LIST];

            var nSentCount = 0;
            var enumerator = m_dicAchievements.GetEnumerator();
            
            do
            {
                GetAchieveList(tReq.m_category, ref tList, ref enumerator, MAX_ACHIEVEMENT_LIST);

                if (nSentCount == 0 || tList.m_nCount > 0)
                {
                    cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacket.SetSecondClass(PROTOCOL_ACHIEVEMENT_SYSTEM);
                    cPacket.SetThirdClass(PROTOCOL_ACHIEVEMENT_LIST_RES);
                    cPacket.CopyToUserDataArea(tList, tList.GetSize());
                    CServer.SendMessage(cContext, cPacket);
                    nSentCount++;
                }
            } while (tList.m_nCount != 0);

            enumerator.Dispose();
        }
        
        public void onPacket_PassiveList(CMMUserContext cContext, CPacket cPacket)
        {
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ACHIEVEMENT_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_ACHIEVEMENT_PASSIVE_LIST_RES);
            cPacket.CopyToUserDataArea(m_tPassiveList, m_tPassiveList.GetSize());
            CServer.SendMessage(cContext, cPacket);
        }

        private void CopyAchieveUserData(
            ref PROTO_ACHIEVEMENT_USERDATA_RES tList,
            ref PROTO_ACHIEVEMENT_USERDATA_REQ tReq,
            CMMUserContext cContext)
        {
            tList.m_req = tReq;
            
            foreach (var stAchieve in cContext.tStatInfo.tAchieve.m_achieves)
            {
                if (!m_dicAchievements.TryGetValue(stAchieve.m_nIndex, out var tAchieveObj)) continue;
                if (tAchieveObj.m_category != tReq.m_category) continue;

                tList.m_Objects[tList.m_nCount] = stAchieve;

                var stAchieve_copy = stAchieve;
                copyCurPassiveLimitValue(ref tList.m_Objects[tList.m_nCount].m_nCurLimitValue, ref stAchieve_copy);
                
                tList.m_nCount++;
            }
        }

        private void SendAchievementResult(CMMUserContext cContext)
        {
            var tResult = new PROTO_ACHIEVEMENT_RESULT();
            
            foreach (var ntyAchieve in cContext.tStatInfo.tAchieve.m_ntyClientAchieves)
            {
                tResult.m_objectInfos[tResult.m_nCount] = ntyAchieve;
                
                tResult.m_nCount++;
                if (tResult.m_nCount >= MAX_ACHIEVEMENT_RESULT)
                {
                    var cPacket = new CPacket();
                    cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
                    cPacket.SetSecondClass(PROTOCOL_ACHIEVEMENT_SYSTEM);
                    cPacket.SetThirdClass(PROTOCOL_ACHIEVEMENT_RESULT);
                    cPacket.CopyToUserDataArea(tResult, tResult.GetSize());
                    CServer.SendMessage(cContext, cPacket);

                    tResult.m_nCount = 0;
                }
            }
            
            cContext.tStatInfo.tAchieve.m_ntyClientAchieves.Clear();
        }
        
        public void onPacket_AchieveUserData(CMMUserContext cContext, CPacket cPacket)
        {
            PROTO_ACHIEVEMENT_USERDATA_REQ tReq = default;
            PROTOCOL_ASSERT( cPacket.CopyFromUserDataArea(ref tReq) );
            
            var tList = new PROTO_ACHIEVEMENT_USERDATA_RES();
            tList.m_Objects = new ST_OBJECT[MAX_ACHIEVEMENT_USERDATA_LIST];

            CopyAchieveUserData(ref tList, ref tReq, cContext);
            
            cPacket.SetFirstClass(PROTOCOL_MM_FIRST);
            cPacket.SetSecondClass(PROTOCOL_ACHIEVEMENT_SYSTEM);
            cPacket.SetThirdClass(PROTOCOL_ACHIEVEMENT_USERDATA_RES);
            cPacket.CopyToUserDataArea(tList, tList.GetSize());
            CServer.SendMessage(cContext, cPacket);

            //DebugWriteData($"UserData_{cContext.tStatInfo.lUSN}_{tReq.m_category}", cPacket.GetData());
            
            processNotifyAchieveResult(cContext);
            SendAchievementResult(cContext);
        }

        public bool LoadUserAchieve(CMMUserContext cContext)
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(
                E_GDBGW_DEFS.QUERY_LOAD_USER_ACHIEVEMENT, out var cParser,
                cContext.tStatInfo.nUserID);
            if (!bSuccess) return false;
            
            while (cParser.Peek())
            {
                var nCurIndex = 1;

                // MAIN_INDEX, SUB_VALUE_1, SUB_VALUE_2, SUB_VALUE_3, SUB_VALUE_4, SUB_VALUE_5, LIMIT_VALUE, ISNULL(NOTIFY,'0')
                var stObject = new ST_OBJECT();
                stObject.m_nIndex = cParser.GetInt(nCurIndex++);
                stObject.m_subObjects = new ST_SUB_OBJECT[5];
                for (var i = 0; i < 5; i++)
                {
                    var szSubValue = cParser.GetString(nCurIndex++);
                    var aSubValues = szSubValue.Split('-');
                    var count = Math.Min(aSubValues.Length, 2);

                    stObject.m_subObjects[i].m_nIndex = i + 1;
                    stObject.m_subObjects[i].m_values = new int[2];
                    for (var j = 0; j < count; j++)
                        stObject.m_subObjects[i].m_values[j] = Convert.ToInt32(aSubValues[j]);
                }

                if (!m_dicAchievements.TryGetValue(stObject.m_nIndex, out var stAchieveObj)) continue;

                stObject.m_nPassiveLev = new int[1];
                stObject.m_nCurLimitValue = new long[1];
                for (var i = 0; i < 1; i++)
                {
                    var szLimitValue = cParser.GetString(nCurIndex++);
                    var aLimitValues = szLimitValue.Split('-');
                    if (szLimitValue.StartsWith("-1"))
                    {
                        aLimitValues = new[] {szLimitValue};
                    }

                    if (stAchieveObj.m_passives.Count == 0) continue;
                    var stPassive = stAchieveObj.m_passives[0];
                    if (stPassive.m_eLimitType == E_ACHIEVE_PASSIVE_LIMIT_TYPE.E_AP_LT_COUNT)
                    {
                        if (aLimitValues.Length == 1)
                        {
                            var lCurrent = Convert.ToInt64(DateTime.Now.ToString("yyyyMMdd0000"));
                            var lLastPlay = Convert.ToInt64(cContext.tStatInfo.szLastPlayDate);

                            if (lLastPlay >= lCurrent)
                            {
                                stObject.m_nCurLimitValue[0] = Convert.ToInt64(aLimitValues[0]);
                            }
                            else
                            {
                                stObject.m_nCurLimitValue[0] = stPassive.m_nLimitValue;
                            }
                        }
                        else
                        {
                            var lCurrent = Convert.ToInt64(DateTime.Now.ToString("yyyyMMddHHmm"));
                            var lTime = Convert.ToInt64(aLimitValues[1]);
                            if (lTime >= lCurrent)
                            {
                                stObject.m_nCurLimitValue[0] = Convert.ToInt64(aLimitValues[0]);
                            }
                            else
                            {
                                stObject.m_nCurLimitValue[0] = stPassive.m_nLimitValue;
                            }
                        }
                    }
                    else if (stPassive.m_eLimitType == E_ACHIEVE_PASSIVE_LIMIT_TYPE.E_AP_LT_DAY)
                    {
                        stObject.m_nCurLimitValue[0] = Convert.ToInt64(aLimitValues[0]);
                    }
                }

                var nNotify = cParser.GetInt(nCurIndex++);
                if (nNotify > 1)
                {
                    cContext.tStatInfo.tAchieve.m_ntyAchieves.Add(stObject);
                }

                cContext.tStatInfo.tAchieve.m_achieves.Add(stObject);
            }

            CAchievementData.GetInstance().makeUserAchievementData(cContext);
            
            return true;
        }
        
        public bool GetAchieve(int nMainIndex, out ST_ACHIEVE_OBJECT stAchieveObject)
        {
            return m_dicAchievements.TryGetValue(nMainIndex, out stAchieveObject);
        }

        public ST_OBJECT? GetUserAchieve(CMMUserContext cContext, int nMainIndex)
        {
            var iIndex = cContext.tStatInfo.tAchieve.m_achieves.FindIndex(x => x.m_nIndex == nMainIndex);
            return iIndex == -1 ? (ST_OBJECT?) null : cContext.tStatInfo.tAchieve.m_achieves[iIndex];
        }

        public void processNotifyAchieveResult(CMMUserContext cContext)
        {
            foreach (var tNtyAchieve in cContext.tStatInfo.tAchieve.m_ntyAchieves)
            {
                var stObjectNullable = GetUserAchieve(cContext, tNtyAchieve.m_nIndex);
                if (stObjectNullable == null)
                {
                    CServerLog.PrintPrimaryError(
                        "{0} :: USN = {1}, ACHIEVE_INDEX = {2}",
                        "CAchievementSystem::processNotifyAchieveResult",
                        cContext.tStatInfo.nUserID,
                        tNtyAchieve.m_nIndex);
                    continue;
                }

                var stObject = stObjectNullable.Value;
                var tClientObj = new MM_PK.PROTO_ACHIEVEMENT_RESULT.ST_OBJECT();
                tClientObj.m_subObjects = new PROTO_ACHIEVEMENT_RESULT.ST_SUBOBJECT[5];
                
                convertClientSendUserObject(ref tClientObj, ref stObject);
                tClientObj.m_subObjects[stObject.m_subObjects[0].m_nIndex - 1].m_bSuccess = true;

                if (!CServerDataManager.SetAchieveNotify(cContext.tStatInfo.nUserID, tClientObj.m_nIndex)) continue;

                sub_5329A0(cContext, ref tClientObj);
                
                cContext.tStatInfo.tAchieve.m_ntyClientAchieves.Add(tClientObj);
            }
            
            cContext.tStatInfo.tAchieve.m_ntyAchieves.Clear();
        }

        private void sub_5329A0(CMMUserContext cContext, ref MM_PK.PROTO_ACHIEVEMENT_RESULT.ST_OBJECT tClientObj)
        {
            var nMainIndex = tClientObj.m_nIndex;
            if (!m_dicAchievements.TryGetValue(nMainIndex, out var stAchieveObj)) return;
            var stObjectNullable = GetUserAchieve(cContext, nMainIndex);
            if (stObjectNullable == null) return;
            var stObject = stObjectNullable.Value;
            
            for (var i = 0; i < 5; i++)
            {
                if (!tClientObj.m_subObjects[i].m_bSuccess) continue;
                if (stAchieveObj.m_subObjects.Count <= i) break;
                
                for (var j = 0; j < 2; j++)
                {
                    // process reward log
                }

                tClientObj.m_nPassiveLev = new int[1];
                tClientObj.m_nPassiveLev[0] = -1;
                tClientObj.m_nCurPassiveLimitValue = new long[1];
                tClientObj.m_nCurPassiveLimitValue[0] = -1;
                
                for (var j = 0; j < 1; j++)
                {
                    if (stAchieveObj.m_passives.Count <= j) break;
                    var passives = stAchieveObj.m_passives[j];
                    
                    var passiveLev = Math.Max(stObject.m_nPassiveLev[j], stAchieveObj.m_subObjects[i].m_nPassiveLev[j]);
                    stObject.m_nPassiveLev[j] = passiveLev;
                    tClientObj.m_nPassiveLev[j] = stObject.m_nPassiveLev[j];

                    if (passives.m_eLimitType == E_ACHIEVE_PASSIVE_LIMIT_TYPE.E_AP_LT_COUNT)
                    {
                        stObject.m_nCurLimitValue[j] = passives.m_nLimitValue;
                        tClientObj.m_nCurPassiveLimitValue[j] = stObject.m_nCurLimitValue[j];
                    }
                    else if (passives.m_eLimitType == E_ACHIEVE_PASSIVE_LIMIT_TYPE.E_AP_LT_DAY)
                    {
                        var szNewLimitDT = DateTime.Now.AddDays(passives.m_nLimitValue).ToString("yyyyMMddHHmm");
                        stObject.m_nCurLimitValue[j] = Convert.ToInt64(szNewLimitDT);
                        copyCurPassiveLimitValue(ref tClientObj.m_nCurPassiveLimitValue, ref stObject);
                    }
                }
            }

            // no other solution yet, have to deep copy struct & deepy copy to replace it again
            var iIndex = cContext.tStatInfo.tAchieve.m_achieves.FindIndex(x => x.m_nIndex == nMainIndex);
            cContext.tStatInfo.tAchieve.m_achieves[iIndex] = stObject;
        }

        public void copyCurPassiveLimitValue(ref long[] aCurPassiveLimitValue, ref ST_OBJECT stObject)
        {
            for (var i = 0; i < 1; i++)
                aCurPassiveLimitValue[i] = stObject.m_nCurLimitValue[i];
            
            // todo check time...
        }

        public void convertClientSendUserObject(
            ref MM_PK.PROTO_ACHIEVEMENT_RESULT.ST_OBJECT tClientObj,
            ref ST_OBJECT stObject)
        {
            if (!m_dicAchievements.TryGetValue(stObject.m_nIndex, out var stAchieve))
            {
                CServerLog.GetLogger().error("CAchievementSystem::convertClientSendUserObject, if(!pObjectInfo)");
                return;
            }

            tClientObj.m_nIndex = stAchieve.m_nIndex;
            tClientObj.m_category = stAchieve.m_category;
            tClientObj.m_nPassiveLev = new int[1];
            tClientObj.m_nCurPassiveLimitValue = new long[1];
            for (var i = 0; i < 1; i++)
                tClientObj.m_nPassiveLev[i] = stObject.m_nPassiveLev[i];
            copyCurPassiveLimitValue(ref tClientObj.m_nCurPassiveLimitValue, ref stObject);

            var index = 0;
            foreach (var stSubObject in stAchieve.m_subObjects)
            {
                tClientObj.m_subObjects[index].m_nIndex = stSubObject.m_nSubIndex;
                tClientObj.m_subObjects[index].m_values = stObject.m_subObjects[index].m_values;
                tClientObj.m_subObjects[index].m_status = stObject.m_subObjects[index].m_status;
               
                tClientObj.m_subObjects[index].m_rewardItemInfo = new ST_REWARD_ITEM_INFO[2];
                // ???
                if (tClientObj.m_subObjects[index].m_bSuccess)
                    tClientObj.m_subObjects[index].m_nRewardCount = stSubObject.m_rewardInfo.m_nRewardItemCount;

                index++;
            }
        }
        
        public bool LoadLimitedList()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_ACHIEVEMENT_LIMITED, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var nMainIndex = cParser.GetInt(1);
                var lStartDate = cParser.GetLong(2);
                var lEndDate = cParser.GetLong(3);
                
                if (m_dicAchievements.TryGetValue(nMainIndex, out var stAchieveObject))
                {
                    stAchieveObject.lStartDate = lStartDate;
                    stAchieveObject.lEndDate = lEndDate;

                    m_dicAchievements[nMainIndex] = stAchieveObject;
                }
            }
            
            return true;
        }
        
        public bool LoadRewardList()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_ACHIEVEMENT_REWARD, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var nCurIndex = 1;
                
                // MAIN_INDEX, SUB_INDEX, REWARD_TYPE_1, REWARD_VALUE_1, REWARD_TYPE_2, REWARD_VALUE_2, PASSIVE_MAINCODE_1, PASSIVE_LEV_1
                var nMainIndex = cParser.GetInt(nCurIndex++);
                var nSubIndex = cParser.GetInt(nCurIndex++);
                
                if (!m_dicAchievements.TryGetValue(nMainIndex, out var stAchieveObject)) return false;

                var tNewSubObj = stAchieveObject.m_subObjects[nSubIndex - 1];
                
                var tReward = new ST_ACHIEVE_OBJECT.ST_REWARD_INFO();
                tReward.m_reward_type = new E_REWARD_TYPE[MAX_ACHIEVEMENT_REWARD_COUNT];
                tReward.m_nRewardValue = new long[MAX_ACHIEVEMENT_REWARD_COUNT];
                for (var i = 0; i < MAX_ACHIEVEMENT_REWARD_COUNT; i++)
                {
                    var szRewardType = cParser.GetString(nCurIndex++);
                    tReward.m_reward_type[i] = CSharedMethod.GetRewardTypeByString(szRewardType);
                    var lRewardValue = cParser.GetLong(nCurIndex++);
                    tReward.m_nRewardValue[i] = lRewardValue;

                    if (tReward.m_reward_type[i] != E_REWARD_TYPE.E_REWARD_TYPE_NONE)
                    {
                        tReward.m_nRewardItemCount++;
                    }

                    //tReward.padding = 0x04e30000;
                    
                    tNewSubObj.m_rewardInfo = tReward;
                }
                
                stAchieveObject.m_passiveMainCode = new int[1];
                tNewSubObj.m_nPassiveLev = new int[MAX_ACHIEVEMENT_PASSIVE_COUNT];
                //tNewSubObj.m_nPassiveLev[1] = 0x04e82788;
                //tNewSubObj.m_nPassiveLev[2] = 0x7711e434;
                //tNewSubObj.m_nPassiveLev[3] = 0x7948b8b3;
                //tNewSubObj.m_nPassiveLev[4] = 0x00000004;
                //tNewSubObj.m_nPassiveLev[5] = 0x05a00194;
                for (var i = 0; i < 1; i++)
                {
                    stAchieveObject.m_passiveMainCode[0] = cParser.GetInt(nCurIndex++);
                    tNewSubObj.m_nPassiveLev[i] = cParser.GetInt(nCurIndex++);
                }
                
                stAchieveObject.m_subObjects[nSubIndex - 1] = tNewSubObj;
                m_dicAchievements[nMainIndex] = stAchieveObject;
            }

            return true;
        }

        public bool LoadAchieveList()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_ACHIEVEMENT_INFO, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                // MAIN_INDEX, SUB_INDEX, STEP, CATEGORY, SECTION, CONDITION, TARGET_SRL,
                // DEFALUT_VALUE_1, DEFALUT_VALUE_2, TARGET_TYPE, TARGET_SUB_TYPE, TARGET_VALUE

                var bParallel = false;

                var nCurIndex = 1;
                
                var nMainIndex = cParser.GetInt(nCurIndex++);
                var nSubIndex = cParser.GetInt(nCurIndex++);
                var nStep = cParser.GetInt(nCurIndex++);
                var category = cParser.GetInt(nCurIndex++);
                var section = cParser.GetInt(nCurIndex++);
                var nCondition = cParser.GetByte(nCurIndex++);
                if ((int) E_ACHIEVE_CATEGORY.E_AC_MAX <= category || (int) E_ACHIEVE_CHECK_POINT.E_AS_MAX <= section)
                {
                    CServerLog.GetLogger().error(
                        "CAchievementSystem::LoadAchieveList, if(E_AC_MAX<=category||E_AS_MAX<=section)");
                    return false;
                }
                
                if (m_dicAchievements.ContainsKey(nMainIndex))
                {
                    for (var i = 0; i < m_dicAchievements[nMainIndex].m_subObjects.Count; i++)
                    {
                        if (m_dicAchievements[nMainIndex].m_subObjects[i].m_nStep == nStep)
                        {
                            // deep copy...
                            var tParallelNew = m_dicAchievements[nMainIndex].m_subObjects[i];
                            tParallelNew.m_bParallel = true;
                            m_dicAchievements[nMainIndex].m_subObjects[i] = tParallelNew;
                            
                            bParallel = true;

                            break;
                        }
                    }
                }
                else
                {
                    var tObject = new ST_ACHIEVE_OBJECT();

                    tObject.m_section = (E_ACHIEVE_CHECK_POINT)section;
                    tObject.m_category = (E_ACHIEVE_CATEGORY)category;
                    tObject.m_nIndex = nMainIndex;
                    tObject.m_cCondition = nCondition;
                    tObject.m_subObjects = new List<ST_ACHIEVE_OBJECT.ST_SUB_OBJECT>();
                    tObject.m_passives = new List<ST_ACHIEVE_PASSIVE>();
                    m_dicAchievements.Add(nMainIndex, tObject);
                }
                
                var tTarget = new ST_ACHIEVE_OBJECT.ST_TARGET_INFO();
                tTarget.m_byOrder = cParser.GetByte(nCurIndex++);
                tTarget.m_byDefalutValue = new byte[2];
                tTarget.m_byDefalutValue[0] = cParser.GetByte(nCurIndex++);
                tTarget.m_byDefalutValue[1] = cParser.GetByte(nCurIndex++);
                tTarget.m_byType = cParser.GetByte(nCurIndex++);
                tTarget.m_bySubType = cParser.GetByte(nCurIndex++);
                tTarget.m_nValue = cParser.GetInt(nCurIndex++);

                var bExist = false;
                for (var i = 0; i < m_dicAchievements[nMainIndex].m_subObjects.Count; i++)
                {
                    if (m_dicAchievements[nMainIndex].m_subObjects[i].m_nSubIndex == nSubIndex)
                    {
                        bExist = true;
                    }
                }

                if (!bExist)
                {
                    var tSubObject = new ST_ACHIEVE_OBJECT.ST_SUB_OBJECT();
                    tSubObject.m_nStep = nStep;
                    tSubObject.m_nSubIndex = nSubIndex;
                    tSubObject.m_bParallel = bParallel;
                    
                    tSubObject.m_nTargetCount = 1;
                    
                    tSubObject.m_targets = new ST_ACHIEVE_OBJECT.ST_TARGET_INFO[2];
                    tSubObject.m_targets[0] = tTarget;
                    
                    m_dicAchievements[nMainIndex].m_subObjects.Add(tSubObject);
                }
                
                // add target count, moved up

                m_nAchievementCount++;
            }
            
            return true;
        }
        
        public bool LoadPassiveList()
        {
            var bSuccess = CServerDataManager.ExecuteGameQuery(E_GDBGW_DEFS.QUERY_LOAD_ACHIEVEMENT_PASSIVE, out var cParser);
            if (!bSuccess) return false;

            while (cParser.Peek())
            {
                var id = m_tPassiveList.m_nCount;
                m_tPassiveList.m_nCount++;
                
                m_tPassiveList.m_passiveList[id].m_nMainCode = cParser.GetInt(1);
                m_tPassiveList.m_passiveList[id].m_eType = (E_ACHIEVE_PASSIVE_TYPE) cParser.GetInt(2);
                m_tPassiveList.m_passiveList[id].m_nSubType = cParser.GetInt(3);
                m_tPassiveList.m_passiveList[id].m_nRoundType = cParser.GetInt(4);
                m_tPassiveList.m_passiveList[id].m_nMapIndex = cParser.GetInt(5);
                m_tPassiveList.m_passiveList[id].m_eRewardType = (E_ACHIEVE_PASSIVE_REWARD_TYPE) cParser.GetInt(6);
                
                m_tPassiveList.m_passiveList[id].m_value_lev = new long[5];
                for (var i = 0; i < 5; i++)
                {
                    m_tPassiveList.m_passiveList[id].m_value_lev[i] = cParser.GetLong(7 + i);
                }
                m_tPassiveList.m_passiveList[id].m_eLimitType = (E_ACHIEVE_PASSIVE_LIMIT_TYPE) cParser.GetInt(12);
                m_tPassiveList.m_passiveList[id].m_nLimitValue = cParser.GetInt(13);

                if (m_dicAchievements.ContainsKey(m_tPassiveList.m_passiveList[id].m_nMainCode))
                {
                    m_dicAchievements[m_tPassiveList.m_passiveList[id].m_nMainCode].m_passives.Add(
                        m_tPassiveList.m_passiveList[id]);
                }
            }

            return true;
        }
    }
}