using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using SCUninstaller.Discovery;
using SCUninstaller.Logging;
using SCUninstaller.Models;

namespace SCUninstaller.Removal;

internal static class InstallerRecordRemover
{
    public static void RemoveAll(UninstallLogger logger, RemovalResult result)
    {
        var records = InstallerRecordDiscovery.FindAll();
        if (records.Count == 0)
        {
            return;
        }

        using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

        foreach (var record in records)
        {
            try
            {
                switch (record.Kind)
                {
                    case InstallerRecordKind.UserDataProductKey:
                    case InstallerRecordKind.FeatureKey:
                        DeleteKey(hklm, record.Path);
                        logger.LogRegistryDeleted($@"HKLM\{record.Path}");
                        break;

                    case InstallerRecordKind.UpgradeCodeValue:
                    case InstallerRecordKind.ComponentValue:
                        DeleteValue(hklm, record);
                        logger.Write("REGISTRY", $@"Deleted value {record.ValueName} from HKLM\{record.Path}");
                        break;

                    case InstallerRecordKind.CachedMsi:
                        if (File.Exists(record.Path))
                        {
                            File.SetAttributes(record.Path, FileAttributes.Normal);
                            File.Delete(record.Path);
                        }

                        logger.LogFileDeleted(record.Path);
                        break;
                }
            }
            catch (Exception ex)
            {
                var message = $"Failed to remove installer record {record.Describe()}: {ex.Message}";
                logger.Write("ERROR", message);
                result.AddError(message);
            }
        }
    }

    private static void DeleteKey(RegistryKey hklm, string path)
    {
        var split = path.LastIndexOf('\\');
        using var parent = hklm.OpenSubKey(path.Substring(0, split), writable: true);
        parent?.DeleteSubKeyTree(path.Substring(split + 1), throwOnMissingSubKey: false);
    }

    private static void DeleteValue(RegistryKey hklm, InstallerRecordInfo record)
    {
        using var key = hklm.OpenSubKey(record.Path, writable: true);
        if (key == null)
        {
            return;
        }

        key.DeleteValue(record.ValueName!, throwOnMissingValue: false);

        // Drop an UpgradeCodes entry once nothing refers to it any more.
        if (record.Kind == InstallerRecordKind.UpgradeCodeValue &&
            key.GetValueNames().All(string.IsNullOrEmpty) &&
            key.SubKeyCount == 0)
        {
            key.Close();
            DeleteKey(hklm, record.Path);
        }
    }
}
