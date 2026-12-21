using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Text.Json;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage;
using WinLaunch.ViewModels;

namespace WinLaunch.Views;

public sealed partial class MainWindow
{
    private async Task RunSmokeAsync()
    {
        var passed = new List<string>();
        Exception? failure = null;
        try
        {
            await Task.Delay(450);
            if (backgroundLoad != null) await backgroundLoad;
            var references = typeof(App).Assembly.GetReferencedAssemblies().Select(x => x.Name).ToList();
            if (references.Any(x => x is "PresentationFramework" or "PresentationCore" || x?.StartsWith("Xceed") == true)) throw new Exception("A WPF assembly is still referenced.");
            passed.Add("WinUI runtime loaded without WPF or Xceed");
            if (ViewModel == null || Root.DataContext != ViewModel) throw new Exception("The injected ViewModel was not bound to the XAML view.");
            passed.Add("DI container validated and injected the launcher ViewModel");
            passed.AddRange(await WinLaunch.UI.Smoke.ViewModelChecks.RunAsync(store.DirectoryPath));
            if (Root.XamlRoot == null || LauncherGrid.ActualWidth <= 0) throw new Exception("Launcher visual tree was not loaded.");
            UpdateTileSizes();
            if (LauncherGrid.ItemsPanelRoot is not ItemsWrapGrid wrap || wrap.ItemWidth < (LauncherGrid.ActualWidth - 30) / ViewModel.Columns) throw new Exception("Grid dimensions do not match configured columns.");
            passed.Add("XAML launcher and configured grid dimensions");
            await CaptureAsync(Root, "launcher.png");
            if (store.Items.Count > 0)
            {
                var first = store.AllItems().First(x => !x.IsFolder);
                Search.Text = first.Name;
                await Task.Delay(100);
                if (ViewModel.SearchText != first.Name || !LauncherGrid.Items.OfType<LauncherItemViewModel>().Any(x => ReferenceEquals(x.Model, first))) throw new Exception("Two-way search binding did not reach the ViewModel.");
                Search.Text = ""; await Task.Delay(80);
                var folder = ViewModel.Items.FirstOrDefault(x => x.Model?.IsFolder == true);
                if (folder != null)
                {
                    await folder.OpenCommand.ExecuteAsync(null);
                    if (LocationText.Text != folder.Name) throw new Exception("Folder command did not update the XAML view.");
                    ViewModel.BackCommand.Execute(null);
                }
                passed.Add("Two-way search binding and folder commands");
            }
            var settingsTask = ViewModel.SettingsCommand.ExecuteAsync(null);
            await Task.Delay(350);
            var dialog = OpenDialog<SettingsDialog>() ?? throw new Exception("Settings XAML did not open.");
            var navigation = Descendants(dialog).OfType<NavigationView>().Single();
            var ids = navigation.MenuItems.OfType<NavigationViewItem>().Select(x => x.Tag as string).ToArray();
            if (!ids.SequenceEqual(new[] { "General", "Activation", "Appearance", "About" })) throw new Exception("Unexpected settings sections.");
            if ((string?)navigation.MenuItems.OfType<NavigationViewItem>().First().Content != "General") throw new Exception("Localization binding did not resolve the General caption.");
            var general = Descendants(dialog).OfType<ScrollViewer>().Single(x => x.Name == "GeneralPage");
            var sort = Descendants(general).OfType<ToggleSwitch>().Single(x => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(x) == "SortItemsAlphabetically");
            sort.IsOn = !sort.IsOn;
            await Task.Delay(60);
            if (sort.IsOn != dialog.ViewModel.SortItemsAlphabetically) throw new Exception("Settings toggle did not update its ViewModel.");
            passed.Add("Items belong to General and edit the settings draft through bindings");
            await CaptureAsync(dialog, "settings-general.png");
            var follow = Descendants(general).OfType<ToggleSwitch>().Single(x => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(x) == "OpenOnActiveDesktop");
            var monitor = Descendants(general).OfType<ComboBox>().Single(x => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(x) == "MonitorSelector");
            follow.IsOn = false; await Task.Delay(60);
            if (!monitor.IsEnabled || dialog.ViewModel.OpenOnActiveDesktop) throw new Exception("Monitor selector binding is stale.");
            follow.IsOn = true; await Task.Delay(60);
            if (monitor.IsEnabled) throw new Exception("Monitor selector did not disable.");
            passed.Add("Monitor selection follows its toggle");
            navigation.SelectedItem = navigation.MenuItems.OfType<NavigationViewItem>().Single(x => (string)x.Tag == "Appearance");
            await Task.Delay(150);
            var pickers = Descendants(dialog).OfType<ColorPicker>().ToArray();
            if (pickers.Length != 2) throw new Exception("Expected two native WinUI ColorPickers.");
            foreach (var picker in pickers) { picker.Color = Microsoft.UI.Colors.CornflowerBlue; picker.ApplyTemplate(); }
            await Task.Delay(60);
            if (dialog.ViewModel.IconTextColor != Microsoft.UI.Colors.CornflowerBlue || dialog.ViewModel.IconTextShadowColor != Microsoft.UI.Colors.CornflowerBlue) throw new Exception("ColorPicker values did not reach the ViewModel.");
            dialog.ViewModel.SaveCommand.Execute(null);
            if (backgroundLoad != null) await backgroundLoad;
            if (!dialog.ViewModel.Saved || new LauncherStore(store.DirectoryPath).Theme.Color("IconTextColor", 0) != 0xff6495ed) throw new Exception("Save command did not persist the settings draft.");
            passed.Add("Native ColorPickers bind to the ViewModel; Save persists the draft");
            dialog.Hide(); await settingsTask;

            var linkTask = ViewModel.AddLinkCommand.ExecuteAsync(null);
            await Task.Delay(180);
            var linkDialog = OpenDialog<LinkDialog>() ?? throw new Exception("Link XAML did not open.");
            var address = Descendants(linkDialog).OfType<TextBox>().Single(x => Microsoft.UI.Xaml.Automation.AutomationProperties.GetAutomationId(x) == "LinkAddress");
            address.Text = "not a URL"; await Task.Delay(50);
            if (linkDialog.ViewModel.Validate()) throw new Exception("Invalid URL accepted.");
            address.Text = "https://example.com"; await Task.Delay(50);
            if (!linkDialog.ViewModel.Validate()) throw new Exception("Valid URL rejected.");
            linkDialog.Hide(); await linkTask;
            passed.Add("XAML link dialog validates its ViewModel without creating a shortcut on cancel");
            HideLauncher(); ShowLauncher();
            passed.Add("Window hide and activation");
        }
        catch (Exception ex) { failure = ex; logger.LogError(ex, "UI smoke check failed"); }
        File.WriteAllText(Path.Combine(store.DirectoryPath, "smoke-result.json"), JsonSerializer.Serialize(new { passed, error = failure?.ToString() }, new JsonSerializerOptions { WriteIndented = true }));
        Environment.ExitCode = failure == null ? 0 : 1;
        context.Quit();
    }

    private T? OpenDialog<T>() where T : ContentDialog => VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot)
        .SelectMany(x => Descendants(x.Child)).OfType<T>().FirstOrDefault();
    private async Task CaptureAsync(FrameworkElement element, string name)
    {
        var bitmap = new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
        await bitmap.RenderAsync(element);
        var pixels = await bitmap.GetPixelsAsync();
        var folder = await StorageFolder.GetFolderFromPathAsync(store.DirectoryPath);
        var file = await folder.CreateFileAsync(name, CreationCollisionOption.ReplaceExisting);
        using var stream = await file.OpenAsync(FileAccessMode.ReadWrite);
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, pixels.ToArray());
        await encoder.FlushAsync();
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject? parent)
    {
        if (parent == null) yield break;
        yield return parent;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            foreach (var child in Descendants(VisualTreeHelper.GetChild(parent, i))) yield return child;
    }
}
