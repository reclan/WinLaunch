using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using WinLaunch.Core.Persistence;

namespace WinLaunch.Core.Configuration;

public sealed class XmlSettings
{
    private readonly XDocument document;
    public XmlSettings(string root, string? path = null)
    {
        document = path != null && File.Exists(path)
            ? LoadDocument(path) : new XDocument(new XElement(root));
        if (document.Root?.Name.LocalName != root)
            throw new InvalidDataException($"Expected {root} XML: {path}");
    }

    internal static XDocument LoadDocument(string path)
    {
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        return XDocument.Load(reader);
    }

    public string Text(string key, string fallback = "") => document.Root!.Element(key)?.Value ?? fallback;
    public bool Bool(string key, bool fallback = false) => bool.TryParse(Text(key), out var value) ? value : fallback;
    public int Int(string key, int fallback) => int.TryParse(Text(key), CultureInfo.InvariantCulture, out var value) ? value : fallback;
    public double Number(string key, double fallback) => double.TryParse(Text(key), CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : fallback;
    public void Set(string key, object value) => document.Root!.SetElementValue(key, value);
    public XmlSettings Clone()
    {
        var copy = new XmlSettings(document.Root!.Name.LocalName);
        copy.document.Root!.ReplaceWith(new XElement(document.Root));
        return copy;
    }

    public uint Color(string key, uint fallback)
    {
        var color = document.Root!.Element(key);
        if (color == null) return fallback;
        if (color.Value.StartsWith('#') && uint.TryParse(color.Value.TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
            return color.Value.Length == 7 ? hex | 0xff000000 : hex;
        byte Channel(string name, byte defaultValue) => byte.TryParse(color.Element(name)?.Value, out var channel) ? channel : defaultValue;
        return (uint)(Channel("A", 255) << 24 | Channel("R", 0) << 16 | Channel("G", 0) << 8 | Channel("B", 0));
    }

    public void SetColor(string key, uint argb)
    {
        var color = new XElement(key, new XElement("A", (byte)(argb >> 24)), new XElement("R", (byte)(argb >> 16)),
            new XElement("G", (byte)(argb >> 8)), new XElement("B", (byte)argb));
        var current = document.Root!.Element(key);
        if (current == null) document.Root.Add(color); else current.ReplaceWith(color);
    }

    public void Save(string path) => AtomicFile.Write(path, stream => document.Save(stream));
}
