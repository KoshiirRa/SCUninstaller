using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using SCUninstaller.Discovery;
using SCUninstaller.Logging;
using SCUninstaller.Models;

namespace SCUninstaller.Removal;

internal static class ClientUninstaller
{
    private const int UninstallTimeoutMs = 120000;

    // MSI exit codes that indicate a successful or already-complete uninstall.
    private static readonly HashSet<int> SuccessfulMsiExitCodes = new()
    {
        0,     // ERROR_SUCCESS
        1605,  // ERROR_UNKNOWN_PRODUCT - product not installed / already removed
        1614,  // ERROR_PRODUCT_UNINSTALLED
        3010,  // ERROR_SUCCESS_REBOOT_REQUIRED
        1641   // ERROR_SUCCESS_REBOOT_INITIATED
    };

    // The old MSI cannot be uninstalled normally (cached package missing/corrupt, no source).
    // Not an error: the forced cleanup in step 3 removes the leftovers directly.
    private static readonly HashSet<int> ForcedCleanupMsiExitCodes = new()
    {
        1612,  // ERROR_INSTALL_SOURCE_ABSENT
        1619,  // ERROR_INSTALL_PACKAGE_OPEN_FAILED
        1620,  // ERROR_INSTALL_PACKAGE_INVALID
        1706,  // ERROR_NO_VALID_SOURCE
        1714   // ERROR_UNINSTALL_FAILURE: older version cannot be removed
    };

    public static void UninstallAll(UninstallLogger logger, RemovalResult result)
    {
        var processedCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var client in ClientDiscovery.FindAll())
        {
            var uninstallCommand = !string.IsNullOrWhiteSpace(client.QuietUninstallString)
                ? client.QuietUninstallString
                : client.UninstallString;

            if (string.IsNullOrWhiteSpace(uninstallCommand))
            {
                var message = $"No uninstall command found for client {client.DisplayName}.";
                logger.LogClientError(client.DisplayName, message);
                result.AddError(message);
                continue;
            }

            if (!processedCommands.Add(uninstallCommand.Trim()))
            {
                logger.LogInfo($"Skipping duplicate uninstall entry for {client.DisplayName}.");
                continue;
            }

            try
            {
                var command = BuildStartInfo(uninstallCommand);
                using var process = Process.Start(command.StartInfo);
                if (process == null)
                {
                    throw new InvalidOperationException("Process failed to start.");
                }

                if (!process.WaitForExit(UninstallTimeoutMs))
                {
                    try
                    {
                        process.Kill();
                    }
                    catch
                    {
                        // Best effort cleanup.
                    }

                    throw new TimeoutException("Uninstall timed out after 120 seconds.");
                }

                if (command.IsMsi && ForcedCleanupMsiExitCodes.Contains(process.ExitCode))
                {
                    logger.LogInfo(
                        $"Client {client.DisplayName} uninstall returned {process.ExitCode}; " +
                        "falling back to forced cleanup.");
                    continue;
                }

                if (!IsSuccessfulUninstallExitCode(process.ExitCode, command.IsMsi))
                {
                    throw new InvalidOperationException($"Uninstall exited with code {process.ExitCode}.");
                }

                if (process.ExitCode == 1605)
                {
                    logger.LogInfo(
                        $"Client {client.DisplayName} uninstall returned 1605 (product already removed).");
                }

                logger.LogClientUninstalled(client.DisplayName);
            }
            catch (Exception ex)
            {
                var message = $"Failed to uninstall client {client.DisplayName}: {ex.Message}";
                logger.LogClientError(client.DisplayName, ex.Message);
                result.AddError(message);
            }
        }
    }

    private static bool IsSuccessfulUninstallExitCode(int exitCode, bool isMsi)
    {
        if (exitCode == 0)
        {
            return true;
        }

        return isMsi && SuccessfulMsiExitCodes.Contains(exitCode);
    }

    private sealed class UninstallCommand
    {
        public ProcessStartInfo StartInfo { get; set; } = null!;
        public bool IsMsi { get; set; }
    }

    private static UninstallCommand BuildStartInfo(string uninstallCommand)
    {
        uninstallCommand = uninstallCommand.Trim();

        if (uninstallCommand.StartsWith("MsiExec", StringComparison.OrdinalIgnoreCase) ||
            uninstallCommand.StartsWith("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            var spaceIndex = uninstallCommand.IndexOf(' ');
            var arguments = spaceIndex >= 0 ? uninstallCommand.Substring(spaceIndex + 1).Trim() : string.Empty;

            if (arguments.IndexOf("/I", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                arguments = Regex.Replace(arguments, "/I", "/X", RegexOptions.IgnoreCase);
            }

            if (arguments.IndexOf("/qn", StringComparison.OrdinalIgnoreCase) < 0 &&
                arguments.IndexOf("/quiet", StringComparison.OrdinalIgnoreCase) < 0)
            {
                arguments += " /qn /norestart";
            }

            return new UninstallCommand
            {
                IsMsi = true,
                StartInfo = new ProcessStartInfo
                {
                    FileName = "msiexec.exe",
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
        }

        if (uninstallCommand.StartsWith("\"", StringComparison.Ordinal))
        {
            var closingQuote = uninstallCommand.IndexOf('"', 1);
            if (closingQuote > 0)
            {
                var fileName = uninstallCommand.Substring(1, closingQuote - 1);
                var arguments = uninstallCommand.Substring(closingQuote + 1).Trim();
                return new UninstallCommand
                {
                    IsMsi = IsMsiExecutable(fileName) || ContainsMsiUninstallArguments(arguments),
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        Arguments = arguments,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
            }
        }

        var commandSpaceIndex = uninstallCommand.IndexOf(' ');
        if (commandSpaceIndex > 0)
        {
            var fileName = uninstallCommand.Substring(0, commandSpaceIndex);
            var arguments = uninstallCommand.Substring(commandSpaceIndex + 1);
            return new UninstallCommand
            {
                IsMsi = IsMsiExecutable(fileName) || ContainsMsiUninstallArguments(arguments),
                StartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
        }

        return new UninstallCommand
        {
            IsMsi = IsMsiExecutable(uninstallCommand),
            StartInfo = new ProcessStartInfo
            {
                FileName = uninstallCommand,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
    }

    private static bool IsMsiExecutable(string fileName)
    {
        return fileName.EndsWith("msiexec.exe", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsMsiUninstallArguments(string arguments)
    {
        return arguments.IndexOf("/x", StringComparison.OrdinalIgnoreCase) >= 0 ||
               arguments.IndexOf("/uninstall", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
