using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.Extensions.Logging;
using WinLaunch.Configuration;
using WinLaunch.ViewModels;
using System.Speech.Recognition;

namespace WinLaunch.Services;

public sealed class WindowsIntegration : IDisposable
{
    private const int HotkeyId = 0x574c;
    private const uint TrayMessage = 0x8001;
    private readonly WindowContext context;
    private readonly LauncherStore store;
    private readonly LauncherViewModel launcher;
    private readonly LocalizationService text;
    private readonly AppOptions options;
    private readonly ILogger<WindowsIntegration> logger;
    private MainWindow window => context.Window;
    private nint hwnd;
    private readonly NativeMethods.SubclassCallback subclass;
    private readonly NativeMethods.HookCallback keyboardCallback, mouseCallback;
    private DispatcherQueueTimer? timer;
    private readonly uint taskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");
    private nint keyboardHook, mouseHook, icon;
    private NativeMethods.NotifyIconData tray;
    private SpeechRecognitionEngine? speech;
    private readonly List<FileSystemWatcher> watchers = [];
    private readonly HashSet<string> pendingDesktopFiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<uint> pressedKeys = [];
    private readonly Dictionary<uint, long> taps = [];
    private uint pendingModifier, winKey;
    private bool winChord, disposed, cornerTriggered;
    private long lastMiddleClick, cornerEntered;
    private string currentCorner = "";
    private XmlSettings Settings => store.Settings;
    public List<string> Warnings { get; } = [];

    public WindowsIntegration(WindowContext context, LauncherStore store, LauncherViewModel launcher, LocalizationService text,
        AppOptions options, ILogger<WindowsIntegration> logger)
    {
        this.context = context; this.store = store; this.launcher = launcher; this.text = text; this.options = options; this.logger = logger;
        subclass = WindowProcedure; keyboardCallback = KeyboardProcedure; mouseCallback = MouseProcedure;
    }

    public void Start()
    {
        hwnd = context.Handle;
        if (!NativeMethods.SetWindowSubclass(hwnd, subclass, 1, 0)) throw new Win32Exception(Marshal.GetLastWin32Error());
        icon = NativeMethods.LoadImage(0, Path.Combine(AppContext.BaseDirectory, "Assets", "WinLaunch.ico"), 1, 0, 0, 0x50);
        tray = new NativeMethods.NotifyIconData { Size = (uint)Marshal.SizeOf<NativeMethods.NotifyIconData>(), Window = hwnd, Id = 1, Flags = 7,
            CallbackMessage = TrayMessage, Icon = icon, Tip = "WinLaunch", Info = "", InfoTitle = "" };
        if (!options.SmokeMode) NativeMethods.Shell_NotifyIcon(0, ref tray);
        timer = window.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(80);
        timer.Tick += (_, _) => Tick();
        Configure();
        timer.Start();
    }

    public void Configure()
    {
        Warnings.Clear();
        NativeMethods.UnregisterHotKey(hwnd, HotkeyId);
        if (keyboardHook != 0) { NativeMethods.UnhookWindowsHookEx(keyboardHook); keyboardHook = 0; }
        if (mouseHook != 0) { NativeMethods.UnhookWindowsHookEx(mouseHook); mouseHook = 0; }
        pressedKeys.Clear(); taps.Clear(); pendingModifier = 0;
        if (winChord && winKey != 0) NativeMethods.keybd_event((byte)winKey, 0, 2, 0);
        winKey = 0; winChord = false;
        speech?.Dispose(); speech = null;
        foreach (var watcher in watchers) watcher.Dispose();
        watchers.Clear();
        if (options.PreviewMode || options.SmokeMode) return;
        if (!Settings.Bool("DeskMode"))
        {
            if (Settings.Bool("HotKeyEnabled", true))
            {
                uint modifiers = 0x4000;
                if (Settings.Bool("HotAlt")) modifiers |= 1;
                if (Settings.Bool("HotControl")) modifiers |= 2;
                if (Settings.Bool("HotShift", true)) modifiers |= 4;
                if (Settings.Bool("HotWin")) modifiers |= 8;
                var key = KeyCode(Settings.Text("HotKeyExtend", "Tab"));
                if (key == 0 || !NativeMethods.RegisterHotKey(hwnd, HotkeyId, modifiers, key))
                    Warnings.Add(text.T("The keyboard shortcut is already in use or invalid.", "Сочетание клавиш уже занято или некорректно."));
            }
            if (Settings.Bool("WindowsKeyActivationEnabled") || Settings.Bool("DoubleTapCtrlActivationEnabled") || Settings.Bool("DoubleTapAltActivationEnabled"))
            {
                keyboardHook = NativeMethods.SetWindowsHookEx(13, keyboardCallback, NativeMethods.GetModuleHandle(null), 0);
                if (keyboardHook == 0) Warnings.Add(new Win32Exception(Marshal.GetLastWin32Error()).Message);
            }
            if (Settings.Text("MiddleMouseActivation", "DoubleClicked") != "Nothing")
            {
                mouseHook = NativeMethods.SetWindowsHookEx(14, mouseCallback, NativeMethods.GetModuleHandle(null), 0);
                if (mouseHook == 0) Warnings.Add(new Win32Exception(Marshal.GetLastWin32Error()).Message);
            }
            if (Settings.Bool("VoiceActivation"))
            {
                try
                {
                    var recognizer = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x => x.Culture.TwoLetterISOLanguageName == "en")
                        ?? throw new InvalidOperationException(text.T("Install an English speech recognizer in Windows to enable voice activation.", "Для голосовой активации установите английский распознаватель речи в Windows."));
                    speech = new SpeechRecognitionEngine(recognizer);
                    var builder = new GrammarBuilder { Culture = recognizer.Culture };
                    builder.Append(new Choices("hey winlaunch", "open winlaunch", "start winlaunch", "close winlaunch", "bye winlaunch", "close", "bye"));
                    speech.LoadGrammar(new Grammar(builder));
                    speech.SpeechRecognized += (_, e) => window.DispatcherQueue.TryEnqueue(() =>
                    {
                        if (e.Result.Confidence < .6 || window.DialogOpen) return;
                        if (e.Result.Text.StartsWith("close") || e.Result.Text.StartsWith("bye")) window.HideLauncher();
                        else window.ShowLauncher();
                    });
                    speech.SetInputToDefaultAudioDevice();
                    speech.RecognizeAsync(RecognizeMode.Multiple);
                }
                catch (Exception ex) { speech?.Dispose(); speech = null; Warnings.Add(ex.Message); }
            }
        }
        if (Settings.Bool("WatchForDesktopLinks", true))
        {
            foreach (var path in new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) }.Distinct())
            {
                if (!Directory.Exists(path)) continue;
                var watcher = new FileSystemWatcher(path) { NotifyFilter = NotifyFilters.FileName };
                watcher.Created += (_, e) => QueueDesktopFile(e.FullPath);
                watcher.Renamed += (_, e) => QueueDesktopFile(e.FullPath);
                watcher.EnableRaisingEvents = true;
                watchers.Add(watcher);
            }
        }
    }

    private void QueueDesktopFile(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is not (".lnk" or ".url")) return;
        window.DispatcherQueue.TryEnqueue(async () =>
        {
            if (!pendingDesktopFiles.Add(path)) return;
            try
            {
                await Task.Delay(600);
                if (disposed || !File.Exists(path)) return;
                var item = store.AddPath(path);
                if (item == null) return;
                launcher.SaveAndRefresh();
                // Delete only after the shortcut has been copied and the item list saved.
                if (Settings.Bool("DeleteDesktopLinksAfterAdding") && Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase)) File.Delete(path);
            }
            catch (Exception ex) { logger.LogError(ex, "Windows integration failed"); launcher.Status = ex.Message; }
            finally { pendingDesktopFiles.Remove(path); }
        });
    }

    public static uint KeyCode(string name)
    {
        if (name.Length == 1 && char.IsLetterOrDigit(name[0])) return char.ToUpperInvariant(name[0]);
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) return name[1];
        if (name.StartsWith('F') && int.TryParse(name.AsSpan(1), out var fn) && fn is >= 1 and <= 24) return (uint)(111 + fn);
        return name switch { "Tab" => 9, "Space" => 32, "Return" or "Enter" => 13, "Escape" => 27, "Home" => 36, "End" => 35, "Insert" => 45, "Delete" => 46, "PageUp" or "Prior" => 33, "PageDown" or "Next" => 34, "Left" => 37, "Up" => 38, "Right" => 39, "Down" => 40, "Back" => 8, "Oem3" => 192, _ => Enum.TryParse<Windows.System.VirtualKey>(name, out var key) ? (uint)key : 0 };
    }

    private nint WindowProcedure(nint handle, uint message, nuint wparam, nint lparam, nuint id, nuint data)
    {
        try
        {
            if (message == 0x312 && (int)wparam == HotkeyId) { window.ToggleLauncher(); return 0; }
            if (message == TrayMessage)
            {
                if ((uint)lparam == 0x202) window.ToggleLauncher();
                else if ((uint)lparam == 0x205) TrayMenu();
                return 0;
            }
            if (message == taskbarCreated && !options.SmokeMode) NativeMethods.Shell_NotifyIcon(0, ref tray);
            if (message is 0x7e or 0x2e0) window.DispatcherQueue.TryEnqueue(window.PositionWindow);
            if (message == 0x1a) window.DispatcherQueue.TryEnqueue(window.UpdateBackground);
        }
        catch (Exception ex) { logger.LogError(ex, "Windows integration failed"); }
        return NativeMethods.DefSubclassProc(handle, message, wparam, lparam);
    }

    private void TrayMenu()
    {
        var menu = NativeMethods.CreatePopupMenu();
        try
        {
            NativeMethods.AppendMenu(menu, 0, 1, text.T("Open WinLaunch", "Открыть WinLaunch"));
            NativeMethods.AppendMenu(menu, 0, 2, text.T("Settings", "Настройки"));
            NativeMethods.AppendMenu(menu, 0, 3, text.T("Exit", "Выход"));
            NativeMethods.GetCursorPos(out var point);
            NativeMethods.SetForegroundWindow(hwnd);
            switch (NativeMethods.TrackPopupMenu(menu, 0x182, point.X, point.Y, 0, hwnd, 0))
            {
                case 1: window.ShowLauncher(); break;
                case 2: window.ShowLauncher(); launcher.SettingsCommand.Execute(null); break;
                case 3: context.Quit(); break;
            }
        }
        finally { NativeMethods.DestroyMenu(menu); }
    }

    private nint KeyboardProcedure(int code, nuint message, nint data)
    {
        if (code < 0) return NativeMethods.CallNextHookEx(0, code, message, data);
        try
        {
            var key = Marshal.PtrToStructure<NativeMethods.KeyboardData>(data);
            if ((key.Flags & 0x10) != 0) return NativeMethods.CallNextHookEx(0, code, message, data);
            var down = message is 0x100 or 0x104;
            var up = message is 0x101 or 0x105;
            if (window.DialogOpen) return NativeMethods.CallNextHookEx(0, code, message, data);
            if (Settings.Bool("WindowsKeyActivationEnabled"))
            {
                if (key.Key is 0x5b or 0x5c)
                {
                    if (down) { if (winKey == 0) { winKey = key.Key; winChord = false; } return 1; }
                    if (up)
                    {
                        var chord = winChord;
                        winKey = 0; winChord = false;
                        if (!chord) { window.DispatcherQueue.TryEnqueue(window.ToggleLauncher); return 1; }
                    }
                }
                else if (down && winKey != 0 && !winChord)
                {
                    winChord = true;
                    NativeMethods.keybd_event((byte)winKey, 0, 0, 0);
                }
            }
            var modifier = key.Key is 0x11 or 0xa2 or 0xa3 ? 0x11u : key.Key is 0x12 or 0xa4 or 0xa5 ? 0x12u : 0u;
            if (down && pressedKeys.Add(key.Key))
            {
                pendingModifier = modifier != 0 && pressedKeys.Count == 1 ? modifier : 0;
                if (modifier == 0) taps.Clear();
            }
            if (up)
            {
                pressedKeys.Remove(key.Key);
                if (modifier != 0 && pendingModifier == modifier)
                {
                    var now = Environment.TickCount64;
                    if (taps.TryGetValue(modifier, out var last) && now - last < 400 && Settings.Bool(modifier == 0x11 ? "DoubleTapCtrlActivationEnabled" : "DoubleTapAltActivationEnabled"))
                    { window.DispatcherQueue.TryEnqueue(window.ToggleLauncher); taps.Remove(modifier); }
                    else taps[modifier] = now;
                }
                pendingModifier = 0;
            }
        }
        catch (Exception ex) { logger.LogError(ex, "Windows integration failed"); }
        return NativeMethods.CallNextHookEx(0, code, message, data);
    }

    private nint MouseProcedure(int code, nuint message, nint data)
    {
        if (code >= 0 && message == 0x208 && !window.DialogOpen)
        {
            var now = Environment.TickCount64;
            var mode = Settings.Text("MiddleMouseActivation", "DoubleClicked");
            if (mode == "Clicked" || mode == "DoubleClicked" && now - lastMiddleClick <= NativeMethods.GetDoubleClickTime())
            { lastMiddleClick = 0; window.DispatcherQueue.TryEnqueue(window.ToggleLauncher); }
            else lastMiddleClick = now;
        }
        return NativeMethods.CallNextHookEx(0, code, message, data);
    }

    private void Tick()
    {
        if (options.PreviewMode || options.SmokeMode || window.DialogOpen) return;
        if (Settings.Bool("DeskMode"))
        {
            NativeMethods.SetWindowPos(hwnd, 1, 0, 0, 0, 0, 0x13);
            return;
        }
        if (!Settings.Bool("HotCornersEnabled", true)) return;
        NativeMethods.GetCursorPos(out var point);
        var corner = "";
        foreach (var monitor in NativeMethods.Monitors())
        {
            var r = monitor.Monitor;
            if (Math.Abs(point.X - r.Left) <= 1 && Math.Abs(point.Y - r.Top) <= 1 && Settings.Bool("HotTopLeft", true)) corner = monitor.Device + "TL";
            if (Math.Abs(point.X - (r.Right - 1)) <= 1 && Math.Abs(point.Y - r.Top) <= 1 && Settings.Bool("HotTopRight")) corner = monitor.Device + "TR";
            if (Math.Abs(point.X - r.Left) <= 1 && Math.Abs(point.Y - (r.Bottom - 1)) <= 1 && Settings.Bool("HotBottomLeft")) corner = monitor.Device + "BL";
            if (Math.Abs(point.X - (r.Right - 1)) <= 1 && Math.Abs(point.Y - (r.Bottom - 1)) <= 1 && Settings.Bool("HotBottomRight")) corner = monitor.Device + "BR";
        }
        if (corner != currentCorner) { currentCorner = corner; cornerEntered = Environment.TickCount64; cornerTriggered = false; }
        if (corner.Length > 0 && !cornerTriggered && Environment.TickCount64 - cornerEntered >= Settings.Number("HotCornerDelay", 0) * 1000)
        { cornerTriggered = true; window.ToggleLauncher(); }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        timer?.Stop();
        NativeMethods.UnregisterHotKey(hwnd, HotkeyId);
        if (keyboardHook != 0) NativeMethods.UnhookWindowsHookEx(keyboardHook);
        if (mouseHook != 0) NativeMethods.UnhookWindowsHookEx(mouseHook);
        if (winChord && winKey != 0) NativeMethods.keybd_event((byte)winKey, 0, 2, 0);
        speech?.Dispose();
        foreach (var watcher in watchers) watcher.Dispose();
        NativeMethods.Shell_NotifyIcon(2, ref tray);
        if (icon != 0) NativeMethods.DestroyIcon(icon);
        NativeMethods.RemoveWindowSubclass(hwnd, subclass, 1);
    }
}
