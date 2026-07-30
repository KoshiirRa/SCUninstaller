using System;
using System.IO;

namespace SCUninstaller.Logging;

internal sealed class UninstallLogger : IDisposable
{
    private readonly object _lock = new();
    private readonly StreamWriter _writer;
    private bool _disposed;

    public static string LogFilePath => Path.Combine(Path.GetTempPath(), Constants.LogFileName);

    public UninstallLogger()
    {
        if (File.Exists(LogFilePath))
        {
            File.Delete(LogFilePath);
        }

        _writer = new StreamWriter(LogFilePath, append: false) { AutoFlush = true };
        Write("INFO", "SCUninstaller started.");
    }

    public void Write(string category, string message)
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{category}] {message}";
            _writer.WriteLine(line);
        }
    }

    public void LogProcessTerminated(int processId, string processName)
    {
        Write("PROCESS", $"Terminated process {processName} (PID {processId})");
    }

    public void LogProcessError(int processId, string processName, string error)
    {
        Write("ERROR", $"Failed to terminate process {processName} (PID {processId}): {error}");
    }

    public void LogFileDeleted(string path)
    {
        Write("FILE", $"Deleted {path}");
    }

    public void LogFileError(string path, string error)
    {
        Write("ERROR", $"Failed to delete file/folder {path}: {error}");
    }

    public void LogRegistryDeleted(string keyPath)
    {
        Write("REGISTRY", $"Deleted registry key {keyPath}");
    }

    public void LogRegistryError(string keyPath, string error)
    {
        Write("ERROR", $"Failed to delete registry key {keyPath}: {error}");
    }

    public void LogClientUninstalled(string displayName)
    {
        Write("CLIENT", $"Uninstalled client {displayName}");
    }

    public void LogClientError(string displayName, string error)
    {
        Write("ERROR", $"Failed to uninstall client {displayName}: {error}");
    }

    public void LogServiceDeleted(string serviceName)
    {
        Write("SERVICE", $"Deleted service {serviceName}");
    }

    public void LogServiceError(string serviceName, string error)
    {
        Write("ERROR", $"Failed to delete service {serviceName}: {error}");
    }

    public void LogInfo(string message)
    {
        Write("INFO", message);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Write("INFO", "SCUninstaller finished.");
        _writer.Dispose();
        _disposed = true;
    }
}
