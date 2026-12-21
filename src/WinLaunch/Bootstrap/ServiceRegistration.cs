using Microsoft.Extensions.DependencyInjection;
using WinLaunch.Configuration;
using WinLaunch.ViewModels;

namespace WinLaunch.Bootstrap;

public static class ServiceRegistration
{
    public static IServiceCollection AddWinLaunch(this IServiceCollection services, AppOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton(_ => new LauncherStore(options.DataDirectory));
        services.AddSingleton<LocalizationService>();
        services.AddSingleton<WindowContext>();
        services.AddSingleton<ILauncherWindow>(provider => provider.GetRequiredService<WindowContext>());
        services.AddSingleton<IFilePickerService, FilePickerService>();
        services.AddSingleton<ILauncherShell, LauncherShell>();
        services.AddSingleton<IIconService, IconService>();
        services.AddSingleton<IBackgroundService, BackgroundService>();
        services.AddSingleton<IWindowsSettings, WindowsSettings>();
        services.AddSingleton<ILauncherDialogs, DialogService>();
        services.AddSingleton<DialogFactory>();
        services.AddSingleton<LauncherViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddSingleton<Func<SettingsViewModel>>(provider => () => provider.GetRequiredService<SettingsViewModel>());
        services.AddSingleton<WindowsIntegration>();
        services.AddSingleton<MainWindow>();
        return services;
    }
}
