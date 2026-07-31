namespace SCUninstaller;

internal static class Constants
{
    public const string ClientPrefix = "ScreenConnect Client";
    public const string ProcessClientService = "ScreenConnect.ClientService";
    public const string ProcessWindowsClient = "ScreenConnect.WindowsClient";
    public const string ProcessWindowsBackstageShell = "ScreenConnect.WindowsBackstageShell";

    public static readonly string[] ProcessNames =
    {
        ProcessClientService,
        ProcessWindowsClient,
        ProcessWindowsBackstageShell
    };
    public const string LogFileName = "SCUninstaller.log";
    public const string ElevatedArg = "/elevated";

    public static readonly string[] SkippedUserProfiles =
    {
        "Default",
        "Default User",
        "Public",
        "All Users"
    };
}
