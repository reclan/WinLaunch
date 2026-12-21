using Microsoft.UI.Xaml.Media;
using WinLaunch.ViewModels;

namespace WinLaunch.Services.Abstractions;

public interface ILauncherDialogs
{
    bool IsOpen { get; }
    Task<bool> ConfirmAsync(string title, string message, string confirm);
    Task<string?> PromptAsync(string title, string label, string initialValue);
    Task<EditItemViewModel?> EditAsync(LauncherItem item);
    Task<LinkViewModel?> AddLinkAsync();
    Task<LauncherItem?> ChooseFolderAsync(LauncherItem item, IReadOnlyList<LauncherItem> folders);
    Task ShowSettingsAsync();
    Task ShowErrorAsync(Exception exception);
}
