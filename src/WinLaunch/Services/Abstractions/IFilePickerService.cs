using Microsoft.UI.Xaml.Media;
using WinLaunch.ViewModels;

namespace WinLaunch.Services.Abstractions;

public interface IFilePickerService
{
    Task<IReadOnlyList<string>> PickFilesAsync();
    Task<string?> PickFileAsync(params string[] extensions);
    Task<string?> PickFolderAsync();
    Task<string?> SaveFileAsync(string name, string extension);
}
