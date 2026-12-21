using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Data;

namespace WinLaunch.ViewModels;

[Bindable]
public sealed class FolderOption(LauncherItem model)
{
    public LauncherItem Model { get; } = model;
    public string Name => Model.Name;
}
