using Microsoft.UI.Xaml.Media;
using WinLaunch.ViewModels;

namespace WinLaunch.Services.Abstractions;

public interface ILauncherWindow
{
    void Show();
    void Hide();
    void ApplySettings();
    void Quit();
}
