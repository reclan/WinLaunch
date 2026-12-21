using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Data;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class LinkViewModel(LocalizationService text) : ObservableObject
{
    private string name = "", address = "", error = "";
    public LocalizationService Text { get; } = text;
    public string Name { get => name; set => SetProperty(ref name, value); }
    public string Address { get => address; set => SetProperty(ref address, value); }
    public string Error { get => error; private set => SetProperty(ref error, value); }
    public bool Validate()
    {
        var valid = Uri.TryCreate(Address.Trim(), UriKind.Absolute, out var uri) && uri.Scheme.Length > 0;
        Error = valid ? "" : Text.T("Enter an absolute address, for example https://example.com.", "Введите полный адрес, например https://example.com.");
        return valid;
    }
}
