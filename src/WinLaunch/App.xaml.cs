using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WinLaunch.Bootstrap;
using WinLaunch.Configuration;
using WinLaunch.Diagnostics;

namespace WinLaunch;

public partial class App : Application
{
    private Mutex? instance;
    private IHost? host;
    private MainWindow? main;
    private ILogger<App>? logger;
    private bool quitting;
    private readonly CancellationTokenSource shutdown = new();

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            logger?.LogCritical(e.Exception, "Unhandled UI exception");
            NativeMethods.MessageBox(0, e.Exception.Message, "WinLaunch", 0x10);
        };
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var options = AppOptions.Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());
            var identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(options.DataDirectory.ToUpperInvariant())))[..20];
            var pipeName = "WinLaunch.WinUI." + identity;
            instance = new Mutex(true, "Local\\" + pipeName, out var first);
            if (!first)
            {
                using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out);
                pipe.Connect(5000);
                using var writer = new StreamWriter(pipe);
                writer.WriteLine(JsonSerializer.Serialize(options.Arguments));
                Exit(); return;
            }
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { Args = [], ContentRootPath = AppContext.BaseDirectory });
            builder.Logging.ClearProviders().AddProvider(new FileLoggerProvider(options.DataDirectory));
            builder.Services.AddWinLaunch(options);
            builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
            host = builder.Build();
            await host.StartAsync();
            logger = host.Services.GetRequiredService<ILogger<App>>();
            var context = host.Services.GetRequiredService<WindowContext>();
            context.ExitRequested += (_, _) => Quit();
            main = host.Services.GetRequiredService<MainWindow>();
            main.Activate(); main.Start(options.Arguments);
            _ = ListenAsync(pipeName);
        }
        catch (Exception ex)
        {
            logger?.LogCritical(ex, "Application startup failed");
            NativeMethods.MessageBox(0, ex.Message, "WinLaunch", 0x10);
            Environment.ExitCode = 1; Exit();
        }
    }

    private async Task ListenAsync(string name)
    {
        while (!shutdown.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(shutdown.Token);
                using var reader = new StreamReader(pipe);
                var message = await reader.ReadLineAsync(shutdown.Token);
                var args = JsonSerializer.Deserialize<string[]>(message ?? "[]") ?? [];
                main?.DispatcherQueue.TryEnqueue(() => main.HandleArguments(args));
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { logger?.LogError(ex, "Single-instance activation failed"); }
        }
    }

    private async void Quit()
    {
        if (quitting) return;
        quitting = true;
        shutdown.Cancel();
        main?.Dispose();
        if (host != null) { await host.StopAsync(TimeSpan.FromSeconds(2)); host.Dispose(); }
        instance?.ReleaseMutex(); instance?.Dispose();
        main?.Close(); Exit();
    }
}
