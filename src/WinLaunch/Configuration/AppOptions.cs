namespace WinLaunch.Configuration;

public sealed record AppOptions(string DataDirectory, bool PreviewMode, bool SmokeMode, string[] Arguments)
{
    public static AppOptions Parse(string[] arguments)
    {
        var preview = arguments.Contains("--preview") || arguments.Contains("-preview");
        var pathIndex = Array.IndexOf(arguments, "--data-dir");
        if (pathIndex >= 0 && pathIndex + 1 >= arguments.Length) throw new ArgumentException("--data-dir requires a directory.");
        var portable = Path.Combine(AppContext.BaseDirectory, "Data");
        var directory = pathIndex >= 0 ? arguments[pathIndex + 1]
            : preview ? Path.Combine(AppContext.BaseDirectory, "PreviewData")
            : Directory.Exists(portable) && !File.Exists(Path.Combine(portable, ".installed")) ? portable
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinLaunch");
        return new AppOptions(Path.GetFullPath(directory), preview, arguments.Contains("--smoke-test"), arguments);
    }
}
