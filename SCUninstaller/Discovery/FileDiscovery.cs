using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SCUninstaller.Logging;
using SCUninstaller.Models;

namespace SCUninstaller.Discovery;

internal static class FileDiscovery
{
    private static readonly string ProgramFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
    private static readonly string UsersRoot = @"C:\Users";
    private static readonly string SystemConfigRoot = @"C:\Windows\SysWOW64\config\systemprofile\AppData\Local";
    private static readonly string SystemTempRoot = @"C:\Windows\SystemTemp\ScreenConnect";

    public static List<FileItemInfo> FindAll(UninstallLogger? logger = null)
    {
        var results = new List<FileItemInfo>();
        results.AddRange(FindProgramFolders());
        results.AddRange(FindClickOnceFolders(logger));
        results.AddRange(FindUserConfigFolders());
        results.AddRange(FindSystemConfigFolders());
        results.AddRange(FindSystemTempFolders());
        results.AddRange(FindDownloadFiles());
        return results;
    }

    public static List<FileItemInfo> FindProgramFolders()
    {
        return FindClientPrefixDirectories(ProgramFilesX86, FileItemType.ProgramFolder);
    }

    // ClickOnce layout under %LOCALAPPDATA%\Apps\2.0:
    //   <r1>\<r2>\<appFolder>\          application files (the part we identify by content)
    //   <r1>\<r2>\Manifests\<appFolder>.*  manifests for that app
    //   Data\<r1>\<r2>\<appFolder>\    per-app data
    // Only <appFolder>s that contain ScreenConnect binaries, plus the same-named
    // manifests and data folders, are returned. Other ClickOnce apps are never touched.
    public static List<FileItemInfo> FindClickOnceFolders(UninstallLogger? logger = null)
    {
        var results = new List<FileItemInfo>();

        foreach (var userDirectory in GetUserDirectories())
        {
            var root = Path.Combine(userDirectory, "AppData", "Local", "Apps", "2.0");
            if (!Directory.Exists(root))
            {
                continue;
            }

            try
            {
                var appFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var r1 in Directory.GetDirectories(root))
                {
                    if (string.Equals(Path.GetFileName(r1), "Data", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    foreach (var r2 in Directory.GetDirectories(r1))
                    {
                        foreach (var appDir in Directory.GetDirectories(r2))
                        {
                            if (!IsScreenConnectClickOnceApp(appDir))
                            {
                                continue;
                            }

                            appFolderNames.Add(Path.GetFileName(appDir));
                            results.Add(new FileItemInfo
                            {
                                Type = FileItemType.ClickOnceFolder,
                                Path = appDir,
                                IsDirectory = true
                            });
                        }
                    }
                }

                if (appFolderNames.Count > 0)
                {
                    AddClickOnceCompanions(root, appFolderNames, results);
                }
            }
            catch (Exception ex)
            {
                logger?.LogInfo($"Skipped ClickOnce scan under {root}: {ex.Message}");
            }
        }

        return results;
    }

    private static bool IsScreenConnectClickOnceApp(string appDirectory)
    {
        try
        {
            return Directory.GetFiles(appDirectory, "ScreenConnect.*").Length > 0;
        }
        catch
        {
            return false;
        }
    }

    private static void AddClickOnceCompanions(
        string root,
        HashSet<string> appFolderNames,
        List<FileItemInfo> results)
    {
        // Manifests: <r1>\<r2>\Manifests\<appFolder>.* (files named after the app folder)
        foreach (var r1 in Directory.GetDirectories(root))
        {
            var isData = string.Equals(Path.GetFileName(r1), "Data", StringComparison.OrdinalIgnoreCase);

            foreach (var r2 in Directory.GetDirectories(r1))
            {
                if (isData)
                {
                    // Data\<r1>\<r2>\<appFolder>\
                    foreach (var r3 in Directory.GetDirectories(r2))
                    {
                        foreach (var dataDir in Directory.GetDirectories(r3))
                        {
                            if (appFolderNames.Contains(Path.GetFileName(dataDir)))
                            {
                                results.Add(new FileItemInfo
                                {
                                    Type = FileItemType.ClickOnceFolder,
                                    Path = dataDir,
                                    IsDirectory = true
                                });
                            }
                        }
                    }

                    continue;
                }

                var manifests = Path.Combine(r2, "Manifests");
                if (!Directory.Exists(manifests))
                {
                    continue;
                }

                foreach (var file in Directory.GetFiles(manifests))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (appFolderNames.Contains(name))
                    {
                        results.Add(new FileItemInfo
                        {
                            Type = FileItemType.ClickOnceFolder,
                            Path = file,
                            IsDirectory = false
                        });
                    }
                }
            }
        }
    }

    public static List<FileItemInfo> FindUserConfigFolders()
    {
        var results = new List<FileItemInfo>();

        foreach (var userDirectory in GetUserDirectories())
        {
            var localAppData = Path.Combine(userDirectory, "AppData", "Local");
            results.AddRange(FindClientPrefixDirectories(localAppData, FileItemType.UserConfigFolder));
        }

        return results;
    }

    public static List<FileItemInfo> FindSystemConfigFolders()
    {
        return FindClientPrefixDirectories(SystemConfigRoot, FileItemType.SystemConfigFolder);
    }

    public static List<FileItemInfo> FindSystemTempFolders()
    {
        var results = new List<FileItemInfo>();

        if (!Directory.Exists(SystemTempRoot))
        {
            return results;
        }

        results.Add(new FileItemInfo
        {
            Type = FileItemType.SystemTempFolder,
            Path = SystemTempRoot,
            IsDirectory = true
        });

        return results;
    }

    public static List<FileItemInfo> FindDownloadFiles()
    {
        var results = new List<FileItemInfo>();

        foreach (var userDirectory in GetUserDirectories())
        {
            var downloadsPath = Path.Combine(userDirectory, "Downloads");
            if (!Directory.Exists(downloadsPath))
            {
                continue;
            }

            try
            {
                foreach (var file in Directory.GetFiles(downloadsPath))
                {
                    var fileName = Path.GetFileName(file);
                    if (fileName.IndexOf("ScreenConnect", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        results.Add(new FileItemInfo
                        {
                            Type = FileItemType.DownloadFile,
                            Path = file,
                            IsDirectory = false
                        });
                    }
                }
            }
            catch
            {
                // Skip inaccessible download folders.
            }
        }

        return results;
    }

    private static List<FileItemInfo> FindClientPrefixDirectories(string rootPath, FileItemType itemType)
    {
        var results = new List<FileItemInfo>();

        if (!Directory.Exists(rootPath))
        {
            return results;
        }

        try
        {
            foreach (var directory in Directory.GetDirectories(rootPath))
            {
                var directoryName = Path.GetFileName(directory);
                if (directoryName.StartsWith(Constants.ClientPrefix, StringComparison.Ordinal))
                {
                    results.Add(new FileItemInfo
                    {
                        Type = itemType,
                        Path = directory,
                        IsDirectory = true
                    });
                }
            }
        }
        catch
        {
            // Skip inaccessible directories.
        }

        return results;
    }

    private static IEnumerable<string> GetUserDirectories()
    {
        if (!Directory.Exists(UsersRoot))
        {
            return Enumerable.Empty<string>();
        }

        try
        {
            return Directory.GetDirectories(UsersRoot)
                .Where(path =>
                {
                    var profileName = Path.GetFileName(path);
                    return !Constants.SkippedUserProfiles.Contains(profileName, StringComparer.OrdinalIgnoreCase);
                });
        }
        catch
        {
            return Enumerable.Empty<string>();
        }
    }
}
