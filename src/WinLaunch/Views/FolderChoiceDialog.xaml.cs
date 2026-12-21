using Microsoft.UI.Xaml.Controls;
using WinLaunch.ViewModels;

namespace WinLaunch.Views;

public sealed partial class FolderChoiceDialog : ContentDialog
{
    public FolderChoiceViewModel ViewModel { get; }
    public FolderChoiceDialog(FolderChoiceViewModel viewModel) { ViewModel = viewModel; InitializeComponent(); DataContext = viewModel; }
    private void ConfirmClicked(ContentDialog sender, ContentDialogButtonClickEventArgs args) => args.Cancel = ViewModel.Selected == null;
}
