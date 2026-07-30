using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SCUninstaller.Models;

namespace SCUninstaller.Discovery;

internal static class ProcessDiscovery
{
    public static List<ProcessInfo> FindAll()
    {
        var results = new List<ProcessInfo>();
        var seen = new HashSet<int>();

        foreach (var processName in new[] { Constants.ProcessClientService, Constants.ProcessWindowsClient })
        {
            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(processName);
            }
            catch
            {
                continue;
            }

            foreach (var process in processes)
            {
                using (process)
                {
                    if (seen.Add(process.Id))
                    {
                        results.Add(new ProcessInfo
                        {
                            Id = process.Id,
                            Name = process.ProcessName
                        });
                    }
                }
            }
        }

        return results;
    }
}
