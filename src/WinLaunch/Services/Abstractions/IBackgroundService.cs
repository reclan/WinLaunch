using Microsoft.UI.Xaml.Media;
using WinLaunch.ViewModels;

namespace WinLaunch.Services.Abstractions;

public interface IBackgroundService
{
    Task<ImageSource> LoadAsync(string path, double strength, CancellationToken cancellationToken = default);
}
