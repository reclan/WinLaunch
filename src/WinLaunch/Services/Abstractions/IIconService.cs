using Microsoft.UI.Xaml.Media;
using WinLaunch.ViewModels;

namespace WinLaunch.Services.Abstractions;

public interface IIconService
{
    Task<ImageSource?> LoadAsync(LauncherItem item);
    void Clear();
}
