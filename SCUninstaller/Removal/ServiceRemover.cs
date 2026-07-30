using System;
using System.Diagnostics;
using System.ServiceProcess;
using SCUninstaller.Discovery;
using SCUninstaller.Logging;
using SCUninstaller.Models;

namespace SCUninstaller.Removal;

internal static class ServiceRemover
{
    private const int StopTimeoutMs = 30000;

    public static void RemoveAll(UninstallLogger logger, RemovalResult result)
    {
        foreach (var service in ServiceDiscovery.FindAll())
        {
            try
            {
                StopService(service.Name);
                DeleteService(service.Name);
                logger.LogServiceDeleted(service.Name);
            }
            catch (Exception ex)
            {
                var message = $"Failed to delete service {service.Name}: {ex.Message}";
                logger.LogServiceError(service.Name, ex.Message);
                result.AddError(message);
            }
        }
    }

    private static void StopService(string serviceName)
    {
        try
        {
            using var controller = new ServiceController(serviceName);
            if (controller.Status != ServiceControllerStatus.Stopped &&
                controller.Status != ServiceControllerStatus.StopPending)
            {
                controller.Stop();
                controller.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromMilliseconds(StopTimeoutMs));
            }
        }
        catch (InvalidOperationException)
        {
            RunScCommand($"stop \"{serviceName}\"");
        }
    }

    private static void DeleteService(string serviceName)
    {
        RunScCommand($"delete \"{serviceName}\"");
    }

    private static void RunScCommand(string arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "sc.exe",
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var process = Process.Start(startInfo);
        if (process == null)
        {
            throw new InvalidOperationException("Failed to start sc.exe.");
        }

        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            var error = process.StandardError.ReadToEnd();
            var output = process.StandardOutput.ReadToEnd();
            var details = string.IsNullOrWhiteSpace(error) ? output : error;
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(details)
                ? $"sc.exe exited with code {process.ExitCode}."
                : details.Trim());
        }
    }
}
