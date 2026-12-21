namespace WinLaunch.ViewModels;

public sealed partial class SettingsViewModel
{
    public bool OpenOnActiveDesktop { get => settings.Bool("OpenOnActiveDesktop", true); set => SetValue(settings, "OpenOnActiveDesktop", value); }
    public bool FillScreen { get => settings.Bool("FillScreen", false); set => SetValue(settings, "FillScreen", value); }
    public bool DeskMode { get => settings.Bool("DeskMode", false); set => SetValue(settings, "DeskMode", value); }
    public bool BlockOnFullscreen { get => settings.Bool("BlockOnFullscreen", true); set => SetValue(settings, "BlockOnFullscreen", value); }
    public bool SortItemsAlphabetically { get => settings.Bool("SortItemsAlphabetically", false); set => SetValue(settings, "SortItemsAlphabetically", value); }
    public bool SortFoldersFirst { get => settings.Bool("SortFoldersFirst", false); set => SetValue(settings, "SortFoldersFirst", value); }
    public bool SortFolderContentsOnly { get => settings.Bool("SortFolderContentsOnly", false); set => SetValue(settings, "SortFolderContentsOnly", value); }
    public bool FreeItemPlacement { get => settings.Bool("FreeItemPlacement", false); set => SetValue(settings, "FreeItemPlacement", value); }
    public bool TabletMode { get => settings.Bool("TabletMode", false); set => SetValue(settings, "TabletMode", value); }
    public bool WatchForDesktopLinks { get => settings.Bool("WatchForDesktopLinks", true); set => SetValue(settings, "WatchForDesktopLinks", value); }
    public bool DeleteDesktopLinksAfterAdding { get => settings.Bool("DeleteDesktopLinksAfterAdding", false); set => SetValue(settings, "DeleteDesktopLinksAfterAdding", value); }
    public bool HotKeyEnabled { get => settings.Bool("HotKeyEnabled", true); set => SetValue(settings, "HotKeyEnabled", value); }
    public bool HotAlt { get => settings.Bool("HotAlt", false); set => SetValue(settings, "HotAlt", value); }
    public bool HotControl { get => settings.Bool("HotControl", false); set => SetValue(settings, "HotControl", value); }
    public bool HotShift { get => settings.Bool("HotShift", true); set => SetValue(settings, "HotShift", value); }
    public bool HotWin { get => settings.Bool("HotWin", false); set => SetValue(settings, "HotWin", value); }
    public bool WindowsKeyActivationEnabled { get => settings.Bool("WindowsKeyActivationEnabled", false); set => SetValue(settings, "WindowsKeyActivationEnabled", value); }
    public bool DoubleTapCtrlActivationEnabled { get => settings.Bool("DoubleTapCtrlActivationEnabled", false); set => SetValue(settings, "DoubleTapCtrlActivationEnabled", value); }
    public bool DoubleTapAltActivationEnabled { get => settings.Bool("DoubleTapAltActivationEnabled", false); set => SetValue(settings, "DoubleTapAltActivationEnabled", value); }
    public bool HotCornersEnabled { get => settings.Bool("HotCornersEnabled", true); set => SetValue(settings, "HotCornersEnabled", value); }
    public bool HotTopLeft { get => settings.Bool("HotTopLeft", true); set => SetValue(settings, "HotTopLeft", value); }
    public bool HotTopRight { get => settings.Bool("HotTopRight", false); set => SetValue(settings, "HotTopRight", value); }
    public bool HotBottomLeft { get => settings.Bool("HotBottomLeft", false); set => SetValue(settings, "HotBottomLeft", value); }
    public bool HotBottomRight { get => settings.Bool("HotBottomRight", false); set => SetValue(settings, "HotBottomRight", value); }
    public bool VoiceActivation { get => settings.Bool("VoiceActivation", false); set => SetValue(settings, "VoiceActivation", value); }
    public bool ShowItemIconText { get => settings.Bool("ShowItemIconText", true); set => SetValue(settings, "ShowItemIconText", value); }
    public bool ShowFolderIconText { get => settings.Bool("ShowFolderIconText", true); set => SetValue(settings, "ShowFolderIconText", value); }
    public bool ExtensionIconVisible { get => settings.Bool("ExtensionIconVisible", true); set => SetValue(settings, "ExtensionIconVisible", value); }
    public bool SearchBarVisible { get => settings.Bool("SearchBarVisible", true); set => SetValue(settings, "SearchBarVisible", value); }
    public bool PageIndicatorsVisible { get => settings.Bool("PageIndicatorsVisible", true); set => SetValue(settings, "PageIndicatorsVisible", value); }
    public bool UseAcrylic { get => theme.Bool("UseAcrylic", false); set => SetValue(theme, "UseAcrylic", value); }
    public bool UseAeroBlur { get => theme.Bool("UseAeroBlur", false); set => SetValue(theme, "UseAeroBlur", value); }
    public bool UseCustomBackground { get => theme.Bool("UseCustomBackground", false); set => SetValue(theme, "UseCustomBackground", value); }
    public double HotCornerDelay { get => Math.Clamp(settings.Number("HotCornerDelay", 0), 0, 3); set { if (double.IsFinite(value)) SetValue(settings, "HotCornerDelay", Math.Clamp(value, 0, 3)); } }
    public double Columns { get => Math.Clamp(settings.Number("Columns", 8), 2, 16); set { if (double.IsFinite(value)) SetValue(settings, "Columns", Math.Clamp(Math.Round(value), 2, 16)); } }
    public double Rows { get => Math.Clamp(settings.Number("Rows", 5), 1, 12); set { if (double.IsFinite(value)) SetValue(settings, "Rows", Math.Clamp(Math.Round(value), 1, 12)); } }
    public double FolderColumns { get => Math.Clamp(settings.Number("FolderColumns", 8), 2, 16); set { if (double.IsFinite(value)) SetValue(settings, "FolderColumns", Math.Clamp(Math.Round(value), 2, 16)); } }
    public double FolderRows { get => Math.Clamp(settings.Number("FolderRows", 5), 1, 12); set { if (double.IsFinite(value)) SetValue(settings, "FolderRows", Math.Clamp(Math.Round(value), 1, 12)); } }
    public double IconSize { get => Math.Clamp(settings.Number("IconSize", 1.4), 0.5, 2.2); set { if (double.IsFinite(value)) SetValue(settings, "IconSize", Math.Clamp(value, 0.5, 2.2)); } }
    public double IconShadowOpacity { get => Math.Clamp(theme.Number("IconShadowOpacity", 1), 0, 1); set { if (double.IsFinite(value)) SetValue(theme, "IconShadowOpacity", Math.Clamp(value, 0, 1)); } }
    public double BackgroundTransparency { get => Math.Clamp(theme.Number("BackgroundTransparency", 0.8), 0, 1); set { if (double.IsFinite(value)) SetValue(theme, "BackgroundTransparency", Math.Clamp(value, 0, 1)); } }
    public double BackgroundBlurRadius { get => Math.Clamp(theme.Number("BackgroundBlurRadius", 0.5), 0, 1); set { if (double.IsFinite(value)) SetValue(theme, "BackgroundBlurRadius", Math.Clamp(value, 0, 1)); } }
    public int ScreenIndex { get => Math.Clamp(settings.Int("ScreenIndex", 0), 0, Math.Max(0, Monitors.Count - 1)); set => SetValue(settings, "ScreenIndex", value); }
    public string HotKeyExtend { get => settings.Text("HotKeyExtend", "Tab"); set => SetValue(settings, "HotKeyExtend", value); }
    public int LanguageIndex { get => settings.Text("SelectedLanguage", "en-US").StartsWith("ru") ? 1 : 0; set => SetValue(settings, "SelectedLanguage", value == 1 ? "ru-RU" : "en-US"); }
    public int MouseIndex { get => settings.Text("MiddleMouseActivation", "DoubleClicked") switch { "Clicked" => 1, "DoubleClicked" => 2, _ => 0 }; set => SetValue(settings, "MiddleMouseActivation", value switch { 1 => "Clicked", 2 => "DoubleClicked", _ => "Nothing" }); }
    public Windows.UI.Color IconTextColor { get => GetColor("IconTextColor", 0xffffffff); set => SetColor("IconTextColor", value); }
    public Windows.UI.Color IconTextShadowColor { get => GetColor("IconTextShadowColor", 0xff000000); set => SetColor("IconTextShadowColor", value); }
}
