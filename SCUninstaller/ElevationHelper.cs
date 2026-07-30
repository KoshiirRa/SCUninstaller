using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;

namespace SCUninstaller;

internal static class ElevationHelper
{
    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static bool TryElevate(string[] args)
    {
        if (IsRunningAsAdministrator())
        {
            return true;
        }

        if (args.Any(arg => string.Equals(arg, Constants.ElevatedArg, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        try
        {
            var exePath = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exePath))
            {
                return false;
            }

            var elevatedArgs = args
                .Concat(new[] { Constants.ElevatedArg })
                .Select(arg => arg.Contains(' ') ? $"\"{arg}\"" : arg);

            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = string.Join(" ", elevatedArgs),
                UseShellExecute = true,
                Verb = "runas"
            };

            Process.Start(startInfo);
            return false;
        }
        catch
        {
            return false;
        }
    }
}
