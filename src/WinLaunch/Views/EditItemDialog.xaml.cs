using Microsoft.UI.Xaml.Controls;
using WinLaunch.ViewModels;

namespace WinLaunch.Views;

public sealed partial class EditItemDialog : ContentDialog
{
    public EditItemViewModel ViewModel { get; }
    public EditItemDialog(EditItemViewModel viewModel)
    { ViewModel = viewModel; InitializeComponent(); DataContext = viewModel; }
    private void SaveClicked(ContentDialog sender, ContentDialogButtonClickEventArgs args) => args.Cancel = !ViewModel.Validate();
}
