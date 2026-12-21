using Microsoft.UI.Xaml.Controls;
using WinLaunch.ViewModels;

namespace WinLaunch.Views;

public sealed partial class LinkDialog : ContentDialog
{
    public LinkViewModel ViewModel { get; }
    public LinkDialog(LinkViewModel viewModel) { ViewModel = viewModel; InitializeComponent(); DataContext = viewModel; }
    private void AddClicked(ContentDialog sender, ContentDialogButtonClickEventArgs args) => args.Cancel = !ViewModel.Validate();
}
