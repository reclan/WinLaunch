using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinLaunch.ViewModels;

namespace WinLaunch.Views;

public sealed partial class SettingsDialog : ContentDialog
{
    public SettingsViewModel ViewModel { get; }
    public SettingsDialog(SettingsViewModel viewModel, WindowContext context)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Navigation.Width = Math.Clamp(context.XamlRoot.Size.Width - 120, 460, 900);
        Navigation.Height = Math.Clamp(context.XamlRoot.Size.Height - 220, 200, 540);
        Navigation.SelectedItem = GeneralItem;
    }
    private void SaveClicked(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    { ViewModel.SaveCommand.Execute(null); args.Cancel = !ViewModel.Saved; }
    private void SectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (GeneralPage == null) return;
        var tag = (args.SelectedItem as NavigationViewItem)?.Tag as string;
        GeneralPage.Visibility = tag == "General" ? Visibility.Visible : Visibility.Collapsed;
        ActivationPage.Visibility = tag == "Activation" ? Visibility.Visible : Visibility.Collapsed;
        AppearancePage.Visibility = tag == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        AboutPage.Visibility = tag == "About" ? Visibility.Visible : Visibility.Collapsed;
    }
}
