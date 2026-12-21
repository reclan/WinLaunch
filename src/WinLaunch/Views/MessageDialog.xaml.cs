using Microsoft.UI.Xaml.Controls;
using WinLaunch.ViewModels;

namespace WinLaunch.Views;

public sealed partial class MessageDialog : ContentDialog
{
    public MessageDialog(MessageViewModel viewModel) { InitializeComponent(); DataContext = viewModel; }
}
