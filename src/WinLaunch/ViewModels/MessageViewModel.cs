using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Data;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class MessageViewModel(string title, string message, string confirm, string close)
{
    public string Title { get; } = title;
    public string Message { get; } = message;
    public string Confirm { get; } = confirm;
    public string Close { get; } = close;
}
