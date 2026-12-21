using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class LauncherItemViewModel : ObservableObject
{
    private ImageSource? icon, preview1, preview2, preview3, preview4;
    public LauncherItem? Model { get; }
    public int Slot { get; }
    public bool HasItem => Model != null;
    public string Name => Model?.Name ?? "";
    public string Tooltip => string.IsNullOrEmpty(Model?.Notes) ? Name : Name + "\n" + Model.Notes;
    public string Glyph => Model?.IsFolder == true ? "\uE8B7" : Model?.Application.StartsWith("http", StringComparison.OrdinalIgnoreCase) == true ? "\uE774" : "\uE8A5";
    public string AutomationId => Model == null ? "EmptySlot_" + Slot : "Item_" + Model.Id.ToString("N");
    public bool ShowPreview { get; }
    public bool ShowIconFallback => HasItem && !ShowPreview && Icon == null;
    public bool ShowPreview1Fallback => Model?.Items.Count > 0 && Preview1 == null;
    public bool ShowPreview2Fallback => Model?.Items.Count > 1 && Preview2 == null;
    public bool ShowPreview3Fallback => Model?.Items.Count > 2 && Preview3 == null;
    public bool ShowPreview4Fallback => Model?.Items.Count > 3 && Preview4 == null;
    public bool ShowLabel { get; }
    public double IconSize { get; }
    public Windows.UI.Color LabelColor { get; }
    public Windows.UI.Color ShadowColor { get; }
    public float ShadowOpacity { get; }
    public LocalizationService Text { get; }
    public ImageSource? Icon { get => icon; private set => SetImage(ref icon, value, nameof(Icon), nameof(ShowIconFallback)); }
    public ImageSource? Preview1 { get => preview1; private set => SetImage(ref preview1, value, nameof(Preview1), nameof(ShowPreview1Fallback)); }
    public ImageSource? Preview2 { get => preview2; private set => SetImage(ref preview2, value, nameof(Preview2), nameof(ShowPreview2Fallback)); }
    public ImageSource? Preview3 { get => preview3; private set => SetImage(ref preview3, value, nameof(Preview3), nameof(ShowPreview3Fallback)); }
    public ImageSource? Preview4 { get => preview4; private set => SetImage(ref preview4, value, nameof(Preview4), nameof(ShowPreview4Fallback)); }
    public IAsyncRelayCommand OpenCommand { get; }
    public IAsyncRelayCommand RunElevatedCommand { get; }
    public IAsyncRelayCommand EditCommand { get; }
    public IAsyncRelayCommand MoveCommand { get; }
    public IAsyncRelayCommand NewFolderCommand { get; }
    public IAsyncRelayCommand RemoveCommand { get; }
    public IRelayCommand NextPageCommand { get; }
    public IRelayCommand PreviousPageCommand { get; }

    public LauncherItemViewModel(LauncherItem? model, int slot, LauncherViewModel owner, LauncherStore store, IIconService icons, LocalizationService text)
    {
        Model = model; Slot = slot; Text = text; IconSize = owner.IconSize;
        ShowPreview = model?.IsFolder == true && model.ShowMiniatures && store.ResolveIcon(model) == null && model.Items.Count > 0;
        ShowLabel = model != null && store.Settings.Bool(model.IsFolder ? "ShowFolderIconText" : "ShowItemIconText", true);
        LabelColor = ToColor(store.Theme.Color("IconTextColor", 0xffffffff));
        ShadowColor = ToColor(store.Theme.Color("IconTextShadowColor", 0xff000000));
        ShadowOpacity = (float)Math.Clamp(store.Theme.Number("IconShadowOpacity", 1), 0, 1);
        OpenCommand = new AsyncRelayCommand(() => owner.SafeAsync(() => owner.OpenAsync(model)), () => HasItem);
        RunElevatedCommand = new AsyncRelayCommand(() => owner.SafeAsync(() => owner.OpenAsync(model, true)), () => model is { IsFolder: false });
        EditCommand = new AsyncRelayCommand(() => owner.SafeAsync(() => owner.EditAsync(model!)), () => HasItem);
        MoveCommand = new AsyncRelayCommand(() => owner.SafeAsync(() => owner.MoveAsync(model!)), () => HasItem);
        NewFolderCommand = new AsyncRelayCommand(() => owner.SafeAsync(() => owner.NewFolderAsync(model)), () => HasItem);
        RemoveCommand = new AsyncRelayCommand(() => owner.SafeAsync(() => owner.RemoveAsync(model!)), () => HasItem);
        NextPageCommand = new RelayCommand(() => owner.MovePage(model!, 1), () => HasItem);
        PreviousPageCommand = new RelayCommand(() => owner.MovePage(model!, -1), () => model?.Page > 0);
        if (model != null) _ = LoadIconsAsync(icons);
    }

    private void SetImage(ref ImageSource? field, ImageSource? value, string propertyName, string fallbackPropertyName)
    {
        if (SetProperty(ref field, value, propertyName)) OnPropertyChanged(fallbackPropertyName);
    }

    private async Task LoadIconsAsync(IIconService service)
    {
        Icon = await service.LoadAsync(Model!);
        if (!ShowPreview) return;
        var children = Model!.Items;
        if (children.Count > 0) Preview1 = await service.LoadAsync(children[0]);
        if (children.Count > 1) Preview2 = await service.LoadAsync(children[1]);
        if (children.Count > 2) Preview3 = await service.LoadAsync(children[2]);
        if (children.Count > 3) Preview4 = await service.LoadAsync(children[3]);
    }

    public static Windows.UI.Color ToColor(uint argb) => Windows.UI.Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
}
