using WinLaunch.Core.Configuration;
using WinLaunch.Core.Models;
using WinLaunch.Core.Persistence;
using WinLaunch.Core.Imaging;
using System.IO.Compression;
using System.Xml.Linq;

var temporary = Path.Combine(Path.GetTempPath(), "WinLaunch-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temporary);
var checks = 0;
void Check(bool condition, string description)
{
    if (!condition) throw new Exception(description);
    checks++;
    Console.WriteLine("PASS: " + description);
}
try
{
    var data = Path.Combine(temporary, "Data"); Directory.CreateDirectory(data);
    File.WriteAllText(Path.Combine(data, "Settings.xml"), """
        <Settings><Columns>4</Columns><Rows>2</Rows><HotKeyExtend>F12</HotKeyExtend><SelectedLanguage>ru-RU</SelectedLanguage><VoiceActivation>true</VoiceActivation><FutureSetting>preserve me</FutureSetting></Settings>
        """);
    File.WriteAllText(Path.Combine(data, "Items.xml"), """
        <ArrayOfICItem xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">
          <ICItem><Items><ICItem><Items/><IsFolder>false</IsFolder><GridIndex>0</GridIndex><Page>0</Page><Name>Editor</Name><Keywords>code text</Keywords><Notes>Keep these notes</Notes><Application>notepad.exe</Application><Arguments>sample.txt</Arguments><RunAsAdmin>true</RunAsAdmin><IconPath xsi:nil="true"/><ShowMiniatures>true</ShowMiniatures></ICItem></Items><IsFolder>true</IsFolder><GridIndex>3</GridIndex><Page>1</Page><Name>Tools</Name><Application>Folder</Application><ShowMiniatures>false</ShowMiniatures></ICItem>
          <ICItem><Items/><IsFolder>false</IsFolder><GridIndex>0</GridIndex><Page>0</Page><Name>Browser</Name><Application>https://example.com</Application><Arguments/><RunAsAdmin>false</RunAsAdmin><ShowMiniatures>true</ShowMiniatures></ICItem>
        </ArrayOfICItem>
        """);
    var store = new LauncherStore(data);
    Check(store.Items.Count == 2 && store.Items[0].Items[0].Name == "Editor", "Existing XML with nested folders loads");
    Check(store.Items[0].Page == 1 && store.Items[0].GridIndex == 3 && !store.Items[0].ShowMiniatures, "Existing page, grid position and folder previews preserved");
    var editor = store.Items[0].Items[0];
    Check(editor.Arguments == "sample.txt" && editor.RunAsAdmin && editor.Notes == "Keep these notes", "Arguments, elevation and notes preserved");
    Check(store.Settings.Text("HotKeyExtend") == "F12" && store.Settings.Bool("VoiceActivation"), "Legacy keyboard and voice settings preserved");
    Check(store.Search("CODE text").Single() == editor, "Search finds nested items by all keyword terms");
    store.Settings.Set("Columns", 6); store.SaveSettings(); store.SaveItems();
    store = new LauncherStore(data);
    Check(store.Settings.Text("FutureSetting") == "preserve me" && store.Capacity == 12, "Unknown settings survive save and reload");
    Check(File.Exists(store.ItemsPath + ".bak") && Directory.GetFiles(Path.Combine(data, "ICBackup")).Length > 0, "Saves retain atomic backup and item history");

    var folder = store.Items[0]; editor = folder.Items[0];
    Check(!store.Move(folder, folder.Items), "Cannot move a folder into itself");
    var nested = new LauncherItem { Name = "Nested", IsFolder = true }; folder.Items.Add(nested);
    Check(!store.Move(folder, nested.Items), "Cannot move a folder into its descendant");
    Check(store.Move(editor, store.Items) && folder.Items.Count == 1, "Move out of a folder retains the item");
    Check(store.Move(editor, nested.Items) && nested.Items.Single() == editor, "Move into a nested folder");

    var shortcut = Path.Combine(temporary, "Example.lnk"); File.WriteAllText(shortcut, "fixture");
    var added = store.AddPath(shortcut)!;
    Check(LauncherStore.IsCached(added.Application) && File.Exists(store.ResolveApplication(added)), "Shortcuts copied into link cache");
    Check(store.AddPath(shortcut) == null, "Importing a shortcut twice does not duplicate it");
    Check(!LauncherStore.IsCached("..\\outside.lnk") && !LauncherStore.IsCached("C:\\external.lnk"), "External paths are not mistaken for cached paths");
    store.Theme.SetColor("IconTextColor", 0x8099aabb); store.SaveSettings();
    Check(new LauncherStore(data).Theme.Color("IconTextColor", 0) == 0x8099aabb, "ARGB theme colors round trip including alpha");
    var legacyTheme = Path.Combine(temporary, "theme.xml");
    File.WriteAllText(legacyTheme, "<Theme><IconTextColor><A>255</A><R>12</R><G>34</G><B>56</B><ScA>1</ScA></IconTextColor></Theme>");
    Check(new XmlSettings("Theme", legacyTheme).Color("IconTextColor", 0) == 0xff0c2238, "WPF color XML remains readable");
    var draft = store.Settings.Clone(); draft.Set("Columns", 16);
    Check(store.Settings.Int("Columns", 0) == 6, "Canceling settings can discard an isolated draft");
    store.Settings.Set("SortFoldersFirst", true); store.Sort();
    Check(store.Items[0].IsFolder, "Folders-first sorting");
    Check(store.Items.Select(x => x.GridIndex).SequenceEqual(Enumerable.Range(0, store.Items.Count)), "Sorting assigns stable grid positions");

    var archive = Path.Combine(temporary, "backup.WLbackup"); store.ExportBackup(archive);
    var count = store.AllItems().Count(); store.Items.Clear(); store.SaveItems();
    var recovered = store.RestoreBackup(archive);
    Check(store.AllItems().Count() == count && Directory.Exists(recovered), "WLbackup restores nested items and keeps previous data");
    Check(File.Exists(store.ResolveApplication(store.AllItems().Single(x => x.Name == "Example"))), "WLbackup restores shortcut cache");
    var badArchive = Path.Combine(temporary, "bad.WLbackup");
    using (var zip = ZipFile.Open(badArchive, ZipArchiveMode.Create))
    using (var writer = new StreamWriter(zip.CreateEntry("../escaped.txt").Open())) writer.Write("must not escape");
    var rejected = false;
    try { store.RestoreBackup(badArchive); } catch (IOException) { rejected = true; }
    Check(rejected && !File.Exists(Path.Combine(temporary, "escaped.txt")) && store.AllItems().Count() == count, "Invalid archive cannot escape extraction or replace data");
    var invalid = Path.Combine(temporary, "invalid.xml"); File.WriteAllText(invalid, "<broken>");
    var before = File.ReadAllText(store.ItemsPath);
    try { store.ImportItems(invalid); } catch (InvalidOperationException) { }
    Check(File.ReadAllText(store.ItemsPath) == before, "Invalid import leaves saved items untouched");
    var destination = Path.Combine(temporary, "Portable"); store.ChangeDirectory(destination);
    Check(store.DirectoryPath == destination && new LauncherStore(destination).AllItems().Count() == count && File.Exists(Path.Combine(data, "Items.xml")), "Portable migration copies data and keeps recovery source");

    var flatImage = Enumerable.Repeat(new byte[] { 12, 34, 56, 255 }, 15).SelectMany(x => x).ToArray();
    BackgroundBlur.Apply(flatImage, 5, 3, 24);
    Check(flatImage.Chunk(4).All(x => x.SequenceEqual(new byte[] { 12, 34, 56, 255 })), "Blur preserves uniform pixels even when the radius exceeds image size");
    var impulse = new byte[5 * 5 * 4];
    for (var i = 0; i < 25; i++) impulse[i * 4 + 3] = 255;
    impulse[(2 * 5 + 2) * 4] = 255;
    BackgroundBlur.Apply(impulse, 5, 5, 1);
    Check(impulse[(2 * 5 + 2) * 4] < 255 && impulse[(2 * 5 + 1) * 4] > 0 && impulse.Chunk(4).All(x => x[3] == 255), "Blur spreads an impulse and preserves opaque alpha");
    Console.WriteLine($"ALL {checks} CHECKS PASSED");
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
finally { Directory.Delete(temporary, true); }
