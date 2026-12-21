using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Data;
using System.Collections.ObjectModel;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class LauncherViewModel : ObservableObject
{
    private readonly LauncherStore store;
    private readonly ILauncherDialogs dialogs;
    private readonly IFilePickerService files;
    private readonly ILauncherShell shell;
    private readonly IIconService icons;
    private readonly ILauncherWindow window;
    private readonly Stack<LauncherItem> folders = new();
    private string searchText = "", status = "";
    private int page;
    public LocalizationService Text { get; }
    public ObservableCollection<LauncherItemViewModel> Items { get; } = [];
    public List<LauncherItem> CurrentItems => folders.Count == 0 ? store.Items : folders.Peek().Items;
    public bool CanGoBack => folders.Count > 0;
    public string Location => CanGoBack ? folders.Peek().Name : "WinLaunch";
    public string PageLabel => $"{page + 1} / {PageCount}";
    public int PageCount { get; private set; } = 1;
    public int Capacity => CanGoBack ? store.FolderCapacity : store.Capacity;
    public int Columns => Math.Clamp(store.Settings.Int(CanGoBack ? "FolderColumns" : "Columns", 8), 2, 16);
    public int Rows => Math.Clamp(store.Settings.Int(CanGoBack ? "FolderRows" : "Rows", 5), 1, 12);
    public double IconSize => Math.Clamp(store.Settings.Number("IconSize", 1.4) * 58, 36, 128);
    public bool IsEmpty => !Items.Any(x => x.Model != null) && string.IsNullOrWhiteSpace(searchText);
    public bool ShowSearch => store.Settings.Bool("SearchBarVisible", true);
    public bool ShowAdd => store.Settings.Bool("ExtensionIconVisible", true);
    public bool ShowPages => store.Settings.Bool("PageIndicatorsVisible", true);
    public bool CanDrag => string.IsNullOrWhiteSpace(searchText);
    public bool CanReorder => CanDrag && !store.Settings.Bool("FreeItemPlacement") && !store.Settings.Bool("SortItemsAlphabetically");
    public string SearchText { get => searchText; set { if (SetProperty(ref searchText, value)) { page = 0; Refresh(); } } }
    public string Status { get => status; set => SetProperty(ref status, value); }

    public IRelayCommand BackCommand { get; }
    public IRelayCommand PreviousPageCommand { get; }
    public IRelayCommand NextPageCommand { get; }
    public IRelayCommand HideCommand { get; }
    public IAsyncRelayCommand SettingsCommand { get; }
    public IAsyncRelayCommand AddFilesCommand { get; }
    public IAsyncRelayCommand AddDirectoryCommand { get; }
    public IAsyncRelayCommand AddLinkCommand { get; }
    public IAsyncRelayCommand NewFolderCommand { get; }
    public IAsyncRelayCommand ImportCommand { get; }
    public IRelayCommand SortCommand { get; }
    public IAsyncRelayCommand<LauncherItemViewModel> OpenCommand { get; }

    public LauncherViewModel(LauncherStore store, ILauncherDialogs dialogs, IFilePickerService files, ILauncherShell shell,
        IIconService icons, ILauncherWindow window, LocalizationService text)
    {
        this.store = store; this.dialogs = dialogs; this.files = files; this.shell = shell; this.icons = icons; this.window = window; Text = text;
        BackCommand = new RelayCommand(Back, () => CanGoBack);
        PreviousPageCommand = new RelayCommand(() => ChangePage(-1), () => page > 0);
        NextPageCommand = new RelayCommand(() => ChangePage(1), () => page + 1 < PageCount);
        HideCommand = new RelayCommand(window.Hide);
        SettingsCommand = new AsyncRelayCommand(() => SafeAsync(dialogs.ShowSettingsAsync));
        AddFilesCommand = new AsyncRelayCommand(() => SafeAsync(async () => AddPaths(await files.PickFilesAsync())));
        AddDirectoryCommand = new AsyncRelayCommand(() => SafeAsync(async () => { var path = await files.PickFolderAsync(); if (path != null) AddPaths([path]); }));
        AddLinkCommand = new AsyncRelayCommand(() => SafeAsync(AddLinkAsync));
        NewFolderCommand = new AsyncRelayCommand(() => SafeAsync(() => NewFolderAsync()));
        ImportCommand = new AsyncRelayCommand(() => SafeAsync(ImportStartMenuAsync));
        SortCommand = new RelayCommand(() => { store.Sort(); SaveAndRefresh(); });
        OpenCommand = new AsyncRelayCommand<LauncherItemViewModel>(item => SafeAsync(() => OpenAsync(item?.Model)));
    }

    public void Refresh()
    {
        var filtering = !string.IsNullOrWhiteSpace(searchText);
        var all = filtering ? store.Search(searchText).ToList() : CurrentItems.OrderBy(x => x.Page).ThenBy(x => x.GridIndex).ToList();
        PageCount = filtering ? Math.Max(1, (int)Math.Ceiling((double)all.Count / Capacity)) : all.Count == 0 ? 1 : Math.Max(1, all.Max(x => x.Page) + 1);
        page = Math.Clamp(page, 0, PageCount - 1);
        var shown = filtering ? all.Skip(page * Capacity).Take(Capacity).ToList() : all.Where(x => x.Page == page).ToList();
        Items.Clear();
        if (store.Settings.Bool("FreeItemPlacement") && !filtering)
        {
            for (var slot = 0; slot < Capacity; slot++) Items.Add(CreateItem(shown.FirstOrDefault(x => x.GridIndex == slot), slot));
            foreach (var item in shown.Where(x => x.GridIndex >= Capacity)) Items.Add(CreateItem(item, item.GridIndex));
        }
        else foreach (var item in shown) Items.Add(CreateItem(item, item.GridIndex));
        BackCommand.NotifyCanExecuteChanged(); PreviousPageCommand.NotifyCanExecuteChanged(); NextPageCommand.NotifyCanExecuteChanged();
        foreach (var name in new[] { nameof(CanGoBack), nameof(Location), nameof(PageLabel), nameof(IsEmpty), nameof(CanDrag), nameof(CanReorder), nameof(ShowSearch), nameof(ShowAdd), nameof(ShowPages), nameof(Columns), nameof(Rows), nameof(IconSize) }) OnPropertyChanged(name);
        if (filtering) Status = Text.T($"{all.Count} results", $"Найдено: {all.Count}");
    }

    private LauncherItemViewModel CreateItem(LauncherItem? model, int slot) => new(model, slot, this, store, icons, Text);
    public void ResetNavigation() { folders.Clear(); page = 0; searchText = ""; OnPropertyChanged(nameof(SearchText)); Refresh(); }
    public void Back() { if (CanGoBack) folders.Pop(); page = 0; searchText = ""; OnPropertyChanged(nameof(SearchText)); Refresh(); }
    public void ChangePage(int delta)
    {
        var nextPage = Math.Clamp(page + delta, 0, PageCount - 1);
        if (nextPage == page) return;
        page = nextPage;
        Refresh();
    }

    public async Task OpenAsync(LauncherItem? item, bool elevated = false)
    {
        if (item == null) return;
        if (item.IsFolder) { folders.Push(item); page = 0; searchText = ""; OnPropertyChanged(nameof(SearchText)); Refresh(); return; }
        shell.Launch(item, elevated);
        if (!store.Settings.Bool("DeskMode")) window.Hide();
        await Task.CompletedTask;
    }

    public void SaveAndRefresh()
    {
        if (store.Settings.Bool("SortItemsAlphabetically") || store.Settings.Bool("SortFolderContentsOnly")) store.Sort();
        store.SaveItems(); Refresh();
    }

    public void AddPaths(IEnumerable<string> paths)
    {
        var changed = false;
        foreach (var path in paths) changed |= store.AddPath(path, CurrentItems) != null;
        if (changed) SaveAndRefresh();
    }

    public async Task SafeAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { Status = ex.Message; await dialogs.ShowErrorAsync(ex); }
    }

    private async Task AddLinkAsync()
    {
        var input = await dialogs.AddLinkAsync();
        if (input == null) return;
        var item = store.AddPath(input.Address, CurrentItems);
        if (item != null && !string.IsNullOrWhiteSpace(input.Name)) item.Name = input.Name.Trim();
        SaveAndRefresh();
    }

    public async Task NewFolderAsync(LauncherItem? moveItem = null)
    {
        var name = await dialogs.PromptAsync(Text["New folder"], Text["Name"], Text["New folder"]);
        if (string.IsNullOrWhiteSpace(name)) return;
        var folder = new LauncherItem { Name = name.Trim(), IsFolder = true, Application = "Folder" };
        store.PlaceAtEnd(folder, CurrentItems);
        if (moveItem != null) store.Move(moveItem, folder.Items);
        SaveAndRefresh();
    }

    public async Task EditAsync(LauncherItem item)
    {
        var edit = await dialogs.EditAsync(item);
        if (edit == null) return;
        edit.ApplyTo(item); icons.Clear(); SaveAndRefresh();
    }

    public async Task RemoveAsync(LauncherItem item)
    {
        if (!await dialogs.ConfirmAsync(Text.T("Remove item?", "Удалить элемент?"), Text.T($"Remove “{item.Name}” from WinLaunch?", $"Удалить «{item.Name}» из WinLaunch?"), Text["Remove"])) return;
        var parent = store.ParentOf(item);
        if (parent == null) return;
        parent.Sort(PositionComparer); parent.Remove(item);
        if (!store.Settings.Bool("FreeItemPlacement")) store.Reindex(parent);
        SaveAndRefresh();
    }

    public async Task MoveAsync(LauncherItem item)
    {
        var target = await dialogs.ChooseFolderAsync(item, store.AllItems().Where(x => x.IsFolder && x != item).ToArray());
        if (target == null) return;
        store.Move(item, target.Application == "__root__" ? store.Items : target.Items); SaveAndRefresh();
    }

    public void MovePage(LauncherItem item, int delta)
    {
        var targetPage = Math.Max(0, item.Page + delta);
        var occupied = CurrentItems.Where(x => x != item).Select(x => x.Page * Capacity + x.GridIndex).ToHashSet();
        var slot = targetPage * Capacity;
        while (occupied.Contains(slot)) slot++;
        item.Page = slot / Capacity; item.GridIndex = slot % Capacity; SaveAndRefresh();
    }

    public void DropOn(LauncherItem source, LauncherItemViewModel target)
    {
        if (target.Model?.IsFolder == true && target.Model != source) store.Move(source, target.Model.Items);
        else if (target.Model == null)
        {
            store.ParentOf(source)?.Remove(source); source.Page = page; source.GridIndex = target.Slot; CurrentItems.Add(source);
        }
        else return;
        SaveAndRefresh();
    }

    public void MoveToParent(LauncherItem source)
    {
        if (!CanGoBack) return;
        store.Move(source, folders.Count <= 1 ? store.Items : folders.Skip(1).First().Items); SaveAndRefresh();
    }

    public void CompleteReorder()
    {
        if (!CanReorder) return;
        var models = Items.Select(x => x.Model).OfType<LauncherItem>().ToArray();
        for (var i = 0; i < models.Length; i++) { models[i].Page = page; models[i].GridIndex = i; }
        CurrentItems.Sort(PositionComparer); SaveAndRefresh();
    }

    private static int PositionComparer(LauncherItem a, LauncherItem b) => a.Page != b.Page ? a.Page.CompareTo(b.Page) : a.GridIndex.CompareTo(b.GridIndex);

    private async Task ImportStartMenuAsync()
    {
        var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), Environment.GetFolderPath(Environment.SpecialFolder.Programs) }.Distinct().ToArray();
        var paths = await Task.Run(() => roots.Where(Directory.Exists).SelectMany(root => Directory.EnumerateFiles(root, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })).Where(path => Path.GetExtension(path).ToLowerInvariant() is ".lnk" or ".url").ToArray());
        var before = store.AllItems().Count();
        foreach (var path in paths) store.AddPath(path);
        SaveAndRefresh(); var count = store.AllItems().Count() - before;
        Status = Text.T($"Added {count} apps", $"Добавлено приложений: {count}");
    }
}
