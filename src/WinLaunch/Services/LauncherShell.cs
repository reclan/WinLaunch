using System.Diagnostics;

namespace WinLaunch.Services;

public sealed class LauncherShell(LauncherStore store) : ILauncherShell
{
    public void Launch(LauncherItem item, bool elevated = false)
    {
        var path = store.ResolveApplication(item);
        var info = new ProcessStartInfo(path) { UseShellExecute = true, Arguments = item.Arguments };
        if (item.RunAsAdmin || elevated) info.Verb = "runas";
        if (Path.IsPathRooted(path)) info.WorkingDirectory = Path.GetDirectoryName(path) ?? "";
        Process.Start(info);
    }
    public void Open(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
