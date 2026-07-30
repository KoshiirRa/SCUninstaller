using System;
using System.Linq;
using SCUninstaller.Logging;

namespace SCUninstaller;

internal static class Program
{
    private static int Main(string[] args)
    {
        var silent = args.Any(arg => string.Equals(arg, "/s", StringComparison.OrdinalIgnoreCase));

        if (!ElevationHelper.TryElevate(args))
        {
            if (!ElevationHelper.IsRunningAsAdministrator())
            {
                Console.WriteLine("Administrator privileges are required. Unable to elevate.");
                return 1;
            }

            return 0;
        }

        using var logger = new UninstallLogger();
        var orchestrator = new UninstallOrchestrator(logger);

        try
        {
            var report = orchestrator.DiscoverAll();
            orchestrator.PrintReport(report);

            if (!report.HasItems)
            {
                orchestrator.PrintNothingFound();
                logger.LogInfo("No ScreenConnect client references found.");

                if (!silent)
                {
                    orchestrator.WaitForClose();
                }

                return 0;
            }

            var shouldRemove = silent || orchestrator.PromptForConfirmation();
            if (!shouldRemove)
            {
                logger.LogInfo("User chose not to remove ScreenConnect items.");
                if (!silent)
                {
                    orchestrator.WaitForClose();
                }

                return 0;
            }

            var result = orchestrator.ExecuteRemoval();
            orchestrator.PrintResult(result);

            if (!silent)
            {
                orchestrator.WaitForClose();
            }

            return result.Success ? 0 : 1;
        }
        catch (Exception ex)
        {
            logger.Write("ERROR", ex.ToString());
            Console.WriteLine($"An unexpected error occurred: {ex.Message}");

            if (!silent)
            {
                orchestrator.WaitForClose();
            }

            return 1;
        }
    }
}
