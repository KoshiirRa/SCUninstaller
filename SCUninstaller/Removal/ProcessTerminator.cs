using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using SCUninstaller.Discovery;
using SCUninstaller.Logging;
using SCUninstaller.Models;

namespace SCUninstaller.Removal;

internal static class ProcessTerminator
{
    private const int KillTimeoutMs = 5000;

    public static void TerminateAll(UninstallLogger logger, RemovalResult result)
    {
        foreach (var processInfo in ProcessDiscovery.FindAll())
        {
            Process? process = null;
            try
            {
                process = Process.GetProcessById(processInfo.Id);
                process.Kill();
                process.WaitForExit(KillTimeoutMs);
                logger.LogProcessTerminated(processInfo.Id, processInfo.Name);
            }
            catch (ArgumentException)
            {
                logger.LogInfo($"Process {processInfo.Name} (PID {processInfo.Id}) is no longer running.");
            }
            catch (Win32Exception ex)
            {
                var message = $"Failed to terminate process {processInfo.Name} (PID {processInfo.Id}): {ex.Message}";
                logger.LogProcessError(processInfo.Id, processInfo.Name, ex.Message);
                result.AddError(message);
            }
            catch (Exception ex)
            {
                var message = $"Failed to terminate process {processInfo.Name} (PID {processInfo.Id}): {ex.Message}";
                logger.LogProcessError(processInfo.Id, processInfo.Name, ex.Message);
                result.AddError(message);
            }
            finally
            {
                process?.Dispose();
            }
        }
    }
}
