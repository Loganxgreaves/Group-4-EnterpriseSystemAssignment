using System.Text.Json;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SmartMeter.Client.Composition;
using SmartMeter.Client.ViewModels;
using SmartMeter.Client.Views;
using SmartMeter.Client.Threading;

namespace SmartMeter.Client;


/// Configures Avalonia startup, creates the meter host, and shuts down meter sessions on exit.

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            MainViewModel viewModel;
            ClientHost? host = null;
            try
            {
                host = ClientApplication.CreateHost(desktop.Args ?? []);
                viewModel = new MainViewModel(host.Runners, new AvaloniaUiDispatcher());
            }
            catch (Exception exception) when (
                exception is ArgumentException or IOException or InvalidOperationException or JsonException)
            {
                viewModel = new MainViewModel([], new AvaloniaUiDispatcher(), exception.Message);
            }

            desktop.MainWindow = new MainWindow
            {
                DataContext = viewModel,
            };
            _ = viewModel.StartAsync();
            if (host is not null)
            {
                desktop.Exit += async (_, _) =>
                {
                    await viewModel.StopAsync();
                    await host.DisposeAsync();
                };
            }
        }

        base.OnFrameworkInitializationCompleted();
    }
}