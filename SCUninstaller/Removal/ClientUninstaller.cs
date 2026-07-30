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

    public static void UninstallAll(UninstallLogger logger, RemovalResult result)
    {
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

            try
            {
                var startInfo = BuildStartInfo(uninstallCommand);
                using var process = Process.Start(startInfo);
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

                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException($"Uninstall exited with code {process.ExitCode}.");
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

    private static ProcessStartInfo BuildStartInfo(string uninstallCommand)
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

            return new ProcessStartInfo
            {
                FileName = "msiexec.exe",
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true
            };
        }

        if (uninstallCommand.StartsWith("\"", StringComparison.Ordinal))
        {
            var closingQuote = uninstallCommand.IndexOf('"', 1);
            if (closingQuote > 0)
            {
                var fileName = uninstallCommand.Substring(1, closingQuote - 1);
                var arguments = uninstallCommand.Substring(closingQuote + 1).Trim();
                return new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
            }
        }

        var commandSpaceIndex = uninstallCommand.IndexOf(' ');
        if (commandSpaceIndex > 0)
        {
            return new ProcessStartInfo
            {
                FileName = uninstallCommand.Substring(0, commandSpaceIndex),
                Arguments = uninstallCommand.Substring(commandSpaceIndex + 1),
                UseShellExecute = false,
                CreateNoWindow = true
            };
        }

        return new ProcessStartInfo
        {
            FileName = uninstallCommand,
            UseShellExecute = false,
            CreateNoWindow = true
        };
    }
}
