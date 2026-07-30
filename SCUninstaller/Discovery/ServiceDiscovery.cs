using System;
using System.Collections.Generic;
using System.Linq;
using System.ServiceProcess;
using SCUninstaller.Models;

namespace SCUninstaller.Discovery;

internal static class ServiceDiscovery
{
    public static List<ServiceInfo> FindAll()
    {
        var results = new List<ServiceInfo>();

        try
        {
            foreach (var service in ServiceController.GetServices())
            {
                using (service)
                {
                    if (service.ServiceName.StartsWith(Constants.ClientPrefix, StringComparison.Ordinal))
                    {
                        results.Add(new ServiceInfo
                        {
                            Name = service.ServiceName,
                            DisplayName = service.DisplayName
                        });
                    }
                }
            }
        }
        catch
        {
            // Best effort discovery.
        }

        return results;
    }
}
