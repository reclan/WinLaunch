using Microsoft.UI.Xaml.Media;
using WinLaunch.ViewModels;

namespace WinLaunch.Services.Abstractions;

public interface ILauncherShell
{
    void Launch(LauncherItem item, bool elevated = false);
    void Open(string path);
}
