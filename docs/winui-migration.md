# WinUI migration

The application now uses Microsoft.UI.Xaml controls and AppWindow. WPF, Xceed, the old Springboard renderer, WPF resource dictionaries and the bundled keyboard-hook DLL are no longer application dependencies. Windows hooks are managed by the Windows integration service and released at shutdown.

WinUI is the direct Windows UI platform. MAUI uses WinUI on Windows and would add another UI abstraction to this Windows-only launcher. See Microsoft's [Windows development overview](https://learn.microsoft.com/en-us/windows/apps/get-started/) and [unpackaged deployment documentation](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/unpackage-winui-app).

## Structure

Application projects live in `src` and checks in `tests`, following the [common .NET repository convention](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/test-asp-net-core-mvc-apps). Namespaces follow folders. The UI smoke file is a Debug-only linked partial class so it can inspect the actual view; it is excluded from Release.

`WinLaunch.Core` has no dependency on Windows or on a UI framework. It owns item hierarchy, search, ordering, legacy XML compatibility, backup archives and atomic persistence. The WinUI project separates XAML views, ViewModels and services.

## MVVM and dependency injection

All view layout, menus and item templates are in XAML. `LauncherViewModel` owns search, navigation and item commands; `SettingsViewModel` owns an isolated settings draft and save/backup commands; the item and dialog ViewModels expose observable state. They use `ObservableObject`, `RelayCommand` and `AsyncRelayCommand` from CommunityToolkit.Mvvm.

`Bootstrap/ServiceRegistration.cs` is the composition root. Microsoft.Extensions.Hosting owns singleton services, the launcher ViewModel and main window. Settings ViewModels are transient, so each dialog gets a fresh draft. Constructor injection supplies dialog, file picker, shell, icon, window and Windows settings contracts. DialogFactory creates transient parameterized dialogs; views do not resolve services or access a global data store. The container validates dependencies and scopes during startup. Host shutdown disposes hooks, watchers, speech recognition and the tray icon.

Code behind handles window lifetime, monitor/DPI placement, input-to-command forwarding, visual sizing, drag/drop forwarding and Composition effects. Domain mutations and user commands belong to ViewModels and the core store. See the Toolkit's [dependency injection guide](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/ioc).

## Existing data

- Normal mode reads `%APPDATA%\WinLaunch`, or `Data` next to the executable when portable mode is enabled.
- Preview mode uses `PreviewData` next to the executable. An explicit `--data-dir` overrides either location.
- `Items.xml`, `Settings.xml`, `CurrentTheme/theme.xml`, `LinkCache` and `IconCache` retain their existing meanings.
- The CLR model is named `LauncherItem`; XML still uses `ICItem` and `ArrayOfICItem`. Folder contents, positions, notes, keywords, arguments, elevation and custom icons round-trip.
- Unknown settings are preserved. Corrupt existing XML produces an error instead of being replaced with empty data.
- Writes use a temporary file and atomic replacement with `.bak`; item history retains 20 snapshots in `ICBackup`.
- `.WLbackup` remains a ZIP archive containing the data directory. Restore validates in a staging directory before replacing current data and retains the old directory as a recovery copy.
- Old theme bitmap slices were WPF-specific. WinUI draws native folders and controls, retaining icon-label colors, shadows, background dimming, image blur and custom backgrounds.

## Behavior

The launcher supports search across nested folders, pages, file and URL launch, elevation, arguments, drag reordering, drag into folders, free grid positions, editing, custom icons, Start menu import, desktop shortcut watching, backups and portable data. Move commands also support nested folders and page changes. Touch/hold mode requires holding an item before dragging.

Activation supports a configurable global shortcut, hot corners and delay, middle-click, double-tapped modifiers, the Windows key and voice commands. Voice activation requires an installed English Windows speech recognizer. Windows-key chords continue through to the system. In desktop mode, the launcher remains at the bottom of the window order and global activators are disabled.

Settings are edited as a draft and applied with Save. Data operations such as import, backup and clear run immediately. Clear and restore require explicit confirmation in the UI. Item options are part of General rather than a separate navigation page.

The original updater targeted the old WPF distribution and is not carried into this build. Release distribution currently uses the published output directory. Existing updater settings remain readable but do not run the old updater.

## Verification

The core checks exercise real legacy-shaped XML, nested moves and cycle rejection, unknown settings, shortcut caching, atomic backups, portable copying, `.WLbackup` restoration, invalid imports and archive traversal, and image blur.

The Debug UI smoke path validates the DI graph, runs ViewModel command tests using fake services, renders the real XAML window, checks grid dimensions and two-way search bindings, navigates folders through commands, verifies General contains item settings, tests the monitor toggle and both native ColorPicker bindings, saves a draft, validates the link dialog, and hides/reveals the window. It checks that WPF/Xceed assemblies are not referenced. `tests/WinLaunch.UI.Smoke/Run.ps1` creates an isolated fixture and runs this path.

Global activation and voice behavior require interactive validation with the appropriate Windows devices and recognizers. Preview and automated smoke runs deliberately leave global input and microphone capture disabled.
