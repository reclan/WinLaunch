using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.UI.Xaml.Media;
using WinLaunch.Configuration;
using WinLaunch.ViewModels;

namespace WinLaunch.UI.Smoke;

internal static class ViewModelChecks
{
    internal static async Task<IReadOnlyList<string>> RunAsync(string directory)
    {
        var store = new LauncherStore(Path.Combine(directory, "viewmodel-fixture"));
        store.Settings.Set("Columns", 2); store.Settings.Set("Rows", 1);
        var editor = store.AddPath("editor.exe")!; editor.Keywords = "code";
        store.AddPath("browser.exe"); store.AddPath("terminal.exe");
        var folder = new LauncherItem { Name = "Tools", IsFolder = true }; store.PlaceAtEnd(folder, store.Items);
        folder.Items.Add(new LauncherItem { Name = "Child", Application = "child.exe" });
        var files = new FakeFiles(); var shell = new FakeShell(); var windows = new FakeWindows();
        var dialogs = new FakeDialogs(); var icons = new FakeIcons(); var window = new FakeWindow();
        var text = new LocalizationService(store);
        var model = new LauncherViewModel(store, dialogs, files, shell, icons, window, text);
        model.Refresh();
        if (!model.NextPageCommand.CanExecute(null) || model.Items.Count != 2) throw new Exception("Pagination command state is invalid.");
        var collectionChanges = 0;
        model.Items.CollectionChanged += (_, _) => collectionChanges++;
        var firstPageItem = model.Items[0];
        model.ChangePage(-1); model.ChangePage(0);
        if (collectionChanges != 0 || !ReferenceEquals(firstPageItem, model.Items[0])) throw new Exception("Scrolling past the first page rebuilt the tiles.");
        model.ChangePage(1);
        var lastPageItem = model.Items[0];
        collectionChanges = 0;
        model.ChangePage(1);
        if (collectionChanges != 0 || !ReferenceEquals(lastPageItem, model.Items[0])) throw new Exception("Scrolling past the last page rebuilt the tiles.");
        model.SearchText = "code";
        if (model.Items.Single().Model != editor || model.CanReorder) throw new Exception("Search state was not derived from the model.");
        model.SearchText = ""; model.NextPageCommand.Execute(null);
        await model.Items.Single(x => x.Model == folder).OpenCommand.ExecuteAsync(null);
        if (!model.CanGoBack || model.Items.Single().Name != "Child") throw new Exception("Folder commands failed without a view.");
        model.BackCommand.Execute(null);
        await model.OpenAsync(editor);
        if (shell.Launched != editor || window.HideCalls != 1) throw new Exception("Launch command did not use injected shell/window services.");
        dialogs.Confirm = false; await model.RemoveAsync(editor);
        if (!store.Items.Contains(editor)) throw new Exception("Canceling removal changed the model.");
        dialogs.Confirm = true; await model.RemoveAsync(editor);
        if (store.Items.Contains(editor)) throw new Exception("Confirmed removal was not saved.");
        var options = new AppOptions(store.DirectoryPath, true, true, []);
        var settings = new SettingsViewModel(store, files, windows, window, shell, model, text, options, NullLogger<SettingsViewModel>.Instance);
        settings.Columns = 4;
        if (store.Settings.Int("Columns", 0) != 2) throw new Exception("Editing a draft mutated persisted settings.");
        settings.SaveCommand.Execute(null);
        if (!settings.Saved || new LauncherStore(store.DirectoryPath).Settings.Int("Columns", 0) != 4 || window.ApplyCalls != 1) throw new Exception("Settings save command failed with injected services.");
        return ["ViewModels tested without views using fake shell, dialogs, files and window services", "ViewModel command state, cancel behavior and settings persistence", "Scrolling past page boundaries preserves the existing tiles"];
    }

    private sealed class FakeShell : ILauncherShell
    {
        public LauncherItem? Launched;
        public void Launch(LauncherItem item, bool elevated = false) => Launched = item;
        public void Open(string path) { }
    }
    private sealed class FakeWindow : ILauncherWindow
    {
        public int HideCalls, ApplyCalls;
        public void Show() { }
        public void Hide() => HideCalls++;
        public void ApplySettings() => ApplyCalls++;
        public void Quit() { }
    }
    private sealed class FakeWindows : IWindowsSettings
    {
        public IReadOnlyList<string> Monitors => ["Test monitor"];
        public bool AutostartEnabled { get; set; }
    }
    private sealed class FakeFiles : IFilePickerService
    {
        public Task<IReadOnlyList<string>> PickFilesAsync() => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<string?> PickFileAsync(params string[] extensions) => Task.FromResult<string?>(null);
        public Task<string?> PickFolderAsync() => Task.FromResult<string?>(null);
        public Task<string?> SaveFileAsync(string name, string extension) => Task.FromResult<string?>(null);
    }
    private sealed class FakeIcons : IIconService
    {
        public Task<ImageSource?> LoadAsync(LauncherItem item) => Task.FromResult<ImageSource?>(null);
        public void Clear() { }
    }
    private sealed class FakeDialogs : ILauncherDialogs
    {
        public bool Confirm;
        public bool IsOpen => false;
        public Task<bool> ConfirmAsync(string title, string message, string confirm) => Task.FromResult(Confirm);
        public Task<string?> PromptAsync(string title, string label, string initialValue) => Task.FromResult<string?>(null);
        public Task<EditItemViewModel?> EditAsync(LauncherItem item) => Task.FromResult<EditItemViewModel?>(null);
        public Task<LinkViewModel?> AddLinkAsync() => Task.FromResult<LinkViewModel?>(null);
        public Task<LauncherItem?> ChooseFolderAsync(LauncherItem item, IReadOnlyList<LauncherItem> folders) => Task.FromResult<LauncherItem?>(null);
        public Task ShowSettingsAsync() => Task.CompletedTask;
        public Task ShowErrorAsync(Exception exception) => Task.FromException(exception);
    }
}
