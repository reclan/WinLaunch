using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using WinLaunch.Configuration;
using WinLaunch.ViewModels;
using WinLaunch.Views.Backdrops;

namespace WinLaunch.Views;

public sealed partial class MainWindow : Window, IDisposable
{
    private readonly LauncherStore store;
    private readonly AppOptions options;
    private readonly WindowContext context;
    private readonly WindowsIntegration integration;
    private readonly ILogger<MainWindow> logger;
    private readonly IBackgroundService backgrounds;
    private readonly nint hwnd;
    private LauncherItem? dragged;
    private bool visible = true, exiting, resizeQueued;
    private int backgroundVersion;
    private CancellationTokenSource? backgroundCancellation;
    private Task<ImageSource>? backgroundLoad;
    private long lastWheel, pointerPressedAt;
    public LauncherViewModel ViewModel { get; }
    public bool DialogOpen => context.IsDialogOpen;

    public MainWindow(LauncherViewModel viewModel, LauncherStore store, AppOptions options, WindowContext context,
        WindowsIntegration integration, ILogger<MainWindow> logger, IBackgroundService backgrounds)
    {
        ViewModel = viewModel; this.store = store; this.options = options; this.context = context; this.integration = integration; this.logger = logger; this.backgrounds = backgrounds;
        InitializeComponent();
        Root.DataContext = viewModel;
        context.Attach(this);
        Title = options.PreviewMode ? "WinLaunch — WinUI 3 Preview" : "WinLaunch";
        hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        LauncherGrid.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => pointerPressedAt = Environment.TickCount64), true);
        LauncherGrid.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(GridWheelChanged), true);
        ViewModel.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(ViewModel.Columns) or nameof(ViewModel.Rows) or nameof(ViewModel.IconSize)) QueueTileSizing(); };
        AppWindow.Closing += (_, e) => { if (!exiting) { e.Cancel = true; HideLauncher(); } };
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated && !DialogOpen && !store.Settings.Bool("DeskMode") && !options.PreviewMode && !options.SmokeMode) HideLauncher();
        };
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false; presenter.IsMaximizable = false; presenter.IsMinimizable = false;
        }
        NativeMethods.SetWindowLongPtr(hwnd, -20, (NativeMethods.GetWindowLongPtr(hwnd, -20) | 0x80) & ~0x40000);
        NativeMethods.RemoveWindowFrame(hwnd);
    }

    public void Start(string[] args)
    {
        integration.Start();
        PositionWindow(); UpdateBackground(); ViewModel.Refresh();
        if (integration.Warnings.Count > 0) ViewModel.Status = string.Join(" ", integration.Warnings);
        if (options.PreviewMode) ViewModel.Status = ViewModel.Text["Preview · separate data · global activation disabled"];
        HandleArguments(args);
        if (args.Contains("-hide")) HideLauncher();
#if DEBUG
        if (options.SmokeMode) DispatcherQueue.TryEnqueue(async () => await RunSmokeAsync());
#endif
    }

    public void HandleArguments(string[] args)
    {
        var addIndex = Array.IndexOf(args, "-add");
        if (addIndex >= 0) ViewModel.AddPaths(args.Skip(addIndex + 1).TakeWhile(x => !x.StartsWith('-')));
        if (!args.Contains("-hide")) ShowLauncher();
    }

    public void PositionWindow()
    {
        var monitors = NativeMethods.Monitors();
        if (monitors.Count == 0) return;
        var settings = store.Settings;
        var monitor = monitors[Math.Clamp(settings.Int("ScreenIndex", 0), 0, monitors.Count - 1)];
        if (settings.Bool("OpenOnActiveDesktop", true) && !settings.Bool("DeskMode"))
        {
            NativeMethods.GetCursorPos(out var point);
            var matching = monitors.Where(x => point.X >= x.Monitor.Left && point.X < x.Monitor.Right && point.Y >= x.Monitor.Top && point.Y < x.Monitor.Bottom).ToList();
            if (matching.Count > 0) monitor = matching[0];
        }
        var bounds = settings.Bool("FillScreen") ? monitor.Monitor : monitor.Work;
        AppWindow.MoveAndResize(new Windows.Graphics.RectInt32(bounds.Left, bounds.Top, bounds.Width, bounds.Height));
        if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.IsAlwaysOnTop = !settings.Bool("DeskMode");
        NativeMethods.RemoveWindowFrame(hwnd);
    }

    public void ToggleLauncher()
    {
        if (DialogOpen || store.Settings.Bool("DeskMode")) return;
        if (visible) HideLauncher();
        else if (!store.Settings.Bool("BlockOnFullscreen", true) || !NativeMethods.FullscreenApplication(hwnd)) ShowLauncher();
    }

    public void ShowLauncher()
    {
        PositionWindow(); AppWindow.Show(); Activate(); NativeMethods.SetForegroundWindow(hwnd); visible = true;
        if (ViewModel.ShowSearch) Search.Focus(FocusState.Programmatic);
        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(Layout);
        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0, 0); animation.InsertKeyFrame(1, 1); animation.Duration = TimeSpan.FromMilliseconds(180);
        visual.StartAnimation("Opacity", animation);
    }

    public void HideLauncher()
    {
        if (DialogOpen) return;
        AppWindow.Hide(); visible = false; ViewModel.ResetNavigation();
    }

    public void ApplySettings()
    {
        integration.Configure(); PositionWindow(); UpdateBackground(); ViewModel.Refresh();
        ViewModel.Status = integration.Warnings.Count > 0 ? string.Join(" ", integration.Warnings) : ViewModel.Text["Settings saved"];
    }

    public async void UpdateBackground()
    {
        backgroundCancellation?.Cancel();
        backgroundCancellation?.Dispose();
        backgroundCancellation = new CancellationTokenSource();
        var cancellationToken = backgroundCancellation.Token;
        var version = ++backgroundVersion;
        var theme = store.Theme;
        var path = theme.Text("WinUIBackgroundPath", Path.Combine(store.ThemeDirectory, "bg.png"));
        var customBackground = theme.Bool("UseCustomBackground");
        if (!customBackground)
        {
            var buffer = new System.Text.StringBuilder(32768);
            NativeMethods.SystemParametersInfo(0x73, (uint)buffer.Capacity, buffer, 0); path = buffer.ToString();
        }
        var acrylic = !customBackground && (theme.Bool("UseAcrylic") || theme.Bool("UseAeroBlur"))
            && Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported();
        SystemBackdrop = acrylic ? new LauncherAcrylicBackdrop() : null;
        Root.Background = new SolidColorBrush(acrylic ? Microsoft.UI.Colors.Transparent : Windows.UI.Color.FromArgb(255, 19, 24, 33));
        Tint.Background = new SolidColorBrush(Windows.UI.Color.FromArgb((byte)(Math.Clamp(theme.Number("BackgroundTransparency", .8), 0, 1) * 255), 19, 24, 33));
        Wallpaper.Source = null;
        if (!File.Exists(path) || acrylic) return;
        try
        {
            backgroundLoad = backgrounds.LoadAsync(path, theme.Number("BackgroundBlurRadius", .5), cancellationToken);
            var source = await backgroundLoad;
            if (version == backgroundVersion) Wallpaper.Source = source;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { logger.LogError(ex, "Background image could not be loaded"); if (!exiting) ViewModel.Status = ex.Message; }
    }

    private void RootKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (DialogOpen) return;
        if (e.Key == VirtualKey.Escape)
        { if (ViewModel.SearchText.Length > 0) ViewModel.SearchText = ""; else if (ViewModel.CanGoBack) ViewModel.BackCommand.Execute(null); else ViewModel.HideCommand.Execute(null); e.Handled = true; }
        else if (e.Key == VirtualKey.F2 && LauncherGrid.SelectedItem is LauncherItemViewModel selected) { selected.EditCommand.Execute(null); e.Handled = true; }
        else if (e.Key == VirtualKey.Delete && e.OriginalSource is not TextBox && LauncherGrid.SelectedItem is LauncherItemViewModel removing) { removing.RemoveCommand.Execute(null); e.Handled = true; }
        else if (e.Key is VirtualKey.PageDown or VirtualKey.PageUp) { ViewModel.ChangePage(e.Key == VirtualKey.PageDown ? 1 : -1); e.Handled = true; }
    }

    private void SearchKeyDown(object sender, KeyRoutedEventArgs e)
    { if (e.Key == VirtualKey.Enter && ViewModel.Items.FirstOrDefault(x => x.Model != null) is { } item) { item.OpenCommand.Execute(null); e.Handled = true; } }
    private void ItemClicked(object sender, ItemClickEventArgs e) => ViewModel.OpenCommand.Execute(e.ClickedItem);
    private void GridLoaded(object sender, RoutedEventArgs e) => UpdateTileSizes();
    private void GridSizeChanged(object sender, SizeChangedEventArgs e) => UpdateTileSizes();
    private void QueueTileSizing()
    {
        if (resizeQueued) return;
        resizeQueued = true;
        DispatcherQueue.TryEnqueue(() => { resizeQueued = false; LauncherGrid.UpdateLayout(); UpdateTileSizes(); });
    }
    private void UpdateTileSizes()
    {
        if (LauncherGrid.ItemsPanelRoot is not ItemsWrapGrid wrap || LauncherGrid.ActualWidth <= 0 || LauncherGrid.ActualHeight <= 0) return;
        wrap.MaximumRowsOrColumns = ViewModel.Columns;
        wrap.ItemWidth = Math.Max(68, (LauncherGrid.ActualWidth - 20) / ViewModel.Columns);
        wrap.ItemHeight = Math.Max(80, (LauncherGrid.ActualHeight - 12) / ViewModel.Rows);
        foreach (var item in ViewModel.Items)
            if (LauncherGrid.ContainerFromItem(item) is GridViewItem container) { container.Width = wrap.ItemWidth; container.Height = wrap.ItemHeight; }
    }
    private void TileLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.FindName("IconHost") is Grid icon && LauncherGrid.ItemsPanelRoot is ItemsWrapGrid wrap && double.IsFinite(wrap.ItemWidth) && double.IsFinite(wrap.ItemHeight))
        { icon.Width = icon.Height = Math.Min(ViewModel.IconSize, Math.Max(30, Math.Min(wrap.ItemWidth - 24, wrap.ItemHeight - 58))); }
    }
    private void LabelLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBlock label || label.DataContext is not LauncherItemViewModel item || label.Parent is not Grid parent || parent.Children[0] is not Border shadowHost) return;
        var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(label);
        var shadow = visual.Compositor.CreateDropShadow(); shadow.Color = item.ShadowColor; shadow.Opacity = item.ShadowOpacity;
        shadow.BlurRadius = 3; shadow.Offset = new System.Numerics.Vector3(0, 1, 0); shadow.Mask = label.GetAlphaMask();
        var sprite = visual.Compositor.CreateSpriteVisual(); sprite.Shadow = shadow;
        // Keep the mask aligned after the grid's final layout and DPI changes.
        sprite.RelativeSizeAdjustment = System.Numerics.Vector2.One;
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.SetElementChildVisual(shadowHost, sprite);
    }
    private void GridWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        e.Handled = true;
        if (DialogOpen) return;
        var wheel = e.GetCurrentPoint(LauncherGrid).Properties;
        if (wheel.IsHorizontalMouseWheel || wheel.MouseWheelDelta == 0) return;
        var now = Environment.TickCount64; if (now - lastWheel < 200) return; lastWheel = now;
        ViewModel.ChangePage(wheel.MouseWheelDelta < 0 ? 1 : -1);
    }
    private void DragStarting(object sender, DragItemsStartingEventArgs e)
    {
        dragged = (e.Items[0] as LauncherItemViewModel)?.Model;
        e.Cancel = dragged == null || store.Settings.Bool("TabletMode") && Environment.TickCount64 - pointerPressedAt < 500;
        if (e.Cancel) dragged = null;
        e.Data.RequestedOperation = DataPackageOperation.Move;
    }
    private void DragCompleted(ListViewBase sender, DragItemsCompletedEventArgs e)
    { if (dragged == null) return; dragged = null; ViewModel.CompleteReorder(); }
    private void TileDragOver(object sender, DragEventArgs e)
    {
        if (dragged != null && (sender as FrameworkElement)?.DataContext is LauncherItemViewModel target && (target.Model == null || target.Model.IsFolder && target.Model != dragged))
        { e.AcceptedOperation = DataPackageOperation.Move; e.Handled = true; }
    }
    private void TileDrop(object sender, DragEventArgs e)
    {
        if (dragged == null || (sender as FrameworkElement)?.DataContext is not LauncherItemViewModel target) return;
        if (target.Model != null && !target.Model.IsFolder) return;
        var item = dragged; dragged = null; ViewModel.DropOn(item, target); e.Handled = true;
    }
    private void BackDragOver(object sender, DragEventArgs e) { if (dragged != null) e.AcceptedOperation = DataPackageOperation.Move; }
    private void BackDrop(object sender, DragEventArgs e) { if (dragged == null) return; ViewModel.MoveToParent(dragged); dragged = null; e.Handled = true; }
    private void FilesDragOver(object sender, DragEventArgs e)
    { if (e.DataView.Contains(StandardDataFormats.StorageItems)) e.AcceptedOperation = DataPackageOperation.Copy; }
    private async void FilesDrop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        var deferral = e.GetDeferral();
        try { await ViewModel.SafeAsync(async () => ViewModel.AddPaths((await e.DataView.GetStorageItemsAsync()).Select(x => x.Path))); }
        finally { deferral.Complete(); }
    }
    public void Dispose()
    {
        if (exiting) return;
        exiting = true; backgroundCancellation?.Cancel(); backgroundCancellation?.Dispose(); SystemBackdrop = null; integration.Dispose();
    }
}
