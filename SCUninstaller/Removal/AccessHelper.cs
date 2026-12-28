using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using SCUninstaller.Logging;

namespace SCUninstaller.Removal;

// Recovery for leftovers that cannot be deleted normally: files with locked-down ACLs
// (take ownership, reset and grant Administrators) and files that are in use
// (schedule deletion for the next reboot).
internal static class AccessHelper
{
    private const int ProcessTimeoutMs = 120000;
    private const int MoveFileDelayUntilReboot = 0x4;

    // Well-known SID for BUILTIN\Administrators, so this works on any Windows language.
    private const string AdministratorsSid = "*S-1-5-32-544";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileEx(string existingFileName, string? newFileName, int flags);

    public static void TakeOwnershipAndGrant(string path, bool isDirectory, UninstallLogger logger)
    {
        // Never recurse through junctions or symlinks: ACL changes could land outside the target.
        if (IsReparsePoint(path))
        {
            logger.LogInfo($"Skipping ownership change on reparse point {path}.");
            return;
        }

        // Tools are called by full path: PATH is not reliable on damaged or locked-down machines.
        var takeown = isDirectory
            ? $"/F \"{path}\" /A /R /D Y"
            : $"/F \"{path}\" /A";
        Run("takeown.exe", takeown, logger);

        // Reset removes explicit deny entries; the grant guarantees Administrators full control.
        Run("icacls.exe", $"\"{path}\" /reset /T /C /Q", logger);
        var grant = isDirectory ? "(OI)(CI)F" : "F";
        Run("icacls.exe", $"\"{path}\" /grant {AdministratorsSid}:{grant} /T /C /Q", logger);
    }

    public static void ScheduleDeleteOnReboot(string path, bool isDirectory)
    {
        if (!isDirectory)
        {
            Schedule(path);
            return;
        }

        // Windows processes pending deletes in order, so children must come before their parents.
        var files = Directory.GetFiles(path, "*", SearchOption.AllDirectories);
        var directories = Directory.GetDirectories(path, "*", SearchOption.AllDirectories)
            .OrderByDescending(directory => directory.Length);

        foreach (var file in files)
        {
            Schedule(file);
        }

        foreach (var directory in directories)
        {
            Schedule(directory);
        }

        Schedule(path);
    }

    private static void Schedule(string path)
    {
        if (!MoveFileEx(path, null, MoveFileDelayUntilReboot))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Could not schedule {path} for deletion at reboot");
        }
    }

    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return false;
        }
    }

    private static void Run(string tool, string arguments, UninstallLogger logger)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, tool),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = Process.Start(startInfo);
            if (process == null)
            {
                logger.LogInfo($"Could not start {tool}.");
                return;
            }

            // Drain output asynchronously so large recursive runs cannot fill the pipe and hang.
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, _) => { };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            if (!process.WaitForExit(ProcessTimeoutMs))
            {
                try { process.Kill(); } catch { /* best effort */ }
                logger.LogInfo($"{tool} timed out.");
                return;
            }

            logger.LogInfo($"{tool} {arguments} exited with code {process.ExitCode}.");
        }
        catch (Exception ex)
        {
            // Not fatal: the delete that follows decides whether this worked.
            logger.LogInfo($"{tool} failed: {ex.Message}");
        }
    }
}
