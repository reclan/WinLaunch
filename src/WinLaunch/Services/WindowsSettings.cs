using Microsoft.Win32;

namespace WinLaunch.Services;

public sealed class WindowsSettings : IWindowsSettings
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public IReadOnlyList<string> Monitors => NativeMethods.Monitors().Select((x, i) => $"{i + 1}: {x.Monitor.Width} × {x.Monitor.Height} ({x.Device})").ToArray();
    public bool AutostartEnabled
    {
        get { using var key = Registry.CurrentUser.OpenSubKey(RunKey); return key?.GetValue("WinLaunch") != null; }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("WinLaunch", $"\"{Environment.ProcessPath}\" -hide");
            else key.DeleteValue("WinLaunch", false);
        }
    }
}
