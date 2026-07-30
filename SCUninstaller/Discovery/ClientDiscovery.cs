using System.Collections.Generic;
using SCUninstaller.Models;

namespace SCUninstaller.Discovery;

internal static class ClientDiscovery
{
    public static List<ClientInfo> FindAll()
    {
        var results = new List<ClientInfo>();

        foreach (var key in RegistryDiscovery.FindUniKeys())
        {
            results.Add(new ClientInfo
            {
                KeyName = key.KeyName,
                DisplayName = key.DisplayValue,
                RegistryPath = key.KeyPath,
                UninstallString = RegistryDiscovery.ReadRegistryValue(key.KeyPath, "UninstallString") ?? string.Empty,
                QuietUninstallString = RegistryDiscovery.ReadRegistryValue(key.KeyPath, "QuietUninstallString") ?? string.Empty,
                InstallLocation = RegistryDiscovery.ReadRegistryValue(key.KeyPath, "InstallLocation") ?? string.Empty
            });
        }

        return results;
    }
}
