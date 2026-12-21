using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Data;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class EditItemViewModel : ObservableObject
{
    private readonly LauncherStore store;
    private readonly string originalApplication, originalIcon;
    private string name, application, arguments, keywords, notes, iconPath, error = "";
    private bool runAsAdmin, showMiniatures;
    public LocalizationService Text { get; }
    public bool IsFolder { get; }
    public bool IsApplication => !IsFolder;
    public string Name { get => name; set => SetProperty(ref name, value); }
    public string Application { get => application; set => SetProperty(ref application, value); }
    public string Arguments { get => arguments; set => SetProperty(ref arguments, value); }
    public string Keywords { get => keywords; set => SetProperty(ref keywords, value); }
    public string Notes { get => notes; set => SetProperty(ref notes, value); }
    public string IconPath { get => iconPath; set => SetProperty(ref iconPath, value); }
    public string Error { get => error; private set => SetProperty(ref error, value); }
    public bool RunAsAdmin { get => runAsAdmin; set => SetProperty(ref runAsAdmin, value); }
    public bool ShowMiniatures { get => showMiniatures; set => SetProperty(ref showMiniatures, value); }
    public IAsyncRelayCommand ChooseApplicationCommand { get; }
    public IAsyncRelayCommand ChooseIconCommand { get; }
    public IRelayCommand ResetIconCommand { get; }

    public EditItemViewModel(LauncherItem item, LauncherStore store, IFilePickerService files, LocalizationService text)
    {
        this.store = store; Text = text; IsFolder = item.IsFolder;
        name = item.Name; application = originalApplication = store.ResolveApplication(item); arguments = item.Arguments;
        keywords = item.Keywords; notes = item.Notes; iconPath = originalIcon = store.ResolveIcon(item) ?? "";
        runAsAdmin = item.RunAsAdmin; showMiniatures = item.ShowMiniatures;
        ChooseApplicationCommand = new AsyncRelayCommand(() => PickAsync(async () => { var value = await files.PickFileAsync("*"); if (value != null) Application = value; }));
        ChooseIconCommand = new AsyncRelayCommand(() => PickAsync(async () => { var value = await files.PickFileAsync(".png", ".jpg", ".jpeg", ".ico", ".bmp"); if (value != null) IconPath = value; }));
        ResetIconCommand = new RelayCommand(() => IconPath = "");
    }

    private async Task PickAsync(Func<Task> pick)
    { try { await pick(); Error = ""; } catch (Exception ex) { Error = ex.Message; } }
    public bool Validate()
    {
        var valid = !string.IsNullOrWhiteSpace(Name) && (IsFolder || !string.IsNullOrWhiteSpace(Application));
        Error = valid ? "" : Text.T("Enter a name and a target.", "Введите название и путь.");
        return valid;
    }

    public void ApplyTo(LauncherItem item)
    {
        string? newIcon = item.IconPath;
        if (IconPath != originalIcon)
        {
            newIcon = null;
            if (!string.IsNullOrWhiteSpace(IconPath))
            {
                var directory = Path.Combine(store.DirectoryPath, "IconCache"); Directory.CreateDirectory(directory);
                newIcon = Guid.NewGuid() + Path.GetExtension(IconPath); File.Copy(IconPath, Path.Combine(directory, newIcon));
            }
        }
        item.IconPath = newIcon;
        if (Application != originalApplication) item.Application = Application.Trim();
        item.Name = Name.Trim(); item.Arguments = Arguments; item.Keywords = Keywords; item.Notes = Notes;
        item.RunAsAdmin = RunAsAdmin; item.ShowMiniatures = ShowMiniatures;
    }
}
