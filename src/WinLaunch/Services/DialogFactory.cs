using WinLaunch.ViewModels;

namespace WinLaunch.Services;

// Transient views with runtime input are composed here. Services and shared state
// come from the container; no view resolves dependencies from a service locator.
public sealed class DialogFactory(Func<SettingsViewModel> settings, LauncherStore store, IFilePickerService files, LocalizationService text, WindowContext context)
{
    public SettingsDialog Settings() => new(settings(), context);
    public EditItemDialog Edit(LauncherItem item) => new(new EditItemViewModel(item, store, files, text));
    public LinkDialog Link() => new(new LinkViewModel(text));
    public InputDialog Input(string title, string label, string initial) => new(new InputViewModel(title, label, initial, text));
    public FolderChoiceDialog Folder(IReadOnlyList<LauncherItem> folders)
    {
        var choices = new[] { new LauncherItem { Name = text["Main screen"], Application = "__root__" } }.Concat(folders).Select(x => new FolderOption(x)).ToArray();
        return new FolderChoiceDialog(new FolderChoiceViewModel(text, choices));
    }
    public MessageDialog Message(string title, string message, string confirm) => new(new MessageViewModel(title, message, confirm, text["Cancel"]));
}
