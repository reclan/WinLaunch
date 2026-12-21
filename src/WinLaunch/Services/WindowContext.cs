using Microsoft.UI.Xaml;

namespace WinLaunch.Services;

public sealed class WindowContext : ILauncherWindow
{
    private MainWindow? window;
    public bool IsDialogOpen { get; set; }
    public MainWindow Window => window ?? throw new InvalidOperationException("The application window is not attached yet.");
    public nint Handle => WinRT.Interop.WindowNative.GetWindowHandle(Window);
    public XamlRoot XamlRoot => Window.Content.XamlRoot;
    public event EventHandler? ExitRequested;
    public void Attach(MainWindow mainWindow) => window = mainWindow;
    public void Show() => Window.ShowLauncher();
    public void Hide() => Window.HideLauncher();
    public void ApplySettings() => Window.ApplySettings();
    public void Quit() => ExitRequested?.Invoke(this, EventArgs.Empty);
}
