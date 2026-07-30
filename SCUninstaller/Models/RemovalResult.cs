using System.Collections.Generic;

namespace SCUninstaller.Models;

internal sealed class RemovalResult
{
    public List<string> Errors { get; } = new();

    public bool Success => Errors.Count == 0;

    public void AddError(string message)
    {
        Errors.Add(message);
    }
}
