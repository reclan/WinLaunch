using Microsoft.UI.Xaml.Media;
using WinLaunch.ViewModels;

namespace WinLaunch.Services.Abstractions;

public interface IWindowsSettings
{
    IReadOnlyList<string> Monitors { get; }
    bool AutostartEnabled { get; set; }
}
