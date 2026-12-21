using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Data;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class FolderChoiceViewModel(LocalizationService text, IReadOnlyList<FolderOption> choices) : ObservableObject
{
    private FolderOption? selected = choices.FirstOrDefault();
    public LocalizationService Text { get; } = text;
    public IReadOnlyList<FolderOption> Choices { get; } = choices;
    public FolderOption? Selected { get => selected; set => SetProperty(ref selected, value); }
}
