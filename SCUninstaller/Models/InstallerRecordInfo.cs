namespace SCUninstaller.Models;

internal enum InstallerRecordKind
{
    UserDataProductKey,
    FeatureKey,
    UpgradeCodeValue,
    ComponentValue,
    CachedMsi
}

internal sealed class InstallerRecordInfo
{
    public InstallerRecordKind Kind { get; set; }

    // Registry records: key path relative to HKLM (64-bit view). CachedMsi: full file path.
    public string Path { get; set; } = string.Empty;

    // Value records only: the value name to delete from the key.
    public string? ValueName { get; set; }

    public string Describe() =>
        ValueName == null ? Path : $@"{Path} [value {ValueName}]";
}
