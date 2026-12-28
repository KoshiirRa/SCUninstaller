# ScreenConnect Uninstaller

A .NET Framework console application that discovers and removes ScreenConnect client installations, processes, services, registry keys, and related files from a Windows machine.

## Supported operating systems

- Windows 7 SP1
- Windows 10
- Windows 11
- Supported Windows Server releases (2008 R2 and later)

## Target frameworks

This project multi-targets:

| Framework | Purpose |
|-----------|---------|
| **.NET Framework 4.8** | Primary build; pre-installed on Windows 10/11 |
| **.NET Framework 4.6.2** | Fallback for Windows 7 SP1 systems without .NET 4.8 |

The executable is built as **x86** so it runs on both 32-bit and 64-bit Windows via WoW64.

## Requirements

- Windows operating system
- .NET Framework 4.6.2 or later (4.8 recommended)
- Administrator privileges (the app auto-elevates via UAC when needed)

## Usage

### Interactive mode

```cmd
SCUninstaller.exe
```

The app will:

1. Delete any existing log file and create a fresh one
2. Scan for ScreenConnect processes, services, clients, registry keys, and files
3. Display counts for each category
4. Prompt `Delete all ScreenConnect items? (y/n):`
5. If confirmed, remove all discovered items in order
6. Report success or errors, then wait for a key press

### Silent mode

```cmd
SCUninstaller.exe /s
```

Silent mode automatically confirms removal, performs no prompts, and exits when finished.

**Exit codes:**

| Code | Meaning |
|------|---------|
| `0` | Success (or user declined removal in interactive mode) |
| `1` | One or more errors occurred during removal |

## Removal workflow

When confirmed (or in silent mode), removal runs in this order:

1. Kill running ScreenConnect processes (`ScreenConnect.ClientService.exe`, `ScreenConnect.WindowsClient.exe`, `ScreenConnect.WindowsBackstageShell.exe`)
2. Uninstall registered ScreenConnect clients via their uninstall strings
3. Re-scan and remove remaining services, registry keys, and files

## What gets removed

### Processes

- `ScreenConnect.ClientService.exe`
- `ScreenConnect.WindowsClient.exe`
- `ScreenConnect.WindowsBackstageShell.exe`

### Services and clients

Items whose names start with `ScreenConnect Client` (including thumbprint suffix).

### Registry keys

| Type | Location |
|------|----------|
| Service keys | `HKLM\SYSTEM\CurrentControlSet\Services\ScreenConnect Client (...)` |
| Product keys | `HKLM\SOFTWARE\Classes\Installer\Products\{guid}` where `ProductName` starts with `ScreenConnect Client` |
| Uninstall keys | `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{guid}` and WOW6432Node equivalent where `DisplayName` starts with `ScreenConnect Client` |

### Files and folders

| Type | Location |
|------|----------|
| Program folders | `C:\Program Files (x86)\ScreenConnect Client (...)` |
| ClickOnce app folders | Only app folders under `C:\Users\{User}\AppData\Local\Apps\2.0\<r1>\<r2>\` that contain `ScreenConnect.*` files, plus the same-named manifests (`...\Manifests\`) and data folders (`Apps\2.0\Data\...`). Other ClickOnce apps are left alone. |
| User config folders | `C:\Users\{User}\AppData\Local\ScreenConnect Client (...)` |
| System config folders | `C:\Windows\SysWOW64\config\systemprofile\AppData\Local\ScreenConnect Client (...)` |
| System temp folders | `C:\Windows\SystemTemp\ScreenConnect\` |
| Download files | `C:\Users\{User}\Downloads\` files containing `ScreenConnect` in the filename |

### Windows Installer records (forced cleanup)

For each ScreenConnect Client product found, the tool also removes the Windows Installer bookkeeping that causes MSI error 1714 (*"The older version of ScreenConnect Client (...) cannot be removed"*): the `UserData\S-1-5-18\Products\<packed GUID>` key, `Classes\Installer\Features\<packed GUID>`, the product's value under `Classes\Installer\UpgradeCodes\*` and `UserData\S-1-5-18\Components\*`, and the cached `.msi` in `%WINDIR%\Installer`. MSI uninstall exit codes 1612, 1619, 1620, 1706 and 1714 fall through to this cleanup instead of being reported as errors. Per-user installs (other `UserData` SIDs) are not handled.

### Locked and in-use files

If a file or folder cannot be deleted (access denied), the tool takes ownership (`takeown /A /R`), resets the ACL and grants BUILTIN\Administrators full control (`icacls`, by SID, called by full path so a broken `PATH` doesn't matter), then retries. Anything still locked, such as a DLL loaded by a running process, is scheduled for deletion at the next reboot and listed under "Reboot required". Reparse points (junctions/symlinks) are never recursed into for ACL changes.

## Logging

All actions are logged to:

```
%TEMP%\SCUninstaller.log
```

The log file is deleted and recreated fresh on each run. Log entries include timestamps and categories:

- `PROCESS` — terminated processes
- `FILE` — deleted files/folders
- `REGISTRY` — deleted registry keys
- `CLIENT` — uninstalled clients
- `SERVICE` — deleted services
- `ERROR` — failures
- `INFO` — general information

## Building

Requires the .NET SDK with .NET Framework targeting packs installed (typically on Windows with Visual Studio):

```cmd
dotnet build SCUninstaller.sln -c Release
```

Build outputs:

- `SCUninstaller/bin/Release/net48/SCUninstaller.exe`
- `SCUninstaller/bin/Release/net462/SCUninstaller.exe`

## UAC elevation

If not running as Administrator, the app re-launches itself with a UAC prompt and passes a `/elevated` marker to prevent infinite re-launch loops.

## Safety

The uninstaller only targets items matching the ScreenConnect patterns described above. It does not perform broad system cleanup outside those specific paths and name prefixes.

## Manual testing checklist

Run on a Windows VM with ScreenConnect installed:

1. Run interactively and verify discovery counts
2. Choose `n` and confirm nothing is removed
3. Run again, choose `y`, and verify full cleanup
4. Run with `/s` and verify no prompts and correct exit code
5. Run without admin and verify UAC elevation
6. Verify `%TEMP%\SCUninstaller.log` is recreated fresh each run
