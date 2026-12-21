using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Data;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class InputViewModel(string title, string label, string initialValue, LocalizationService text) : ObservableObject
{
    private string value = initialValue;
    public string Title { get; } = title;
    public string Label { get; } = label;
    public string Value { get => value; set => SetProperty(ref this.value, value); }
    public LocalizationService Text { get; } = text;
}
