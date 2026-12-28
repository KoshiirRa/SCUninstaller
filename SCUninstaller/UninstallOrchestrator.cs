using System;
using SCUninstaller.Discovery;
using SCUninstaller.Logging;
using SCUninstaller.Models;
using SCUninstaller.Removal;

namespace SCUninstaller;

internal sealed class UninstallOrchestrator
{
    private readonly UninstallLogger _logger;

    public UninstallOrchestrator(UninstallLogger logger)
    {
        _logger = logger;
    }

    public DiscoveryReport DiscoverAll()
    {
        var report = new DiscoveryReport();

        report.Processes.AddRange(ProcessDiscovery.FindAll());
        report.Services.AddRange(ServiceDiscovery.FindAll());
        report.Clients.AddRange(ClientDiscovery.FindAll());
        report.RegistryKeys.AddRange(RegistryDiscovery.FindAll());
        report.FileItems.AddRange(FileDiscovery.FindAll(_logger));
        report.InstallerRecords.AddRange(InstallerRecordDiscovery.FindAll());

        _logger.LogInfo(
            $"Discovery complete: {report.ProcessCount} processes, {report.ServiceCount} services, " +
            $"{report.ClientCount} clients, {report.RegistryKeyCount} registry keys, {report.FileItemCount} files, " +
            $"{report.InstallerRecordCount} installer records.");

        return report;
    }

    public void PrintReport(DiscoveryReport report)
    {
        Console.WriteLine();
        Console.WriteLine("ScreenConnect Client References Found");
        Console.WriteLine("=======================================");
        Console.WriteLine($"Processes:     {report.ProcessCount}");
        Console.WriteLine($"Services:      {report.ServiceCount}");
        Console.WriteLine($"Clients:       {report.ClientCount}");
        Console.WriteLine($"Registry keys: {report.RegistryKeyCount}");
        Console.WriteLine($"Files:         {report.FileItemCount}");
        Console.WriteLine($"Installer recs: {report.InstallerRecordCount}");
        Console.WriteLine();
    }

    public void PrintNothingFound()
    {
        Console.WriteLine("No ScreenConnect client references were found on this computer.");
    }

    public bool PromptForConfirmation()
    {
        while (true)
        {
            Console.Write("Delete all ScreenConnect items? (y/n): ");
            var response = Console.ReadLine()?.Trim();

            if (string.Equals(response, "y", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(response, "n", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            Console.WriteLine("Please enter y or n.");
        }
    }

    public RemovalResult ExecuteRemoval()
    {
        var result = new RemovalResult();

        _logger.LogInfo("Step 1: Terminating ScreenConnect processes.");
        ProcessTerminator.TerminateAll(_logger, result);

        _logger.LogInfo("Step 2: Uninstalling ScreenConnect clients.");
        ClientUninstaller.UninstallAll(_logger, result);

        _logger.LogInfo("Step 3: Removing remaining services, installer records, registry keys, and files.");
        ServiceRemover.RemoveAll(_logger, result);
        // Must run before RegistryRemover: it finds product ids via the Uninstall/Products keys.
        InstallerRecordRemover.RemoveAll(_logger, result);
        RegistryRemover.RemoveAll(_logger, result);
        FileRemover.RemoveAll(_logger, result);

        return result;
    }

    public void PrintResult(RemovalResult result)
    {
        Console.WriteLine();

        if (result.Success)
        {
            Console.WriteLine("ScreenConnect uninstall completed successfully.");
            PrintPendingReboot(result);
            return;
        }

        Console.WriteLine("ScreenConnect uninstall completed with errors:");
        foreach (var error in result.Errors)
        {
            Console.WriteLine($"  - {error}");
        }

        PrintPendingReboot(result);
    }

    private static void PrintPendingReboot(RemovalResult result)
    {
        if (result.PendingReboot.Count == 0)
        {
            return;
        }

        Console.WriteLine();
        Console.WriteLine($"Reboot required: {result.PendingReboot.Count} item(s) were in use and will be deleted at next restart:");
        foreach (var path in result.PendingReboot)
        {
            Console.WriteLine($"  - {path}");
        }
    }

    public void WaitForClose()
    {
        Console.WriteLine();
        Console.Write("Press any key to close...");
        Console.ReadKey(intercept: true);
        Console.WriteLine();
    }
}
