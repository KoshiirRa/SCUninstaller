using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using SCUninstaller.Models;

namespace SCUninstaller.Discovery;

// Finds the Windows Installer bookkeeping for ScreenConnect client products. When these are left
// behind (or the cached MSI is missing), a new install fails with MSI error 1714
// "The older version of ScreenConnect Client (...) cannot be removed".
// All lookups use the 64-bit registry view, where Windows Installer keeps this data.
internal static class InstallerRecordDiscovery
{
    private const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string UninstallWow64Path = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string ClassesProductsPath = @"SOFTWARE\Classes\Installer\Products";
    private const string FeaturesPath = @"SOFTWARE\Classes\Installer\Features";
    private const string UpgradeCodesPath = @"SOFTWARE\Classes\Installer\UpgradeCodes";
    private const string UserDataRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Installer\UserData\S-1-5-18";
    private const string UserDataProductsPath = UserDataRoot + @"\Products";
    private const string UserDataComponentsPath = UserDataRoot + @"\Components";

    public static List<InstallerRecordInfo> FindAll()
    {
        var results = new List<InstallerRecordInfo>();

        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

            foreach (var productId in FindProductIds(hklm))
            {
                AddKeyRecord(hklm, $@"{UserDataProductsPath}\{productId}", InstallerRecordKind.UserDataProductKey, results);
                AddKeyRecord(hklm, $@"{FeaturesPath}\{productId}", InstallerRecordKind.FeatureKey, results);
                AddCachedMsi(hklm, productId, results);
                AddValueRecords(hklm, UpgradeCodesPath, productId, InstallerRecordKind.UpgradeCodeValue, results);
                AddValueRecords(hklm, UserDataComponentsPath, productId, InstallerRecordKind.ComponentValue, results);
            }
        }
        catch
        {
            // Best effort discovery.
        }

        return results;
    }

    // Windows Installer "packed" GUID: first three groups reversed, last two groups nibble-swapped.
    public static string? PackGuid(string guidText)
    {
        if (!Guid.TryParse(guidText, out var guid))
        {
            return null;
        }

        var hex = guid.ToString("N").ToUpperInvariant();
        return Reverse(hex.Substring(0, 8)) +
               Reverse(hex.Substring(8, 4)) +
               Reverse(hex.Substring(12, 4)) +
               SwapPairs(hex.Substring(16, 16));
    }

    private static string Reverse(string text)
    {
        var chars = text.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }

    private static string SwapPairs(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i + 1 < chars.Length; i += 2)
        {
            (chars[i], chars[i + 1]) = (chars[i + 1], chars[i]);
        }

        return new string(chars);
    }

    private static bool IsClientName(object? value) =>
        value is string name && name.StartsWith(Constants.ClientPrefix, StringComparison.Ordinal);

    private static HashSet<string> FindProductIds(RegistryKey hklm)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in new[] { UninstallPath, UninstallWow64Path })
        {
            using var baseKey = hklm.OpenSubKey(path);
            if (baseKey == null)
            {
                continue;
            }

            foreach (var name in baseKey.GetSubKeyNames())
            {
                try
                {
                    using var sub = baseKey.OpenSubKey(name);
                    var packed = PackGuid(name);
                    if (packed != null && IsClientName(sub?.GetValue("DisplayName")))
                    {
                        ids.Add(packed);
                    }
                }
                catch
                {
                    // Skip inaccessible keys.
                }
            }
        }

        using (var products = hklm.OpenSubKey(ClassesProductsPath))
        {
            if (products != null)
            {
                foreach (var name in products.GetSubKeyNames())
                {
                    try
                    {
                        using var sub = products.OpenSubKey(name);
                        if (IsClientName(sub?.GetValue("ProductName")))
                        {
                            ids.Add(name);
                        }
                    }
                    catch
                    {
                        // Skip inaccessible keys.
                    }
                }
            }
        }

        using (var userData = hklm.OpenSubKey(UserDataProductsPath))
        {
            if (userData != null)
            {
                foreach (var name in userData.GetSubKeyNames())
                {
                    try
                    {
                        using var props = userData.OpenSubKey(name + @"\InstallProperties");
                        if (IsClientName(props?.GetValue("DisplayName")))
                        {
                            ids.Add(name);
                        }
                    }
                    catch
                    {
                        // Skip inaccessible keys.
                    }
                }
            }
        }

        // Only well-formed 32-char packed ids are ever used to build registry paths.
        ids.RemoveWhere(id => id.Length != 32 || !id.All(Uri.IsHexDigit));
        return ids;
    }

    private static void AddKeyRecord(
        RegistryKey hklm, string path, InstallerRecordKind kind, List<InstallerRecordInfo> results)
    {
        using var key = hklm.OpenSubKey(path);
        if (key != null)
        {
            results.Add(new InstallerRecordInfo { Kind = kind, Path = path });
        }
    }

    private static void AddValueRecords(
        RegistryKey hklm, string parentPath, string productId, InstallerRecordKind kind,
        List<InstallerRecordInfo> results)
    {
        using var parent = hklm.OpenSubKey(parentPath);
        if (parent == null)
        {
            return;
        }

        foreach (var name in parent.GetSubKeyNames())
        {
            try
            {
                using var sub = parent.OpenSubKey(name);
                var valueName = sub?.GetValueNames()
                    .FirstOrDefault(v => string.Equals(v, productId, StringComparison.OrdinalIgnoreCase));
                if (valueName != null)
                {
                    results.Add(new InstallerRecordInfo
                    {
                        Kind = kind,
                        Path = $@"{parentPath}\{name}",
                        ValueName = valueName
                    });
                }
            }
            catch
            {
                // Skip inaccessible keys.
            }
        }
    }

    private static void AddCachedMsi(RegistryKey hklm, string productId, List<InstallerRecordInfo> results)
    {
        try
        {
            using var props = hklm.OpenSubKey($@"{UserDataProductsPath}\{productId}\InstallProperties");
            var local = props?.GetValue("LocalPackage") as string;
            if (string.IsNullOrWhiteSpace(local))
            {
                return;
            }

            // Only ever touch .msi files directly inside %WINDIR%\Installer.
            var installerDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Installer");
            var full = Path.GetFullPath(local);
            if (string.Equals(Path.GetDirectoryName(full), installerDir, StringComparison.OrdinalIgnoreCase) &&
                full.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) &&
                File.Exists(full))
            {
                results.Add(new InstallerRecordInfo { Kind = InstallerRecordKind.CachedMsi, Path = full });
            }
        }
        catch
        {
            // Ignore unreadable or malformed LocalPackage values.
        }
    }
}
