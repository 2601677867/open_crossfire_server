using cf_gamesrv.Socket;
using Commons;
using Network.ProtocolStruct.Achievement;

namespace cf_gamesrv.System
{
    public class CAchievementData : CSingleton<CAchievementData>
    {
        public void makeUserAchievementData(CMMUserContext cContext)
        {
            for (var i = 0; i < cContext.tStatInfo.tAchieve.m_achieves.Count; i++)
            {
                var tAchieve = cContext.tStatInfo.tAchieve.m_achieves[i];

                if (!CAchievementSystem.GetInstance().GetAchieve(tAchieve.m_nIndex, out var stAchieveObject)) continue;

                for (var j = 0; j < 5; j++)
                {
                    if (tAchieve.m_subObjects[j].m_values[0] == 0)
                    {
                        tAchieve.m_subObjects[j].m_nIndex = -1;
                        continue;
                    }
                    
                    for (var k = 0; k < 1; k++)
                    {
                        var nStartedAchieve = 0;
                        var nNotCompletedAchieve = 0;
                    
                        var nTargetValue = stAchieveObject.m_subObjects[j].m_targets[k].m_nValue;
                    
                        for (var ii = 0; ii < 1; ii++)
                        {
                            if (tAchieve.m_subObjects[j].m_values[ii] < nTargetValue)
                            {
                                if (tAchieve.m_subObjects[j].m_values[ii] > 0)
                                    nStartedAchieve++;
                            }
                            else
                            {
                                nNotCompletedAchieve++;
                            }
                        }

                        if (nNotCompletedAchieve < nTargetValue)
                        {
                            if (nStartedAchieve <= 0)
                            {
                                if (j == 0 || tAchieve.m_subObjects[j].m_nIndex > 0)
                                    tAchieve.m_subObjects[j].m_status = E_ACHIEVE_STATUS.E_AS_NOT_COMPLETE;
                                else
                                    tAchieve.m_subObjects[j].m_status = E_ACHIEVE_STATUS.E_AS_NONE;
                            }
                            else
                            {
                                tAchieve.m_subObjects[j].m_status = E_ACHIEVE_STATUS.E_AS_NOT_COMPLETE;
                            }
                        }
                        else
                        {
                            tAchieve.m_subObjects[j].m_status = E_ACHIEVE_STATUS.E_AS_COMPLETE;
                        }
                    }
                }
                
                // todo passive level

                cContext.tStatInfo.tAchieve.m_achieves[i] = tAchieve;
            }
        }
    }
}