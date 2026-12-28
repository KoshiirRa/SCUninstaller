using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SCUninstaller.Discovery;
using SCUninstaller.Logging;
using SCUninstaller.Models;

namespace SCUninstaller.Removal;

internal static class FileRemover
{
    public static void RemoveAll(UninstallLogger logger, RemovalResult result)
    {
        var items = FileDiscovery.FindAll(logger);
        var orderedItems = items
            .OrderByDescending(item => item.IsDirectory)
            .ThenByDescending(item => item.Path.Length)
            .ToList();

        foreach (var item in orderedItems)
        {
            try
            {
                if (RemoveWithRecovery(item, logger))
                {
                    logger.LogFileDeleted(item.Path);
                }
                else
                {
                    logger.Write("FILE", $"Scheduled for deletion at reboot: {item.Path}");
                    result.PendingReboot.Add(item.Path);
                }
            }
            catch (Exception ex)
            {
                var message = $"Failed to delete {item.Path}: {ex.Message}";
                logger.LogFileError(item.Path, ex.Message);
                result.AddError(message);
            }
        }
    }

    // Returns true when deleted now, false when scheduled for deletion at reboot.
    internal static bool RemoveWithRecovery(FileItemInfo item, UninstallLogger logger)
    {
        try
        {
            Delete(item);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
        {
            logger.LogInfo($"Cannot delete {item.Path} ({ex.Message}); taking ownership and retrying.");
        }

        AccessHelper.TakeOwnershipAndGrant(item.Path, item.IsDirectory, logger);

        try
        {
            Delete(item);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
        {
            logger.LogInfo($"Still cannot delete {item.Path} ({ex.Message}); it is probably in use.");
        }

        AccessHelper.ScheduleDeleteOnReboot(item.Path, item.IsDirectory);
        return false;
    }

    private static void Delete(FileItemInfo item)
    {
        if (item.IsDirectory)
        {
            DeleteDirectory(item.Path);
        }
        else
        {
            DeleteFile(item.Path);
        }
    }

    private static void DeleteFile(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        ClearAttributes(path);
        File.Delete(path);
    }

    private static void DeleteDirectory(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        ClearAttributes(path);
        Directory.Delete(path, recursive: true);
    }

    private static void ClearAttributes(string path)
    {
        if (File.Exists(path))
        {
            File.SetAttributes(path, FileAttributes.Normal);
            return;
        }

        if (!Directory.Exists(path))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        foreach (var directory in Directory.GetDirectories(path, "*", SearchOption.AllDirectories).Reverse())
        {
            File.SetAttributes(directory, FileAttributes.Normal);
        }

        File.SetAttributes(path, FileAttributes.Normal);
    }
}
