using Avalonia;
using System;

namespace SmartMeter.Client;


/// Desktop application entry point. This class initializes Avalonia before application startup.

sealed class Program
{
    // Initialization code. 
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Avalonia configuration
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
