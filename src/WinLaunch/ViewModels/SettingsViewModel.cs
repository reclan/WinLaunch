using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Data;
using WinLaunch.Configuration;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly LauncherStore store;
    private readonly IFilePickerService files;
    private readonly IWindowsSettings windowsSettings;
    private readonly ILauncherWindow window;
    private readonly LauncherViewModel launcher;
    private readonly ILogger<SettingsViewModel> logger;
    private XmlSettings settings, theme;
    private bool autostart, portable, confirmClear, confirmRestore;
    private string status = "";
    public LocalizationService Text { get; }
    public bool CanChangeSystemSettings { get; }
    public IReadOnlyList<string> Monitors { get; }
    public string[] Languages { get; } = ["English", "Русский"];
    public string[] MouseOptions => [Text["Disabled"], Text["Single click"], Text["Double click"]];
    public string DataDirectory => store.DirectoryPath;
    public string Version => "0.8.0 · WinUI 3 · .NET 10";
    public bool Saved { get; private set; }
    public string Status { get => status; private set => SetProperty(ref status, value); }
    public bool Autostart { get => autostart; set => SetProperty(ref autostart, value); }
    public bool Portable { get => portable; set => SetProperty(ref portable, value); }
    public bool ConfirmClear { get => confirmClear; set { if (SetProperty(ref confirmClear, value)) ClearCommand.NotifyCanExecuteChanged(); } }
    public bool ConfirmRestore { get => confirmRestore; set { if (SetProperty(ref confirmRestore, value)) RestoreCommand.NotifyCanExecuteChanged(); } }
    public bool SelectMonitor => !OpenOnActiveDesktop;
    public IRelayCommand SaveCommand { get; }
    public IRelayCommand ClearCommand { get; }
    public IAsyncRelayCommand BackupCommand { get; }
    public IAsyncRelayCommand RestoreCommand { get; }
    public IAsyncRelayCommand ChooseBackgroundCommand { get; }
    public IAsyncRelayCommand ImportCommand => launcher.ImportCommand;
    public IRelayCommand WebsiteCommand { get; }
    public IRelayCommand OpenDataCommand { get; }
    public IRelayCommand ExitCommand { get; }

    public SettingsViewModel(LauncherStore store, IFilePickerService files, IWindowsSettings windowsSettings,
        ILauncherWindow window, ILauncherShell shell, LauncherViewModel launcher, LocalizationService text,
        AppOptions options, ILogger<SettingsViewModel> logger)
    {
        this.store = store; this.files = files; this.windowsSettings = windowsSettings; this.window = window;
        this.launcher = launcher; this.logger = logger; Text = text;
        settings = store.Settings.Clone(); theme = store.Theme.Clone();
        Monitors = windowsSettings.Monitors;
        autostart = windowsSettings.AutostartEnabled;
        portable = store.DirectoryPath.Equals(Path.Combine(AppContext.BaseDirectory, "Data"), StringComparison.OrdinalIgnoreCase);
        CanChangeSystemSettings = !options.PreviewMode && !options.SmokeMode;
        SaveCommand = new RelayCommand(Save);
        ClearCommand = new RelayCommand(() =>
        {
            store.Items.Clear(); launcher.ResetNavigation(); launcher.SaveAndRefresh(); ConfirmClear = false;
            Status = Text.T("Items cleared. A backup was saved in ICBackup.", "Список очищен. Резервная копия сохранена в ICBackup.");
        }, () => ConfirmClear);
        BackupCommand = new AsyncRelayCommand(() => RunAsync(BackupAsync));
        RestoreCommand = new AsyncRelayCommand(() => RunAsync(RestoreAsync), () => ConfirmRestore);
        ChooseBackgroundCommand = new AsyncRelayCommand(() => RunAsync(async () =>
        {
            var path = await files.PickFileAsync(".png", ".jpg", ".jpeg", ".bmp");
            if (path != null) { theme.Set("WinUIBackgroundPath", path); UseCustomBackground = true; Status = path; }
        }));
        WebsiteCommand = new RelayCommand(() => shell.Open("https://winlaunch.org"));
        OpenDataCommand = new RelayCommand(() => shell.Open(store.DirectoryPath));
        ExitCommand = new RelayCommand(window.Quit);
    }

    private async Task RunAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { logger.LogError(ex, "Settings operation failed"); Status = ex.Message; }
    }

    private async Task BackupAsync()
    {
        var path = await files.SaveFileAsync("WinLaunch-" + DateTime.Now.ToString("yyyy-MM-dd"), ".WLbackup");
        if (path == null) return;
        store.ExportBackup(path);
        Status = Text.T("Backup saved, including settings and icons.", "Резервная копия сохранена вместе с настройками и иконками.");
    }

    private async Task RestoreAsync()
    {
        var path = await files.PickFileAsync(".WLbackup", ".xml");
        if (path == null) return;
        if (Path.GetExtension(path).Equals(".xml", StringComparison.OrdinalIgnoreCase)) store.ImportItems(path);
        else store.RestoreBackup(path);
        settings = store.Settings.Clone(); theme = store.Theme.Clone();
        ConfirmRestore = false; Text.Refresh(); launcher.ResetNavigation(); window.ApplySettings();
        OnPropertyChanged(string.Empty);
        Status = Text.T("Backup restored. The previous data has been kept as a recovery copy.", "Копия восстановлена. Прежние данные сохранены для восстановления.");
    }

    private void Save()
    {
        Saved = false;
        if (HotKeyEnabled && WindowsIntegration.KeyCode(HotKeyExtend) == 0)
        { Status = Text.T("Choose a valid keyboard shortcut key.", "Укажите допустимую клавишу сочетания."); return; }
        var previousSettings = store.Settings; var previousTheme = store.Theme;
        try
        {
            var previousCapacity = store.Capacity; var previousFolderCapacity = store.FolderCapacity;
            store.Settings = settings; store.Theme = theme;
            var portablePath = Path.Combine(AppContext.BaseDirectory, "Data");
            var wasPortable = store.DirectoryPath.Equals(portablePath, StringComparison.OrdinalIgnoreCase);
            if (Portable != wasPortable && CanChangeSystemSettings)
            {
                store.ChangeDirectory(Portable ? portablePath : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinLaunch"));
                var marker = Path.Combine(portablePath, ".installed");
                if (Portable) { if (File.Exists(marker)) File.Delete(marker); }
                else { Directory.CreateDirectory(portablePath); File.WriteAllText(marker, "Data is stored in AppData\\Roaming\\WinLaunch."); }
            }
            if (CanChangeSystemSettings && Autostart != windowsSettings.AutostartEnabled) windowsSettings.AutostartEnabled = Autostart;
            if (store.Capacity != previousCapacity) { store.Items.Sort(PositionComparer); store.Reindex(store.Items); }
            if (store.FolderCapacity != previousFolderCapacity)
                foreach (var folder in store.AllItems().Where(x => x.IsFolder)) { folder.Items.Sort(PositionComparer); store.Reindex(folder.Items); }
            store.SaveSettings(); launcher.SaveAndRefresh(); Text.Refresh(); window.ApplySettings(); Saved = true;
        }
        catch (Exception ex)
        {
            store.Settings = previousSettings; store.Theme = previousTheme;
            logger.LogError(ex, "Could not save settings"); Status = ex.Message;
        }
    }

    private static int PositionComparer(LauncherItem a, LauncherItem b) => a.Page != b.Page ? a.Page.CompareTo(b.Page) : a.GridIndex.CompareTo(b.GridIndex);
    private void SetValue(XmlSettings target, string key, object value, [System.Runtime.CompilerServices.CallerMemberName] string property = "")
    { target.Set(key, value); OnPropertyChanged(property); if (key == "OpenOnActiveDesktop") OnPropertyChanged(nameof(SelectMonitor)); }
    private Windows.UI.Color GetColor(string key, uint fallback) => LauncherItemViewModel.ToColor(theme.Color(key, fallback));
    private void SetColor(string key, Windows.UI.Color value)
    { theme.SetColor(key, (uint)(value.A << 24 | value.R << 16 | value.G << 8 | value.B)); OnPropertyChanged(key); }
}
