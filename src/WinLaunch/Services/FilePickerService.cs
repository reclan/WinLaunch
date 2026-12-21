using Windows.Storage.Pickers;

namespace WinLaunch.Services;

public sealed class FilePickerService(WindowContext context) : IFilePickerService
{
    private FileOpenPicker OpenPicker(params string[] extensions)
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, context.Handle);
        foreach (var extension in extensions) picker.FileTypeFilter.Add(extension);
        return picker;
    }

    private async Task<T> WhileOpen<T>(Func<Task<T>> action)
    {
        var previous = context.IsDialogOpen;
        context.IsDialogOpen = true;
        try { return await action(); }
        finally { context.IsDialogOpen = previous; }
    }

    public Task<IReadOnlyList<string>> PickFilesAsync() => WhileOpen<IReadOnlyList<string>>(async () =>
        (await OpenPicker("*").PickMultipleFilesAsync()).Select(x => x.Path).ToArray());

    public Task<string?> PickFileAsync(params string[] extensions) => WhileOpen(async () =>
        (await OpenPicker(extensions).PickSingleFileAsync())?.Path);

    public Task<string?> PickFolderAsync() => WhileOpen(async () =>
    {
        var picker = new FolderPicker(); picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, context.Handle);
        return (await picker.PickSingleFolderAsync())?.Path;
    });

    public Task<string?> SaveFileAsync(string name, string extension) => WhileOpen(async () =>
    {
        var picker = new FileSavePicker { SuggestedFileName = name };
        picker.FileTypeChoices.Add(extension.TrimStart('.'), new List<string> { extension });
        WinRT.Interop.InitializeWithWindow.Initialize(picker, context.Handle);
        return (await picker.PickSaveFileAsync())?.Path;
    });
}
