# WinLaunch

A Windows application launcher built with **WinUI 3, XAML, .NET 10, CommunityToolkit.Mvvm and dependency injection through Microsoft.Extensions.Hosting**.

## Build and run

Requires Windows 10 version 2004 or later, x64, and the .NET 10 SDK. NuGet restores the Windows SDK build tools.

```powershell
dotnet build WinLaunch.slnx
dotnet run --project src/WinLaunch -- --preview
```

Preview uses separate data and disables global activation, desktop watching and startup registration. Run without `--preview` to use your existing WinLaunch data. `--data-dir <directory>` selects an explicit data directory. `-hide` starts in the tray; `-add <files...>` adds shortcuts to a running instance.

## Repository

```text
src/
  WinLaunch/                 WinUI application
    Assets/                  Application icon and logo
    Bootstrap/               Dependency registration and lifetimes
    Configuration/           Launch options
    Converters/              XAML value converters
    Diagnostics/             File logging
    Interop/                 Win32 declarations
    Localization/            English and Russian UI text
    Services/                Windows integration, dialogs, shell and images
      Abstractions/          Contracts injected into ViewModels
    ViewModels/              Observable state, commands and edit drafts
    Views/                   XAML views with UI-only code behind
  WinLaunch.Core/            UI-independent data and persistence
    Configuration/           Settings and theme XML
    Imaging/                 Background image processing
    Models/                  LauncherItem and the legacy XML contract
    Persistence/             Item store, atomic writes and backups
tests/
  WinLaunch.Core.Tests/      Executable compatibility checks
  WinLaunch.UI.Smoke/        Real WinUI smoke checks, included only in Debug
docs/                       Architecture and migration notes
```

Settings have four sections: **General, Activation, Appearance and About**. Item sorting, desktop shortcut handling, import and clearing are in **General**.

## Verify

```powershell
dotnet run --project tests/WinLaunch.Core.Tests
pwsh -File tests/WinLaunch.UI.Smoke/Run.ps1
pwsh -File tests/WinLaunch.UI.Smoke/Run.ps1 -Publish
```

The UI check uses a temporary directory, writes a report, and exits. It verifies the DI graph, ViewModels with fake services, XAML bindings, settings and dialogs. `-Publish` runs the same checks from a fresh self-contained publish directory, including deployment of compiled XAML resources. Both test modes use Debug to include the smoke helpers. They never launch fixture applications or change your real WinLaunch data. Interactive scenarios are also covered by the VS Code preview launch configuration.

## Publish

```powershell
dotnet publish src/WinLaunch -c Release -r win-x64 --self-contained true -o artifacts/win-x64
```

Distribute the whole output directory. It includes both the .NET and Windows App SDK runtimes; no MSIX registration is needed.

## Portable mode

Copy the published files to `Portable` and create `Portable\Data` beside `WinLaunch.exe` before starting it. The launcher reads settings, items, themes and cached icons from this directory when it has no `.installed` marker. Close WinLaunch before moving the folder. Keep the whole folder together and update Windows shortcuts and autostart if its location changes. Projects and external applications still need to exist at their configured locations.

For development, `Open-Workspace.vbs` opens the workspace with a repository-local VS Code profile in `.local\VSCode` and a separate Codex home in `.codex-home`.

## Windows installer

```powershell
pwsh -File scripts/Build-Installer.ps1
# Build, back up existing data and application files, then install for this user:
pwsh -File scripts/Build-Installer.ps1 -Install
```

Requires PowerShell 7, the .NET 10 SDK and internet access for the first build. The script downloads a pinned [Inno Setup](https://jrsoftware.org/isinfo.php) compiler, verifies its SHA-256 and keeps it in portable mode under `artifacts/tools`. It publishes Release into a fresh staging directory and creates `artifacts/installer/WinLaunch-0.8.0-win-x64-Setup.exe` and its checksum.

The installer supports English and Russian and installs to `%LOCALAPPDATA%\Programs\WinLaunch` without administrator rights. It includes the .NET and Windows App SDK runtimes, adds a Start menu shortcut and a Windows Installed apps entry, and offers an optional desktop shortcut. Run a newer installer to update the same installation. Obsolete WPF 0.7.x libraries and translations are removed. An existing autostart setting is retained and points to the installed executable; a legacy Startup shortcut is migrated to that setting. Enable or disable autostart in WinLaunch settings.

Existing data in `%APPDATA%\WinLaunch` is reused, including legacy items, folders, settings and themes. Installation, updates and uninstallation preserve this data, as well as an existing portable `Data` directory. `-Install` requires WinLaunch to be closed and creates ZIP backups of the existing data and application directory under `artifacts/backups` before installation. Silent installation is also available with `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`; this direct invocation does not create the script's backups.

See [migration notes](docs/winui-migration.md) for persistence, activation and verification details.
