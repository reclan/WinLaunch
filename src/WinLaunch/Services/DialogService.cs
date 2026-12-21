using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Controls;
using WinLaunch.ViewModels;

namespace WinLaunch.Services;

public sealed class DialogService(WindowContext context, DialogFactory factory, LocalizationService text, ILogger<DialogService> logger) : ILauncherDialogs
{
    public bool IsOpen => context.IsDialogOpen;
    private async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        if (IsOpen) return ContentDialogResult.None;
        context.IsDialogOpen = true;
        dialog.XamlRoot = context.XamlRoot;
        try { return await dialog.ShowAsync(); }
        finally { context.IsDialogOpen = false; }
    }
    public async Task<bool> ConfirmAsync(string title, string message, string confirm) => await ShowAsync(factory.Message(title, message, confirm)) == ContentDialogResult.Primary;
    public async Task<string?> PromptAsync(string title, string label, string initialValue)
    { var dialog = factory.Input(title, label, initialValue); return await ShowAsync(dialog) == ContentDialogResult.Primary ? dialog.ViewModel.Value : null; }
    public async Task<EditItemViewModel?> EditAsync(LauncherItem item)
    { var dialog = factory.Edit(item); return await ShowAsync(dialog) == ContentDialogResult.Primary ? dialog.ViewModel : null; }
    public async Task<LinkViewModel?> AddLinkAsync()
    { var dialog = factory.Link(); return await ShowAsync(dialog) == ContentDialogResult.Primary ? dialog.ViewModel : null; }
    public async Task<LauncherItem?> ChooseFolderAsync(LauncherItem item, IReadOnlyList<LauncherItem> folders)
    { var dialog = factory.Folder(folders); return await ShowAsync(dialog) == ContentDialogResult.Primary ? dialog.ViewModel.Selected?.Model : null; }
    public async Task ShowSettingsAsync() => await ShowAsync(factory.Settings());
    public async Task ShowErrorAsync(Exception exception)
    {
        logger.LogError(exception, "Application operation failed");
        if (IsOpen) return;
        var dialog = factory.Message(text["Could not complete the operation"], exception.Message, "");
        dialog.CloseButtonText = text["Close"];
        await ShowAsync(dialog);
    }
}
