using System;
using System.Collections.Generic;
using Microsoft.Win32;
using SCUninstaller.Models;

namespace SCUninstaller.Discovery;

internal static class RegistryDiscovery
{
    private const string ServicesPath = @"SYSTEM\CurrentControlSet\Services";
    private const string ProductsPath = @"SOFTWARE\Classes\Installer\Products";
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string UninstallWow64Path = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";

    public static List<RegistryKeyInfo> FindAll()
    {
        var results = new List<RegistryKeyInfo>();
        results.AddRange(FindServiceKeys());
        results.AddRange(FindProductKeys());
        results.AddRange(FindUniKeys());
        return results;
    }

    public static List<RegistryKeyInfo> FindServiceKeys()
    {
        return FindKeysByNamePrefix(ServicesPath, RegistryKeyType.ServiceKey, keyName =>
            keyName.StartsWith(Constants.ClientPrefix, StringComparison.Ordinal) ? keyName : null);
    }

    public static List<RegistryKeyInfo> FindProductKeys()
    {
        var results = new List<RegistryKeyInfo>();

        using var baseKey = Registry.LocalMachine.OpenSubKey(ProductsPath);
        if (baseKey == null)
        {
            return results;
        }

        foreach (var subKeyName in baseKey.GetSubKeyNames())
        {
            try
            {
                using var subKey = baseKey.OpenSubKey(subKeyName);
                var productName = subKey?.GetValue("ProductName") as string;
                if (productName != null && productName.StartsWith(Constants.ClientPrefix, StringComparison.Ordinal))
                {
                    results.Add(new RegistryKeyInfo
                    {
                        Type = RegistryKeyType.ProductKey,
                        KeyPath = $@"HKLM\{ProductsPath}\{subKeyName}",
                        KeyName = subKeyName,
                        DisplayValue = productName
                    });
                }
            }
            catch
            {
                // Skip inaccessible keys.
            }
        }

        return results;
    }

    public static List<RegistryKeyInfo> FindUniKeys()
    {
        var results = new List<RegistryKeyInfo>();
        results.AddRange(FindUniKeysInPath(UninstallPath));
        results.AddRange(FindUniKeysInPath(UninstallWow64Path));
        return results;
    }

    private static List<RegistryKeyInfo> FindUniKeysInPath(string relativePath)
    {
        var results = new List<RegistryKeyInfo>();

        using var baseKey = Registry.LocalMachine.OpenSubKey(relativePath);
        if (baseKey == null)
        {
            return results;
        }

        foreach (var subKeyName in baseKey.GetSubKeyNames())
        {
            try
            {
                using var subKey = baseKey.OpenSubKey(subKeyName);
                var displayName = subKey?.GetValue("DisplayName") as string;
                if (displayName != null && displayName.StartsWith(Constants.ClientPrefix, StringComparison.Ordinal))
                {
                    results.Add(new RegistryKeyInfo
                    {
                        Type = RegistryKeyType.UniKey,
                        KeyPath = $@"HKLM\{relativePath}\{subKeyName}",
                        KeyName = subKeyName,
                        DisplayValue = displayName
                    });
                }
            }
            catch
            {
                // Skip inaccessible keys.
            }
        }

        return results;
    }

    private static List<RegistryKeyInfo> FindKeysByNamePrefix(
        string relativePath,
        RegistryKeyType keyType,
        Func<string, string?> getDisplayValue)
    {
        var results = new List<RegistryKeyInfo>();

        using var baseKey = Registry.LocalMachine.OpenSubKey(relativePath);
        if (baseKey == null)
        {
            return results;
        }

        foreach (var subKeyName in baseKey.GetSubKeyNames())
        {
            var displayValue = getDisplayValue(subKeyName);
            if (displayValue == null)
            {
                continue;
            }

            results.Add(new RegistryKeyInfo
            {
                Type = keyType,
                KeyPath = $@"HKLM\{relativePath}\{subKeyName}",
                KeyName = subKeyName,
                DisplayValue = displayValue
            });
        }

        return results;
    }

    public static string? ReadRegistryValue(string fullKeyPath, string valueName)
    {
        var relativePath = fullKeyPath.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase)
            ? fullKeyPath.Substring(5)
            : fullKeyPath;

        using var key = Registry.LocalMachine.OpenSubKey(relativePath);
        return key?.GetValue(valueName) as string;
    }
}
