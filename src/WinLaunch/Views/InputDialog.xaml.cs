using Microsoft.UI.Xaml.Controls;
using WinLaunch.ViewModels;

namespace WinLaunch.Views;

public sealed partial class InputDialog : ContentDialog
{
    public InputViewModel ViewModel { get; }
    public InputDialog(InputViewModel viewModel) { ViewModel = viewModel; InitializeComponent(); DataContext = viewModel; }
    private void ConfirmClicked(ContentDialog sender, ContentDialogButtonClickEventArgs args) => args.Cancel = string.IsNullOrWhiteSpace(ViewModel.Value);
}
