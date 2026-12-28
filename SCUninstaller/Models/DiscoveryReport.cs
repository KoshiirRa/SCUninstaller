using System.Collections.Generic;

namespace SCUninstaller.Models;

internal sealed class DiscoveryReport
{
    public List<ProcessInfo> Processes { get; } = new();
    public List<ServiceInfo> Services { get; } = new();
    public List<ClientInfo> Clients { get; } = new();
    public List<RegistryKeyInfo> RegistryKeys { get; } = new();
    public List<FileItemInfo> FileItems { get; } = new();
    public List<InstallerRecordInfo> InstallerRecords { get; } = new();

    public int ProcessCount => Processes.Count;
    public int ServiceCount => Services.Count;
    public int ClientCount => Clients.Count;
    public int RegistryKeyCount => RegistryKeys.Count;
    public int FileItemCount => FileItems.Count;
    public int InstallerRecordCount => InstallerRecords.Count;

    public bool HasItems =>
        ProcessCount + ServiceCount + ClientCount + RegistryKeyCount + FileItemCount + InstallerRecordCount > 0;
}
