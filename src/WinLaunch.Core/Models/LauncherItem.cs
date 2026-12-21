using System.Xml.Serialization;

namespace WinLaunch.Core.Models;

// Preserve the XML contract used by existing installations.
[XmlType("ICItem")]
public sealed class LauncherItem
{
    public List<LauncherItem> Items = [];
    public bool IsFolder;
    public int GridIndex;
    public int Page;
    public string Name = "";
    public string Keywords = "";
    public string Notes = "";
    public string Application = "";
    public string Arguments = "";
    public bool RunAsAdmin;
    public string? IconPath;
    public bool ShowMiniatures = true;
    [XmlIgnore] public Guid Id { get; } = Guid.NewGuid();
}
