using System;
using Microsoft.Win32;
using SCUninstaller.Discovery;
using SCUninstaller.Logging;
using SCUninstaller.Models;

namespace SCUninstaller.Removal;

internal static class RegistryRemover
{
    public static void RemoveAll(UninstallLogger logger, RemovalResult result)
    {
        foreach (var key in RegistryDiscovery.FindAll())
        {
            try
            {
                DeleteRegistryKey(key);
                logger.LogRegistryDeleted(key.KeyPath);
            }
            catch (Exception ex)
            {
                var message = $"Failed to delete registry key {key.KeyPath}: {ex.Message}";
                logger.LogRegistryError(key.KeyPath, ex.Message);
                result.AddError(message);
            }
        }
    }

    private static void DeleteRegistryKey(RegistryKeyInfo key)
    {
        var relativePath = key.KeyPath.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase)
            ? key.KeyPath.Substring(5)
            : key.KeyPath;

        var lastSeparator = relativePath.LastIndexOf('\\');
        if (lastSeparator < 0)
        {
            throw new InvalidOperationException($"Invalid registry key path: {key.KeyPath}");
        }

        var parentPath = relativePath.Substring(0, lastSeparator);
        var keyName = relativePath.Substring(lastSeparator + 1);

        using var parentKey = Registry.LocalMachine.OpenSubKey(parentPath, writable: true);
        if (parentKey == null)
        {
            throw new InvalidOperationException($"Parent registry key not found: {parentPath}");
        }

        parentKey.DeleteSubKeyTree(keyName, throwOnMissingSubKey: false);
    }
}
