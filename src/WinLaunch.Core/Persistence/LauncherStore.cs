using System.IO.Compression;
using System.Xml;
using System.Xml.Serialization;
using WinLaunch.Core.Configuration;
using WinLaunch.Core.Models;

namespace WinLaunch.Core.Persistence;

public sealed class LauncherStore
{
    private static readonly XmlSerializer serializer = new(typeof(List<LauncherItem>), new XmlRootAttribute("ArrayOfICItem"));
    public string DirectoryPath { get; private set; }
    public string ItemsPath => Path.Combine(DirectoryPath, "Items.xml");
    public string SettingsPath => Path.Combine(DirectoryPath, "Settings.xml");
    public string ThemeDirectory => Path.Combine(DirectoryPath, "CurrentTheme");
    public string ThemePath => Path.Combine(ThemeDirectory, "theme.xml");
    public List<LauncherItem> Items { get; private set; } = [];
    public XmlSettings Settings { get; set; }
    public XmlSettings Theme { get; set; }
    public int Capacity => Math.Clamp(Settings.Int("Columns", 8), 2, 16) * Math.Clamp(Settings.Int("Rows", 5), 1, 12);
    public int FolderCapacity => Math.Clamp(Settings.Int("FolderColumns", 8), 2, 16) * Math.Clamp(Settings.Int("FolderRows", 5), 1, 12);

    public LauncherStore(string directory)
    {
        DirectoryPath = Path.GetFullPath(directory);
        Directory.CreateDirectory(DirectoryPath);
        Settings = new XmlSettings("Settings", SettingsPath);
        Theme = new XmlSettings("Theme", ThemePath);
        // Invalid existing data is reported, never silently replaced by an empty list.
        if (File.Exists(ItemsPath)) Items = ReadItems(ItemsPath);
    }

    public static List<LauncherItem> ReadItems(string path)
    {
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        return (List<LauncherItem>?)serializer.Deserialize(reader) ?? [];
    }

    public void SaveItems()
    {
        if (File.Exists(ItemsPath))
        {
            var backups = Path.Combine(DirectoryPath, "ICBackup");
            Directory.CreateDirectory(backups);
            File.Copy(ItemsPath, Path.Combine(backups, $"Items.{DateTime.UtcNow.Ticks}.xml"));
            foreach (var old in new DirectoryInfo(backups).GetFiles("Items.*.xml").OrderByDescending(x => x.Name).Skip(20)) old.Delete();
        }
        AtomicFile.Write(ItemsPath, stream => serializer.Serialize(stream, Items));
    }

    public void SaveSettings()
    {
        Settings.Save(SettingsPath);
        Theme.Save(ThemePath);
    }

    public void ImportItems(string path)
    {
        var imported = ReadItems(path);
        var previous = Items;
        Items = imported;
        try { SaveItems(); } catch { Items = previous; throw; }
    }

    public void ExportItems(string path) => AtomicFile.Write(path, stream => serializer.Serialize(stream, Items));

    public void ExportBackup(string path)
    {
        path = Path.GetFullPath(path);
        if (path.StartsWith(DirectoryPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Save the backup outside the data directory.");
        SaveSettings();
        SaveItems();
        AtomicFile.Write(path, stream =>
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Create, true);
            foreach (var file in Directory.EnumerateFiles(DirectoryPath, "*", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(file) is "WinLaunch.log" or "smoke-result.json" or ".installed") continue;
                archive.CreateEntryFromFile(file, Path.GetRelativePath(DirectoryPath, file).Replace('\\', '/'));
            }
        });
    }

    public string RestoreBackup(string path)
    {
        var staging = DirectoryPath + ".restore-" + Guid.NewGuid().ToString("N");
        var recovery = DirectoryPath + ".before-restore-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
        try
        {
            ZipFile.ExtractToDirectory(path, staging);
            if (!File.Exists(Path.Combine(staging, "Items.xml"))) throw new InvalidDataException("The backup does not contain Items.xml.");
            var restored = new LauncherStore(staging);
            Directory.Move(DirectoryPath, recovery);
            try { Directory.Move(staging, DirectoryPath); }
            catch { Directory.Move(recovery, DirectoryPath); throw; }
            Items = restored.Items; Settings = restored.Settings; Theme = restored.Theme;
            return recovery;
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }

    public IEnumerable<LauncherItem> AllItems() => Flatten(Items);
    private static IEnumerable<LauncherItem> Flatten(IEnumerable<LauncherItem> items)
    {
        foreach (var item in items)
        {
            yield return item;
            foreach (var child in Flatten(item.Items)) yield return child;
        }
    }

    public IEnumerable<LauncherItem> Search(string text)
    {
        var terms = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return AllItems().Where(item => terms.All(term => (item.Name + " " + item.Keywords + " " + item.Notes)
            .Contains(term, StringComparison.CurrentCultureIgnoreCase)));
    }

    public static bool IsCached(string path) => !Path.IsPathRooted(path) && string.IsNullOrEmpty(Path.GetDirectoryName(path)) && Guid.TryParse(Path.GetFileNameWithoutExtension(path), out _);
    public string ResolveApplication(LauncherItem item) => IsCached(item.Application) ? Path.Combine(DirectoryPath, "LinkCache", item.Application) : Environment.ExpandEnvironmentVariables(item.Application);
    public string? ResolveIcon(LauncherItem item) => string.IsNullOrWhiteSpace(item.IconPath) ? null : IsCached(item.IconPath) ? Path.Combine(DirectoryPath, "IconCache", item.IconPath) : item.IconPath;

    public LauncherItem? AddPath(string path, List<LauncherItem>? destination = null)
    {
        destination ??= Items;
        path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        if (path.Length == 0) return null;
        var isLink = Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase);
        var name = Path.GetFileNameWithoutExtension(path.TrimEnd(Path.DirectorySeparatorChar));
        if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile) name = uri.Host.Length > 0 ? uri.Host : path;
        if (AllItems().Any(item => !item.IsFolder && (string.Equals(ResolveApplication(item), path, StringComparison.OrdinalIgnoreCase) || isLink && item.Name == name))) return null;
        if (isLink && File.Exists(path))
        {
            var cache = Path.Combine(DirectoryPath, "LinkCache");
            Directory.CreateDirectory(cache);
            var cacheName = Guid.NewGuid() + ".lnk";
            File.Copy(path, Path.Combine(cache, cacheName));
            path = cacheName;
        }
        var item = new LauncherItem { Name = name, Application = path };
        PlaceAtEnd(item, destination);
        return item;
    }

    public void PlaceAtEnd(LauncherItem item, List<LauncherItem> destination)
    {
        var capacity = ReferenceEquals(destination, Items) ? Capacity : FolderCapacity;
        var last = destination.Count == 0 ? -1 : destination.Max(x => x.Page * capacity + x.GridIndex);
        item.Page = (last + 1) / capacity;
        item.GridIndex = (last + 1) % capacity;
        destination.Add(item);
    }

    public List<LauncherItem>? ParentOf(LauncherItem item) => FindParent(Items, item);
    private static List<LauncherItem>? FindParent(List<LauncherItem> items, LauncherItem target)
    {
        if (items.Contains(target)) return items;
        foreach (var item in items)
        {
            var parent = FindParent(item.Items, target);
            if (parent != null) return parent;
        }
        return null;
    }

    public bool Move(LauncherItem item, List<LauncherItem> destination, int index = -1)
    {
        if (ReferenceEquals(item.Items, destination) || Flatten(item.Items).Any(child => ReferenceEquals(child.Items, destination))) return false;
        var parent = ParentOf(item);
        if (parent == null) return false;
        static int ComparePosition(LauncherItem left, LauncherItem right) => left.Page != right.Page ? left.Page.CompareTo(right.Page) : left.GridIndex.CompareTo(right.GridIndex);
        parent.Sort(ComparePosition);
        if (!ReferenceEquals(parent, destination)) destination.Sort(ComparePosition);
        parent.Remove(item);
        destination.Insert(index < 0 ? destination.Count : Math.Clamp(index, 0, destination.Count), item);
        Reindex(parent);
        Reindex(destination);
        return true;
    }

    public void Reindex(List<LauncherItem> items)
    {
        var capacity = ReferenceEquals(items, Items) ? Capacity : FolderCapacity;
        for (var i = 0; i < items.Count; i++) { items[i].Page = i / capacity; items[i].GridIndex = i % capacity; }
    }

    public void Sort()
    {
        static int Compare(LauncherItem a, LauncherItem b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
        foreach (var folder in AllItems().Where(item => item.IsFolder)) { folder.Items.Sort(Compare); Reindex(folder.Items); }
        if (!Settings.Bool("SortFolderContentsOnly"))
        {
            Items.Sort((a, b) => Settings.Bool("SortFoldersFirst") && a.IsFolder != b.IsFolder ? a.IsFolder ? -1 : 1 : Compare(a, b));
            Reindex(Items);
        }
    }

    public void ChangeDirectory(string destination)
    {
        destination = Path.GetFullPath(destination);
        if (destination.Equals(DirectoryPath, StringComparison.OrdinalIgnoreCase)) return;
        if (destination.StartsWith(DirectoryPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The data directory cannot be moved into itself.");
        SaveSettings();
        SaveItems();
        // Copy first; keep the old data as a recovery copy.
        foreach (var path in Directory.EnumerateFiles(DirectoryPath, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(DirectoryPath, path));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target, true);
        }
        DirectoryPath = destination;
    }
}
