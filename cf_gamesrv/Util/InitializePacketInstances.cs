using System;
using System.Linq;
using cf_gamesrv.Log;
using cf_gamesrv.Packet;

namespace cf_gamesrv.Util
{
    public static class CInitializePacketInstances
    {
        public static int Initial()
        {
            try
            {
                var types = AppDomain.CurrentDomain.GetAssemblies()
                    .SelectMany(a => a.GetTypes().Where(t => t.GetInterfaces().Contains(typeof(IPacketImplement))))
                    .ToArray();
                foreach (var type in types)
                foreach (var attributes in type.GetCustomAttributes(false))
                {
                    var pi = (PacketImpl) attributes;
                    if (pi == null) continue;
                    var obj = Activator.CreateInstance(type);

                    var header = (uint) (pi.m_nFirst << 16 | pi.m_nSecond << 8 | pi.m_nThird);
                    
                    //CServerLog.GetLogger()
                    //    .debug(
                    //        $"Adding Packet Instance {type.Name}({pi.m_nFirst:x2}{pi.m_nSecond:x2}{pi.m_nThird:x2}, {pi.m_nServerType})");
                    
                    CSharedVariable.PacketInstances.Add(new CSharedVariable.LogicPacketFilter {Header = header, ServerType = pi.m_nServerType}, 
                        (IPacketImplement) obj);
                    
                }
            }
            catch (Exception e)
            {
                CServerLog.GetLogger().error($"Failure Initialize Packet Instances, ErrCode = {e.HResult}");
                return -1;
            }

            //CLogger.GetLogger().info("Success Initialize Packet Instances");
            return 0;
        }
    }
}