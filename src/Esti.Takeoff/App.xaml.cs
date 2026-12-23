using Esti.Infrastructure;
using Microsoft.UI.Xaml;

namespace Esti.Takeoff;

public partial class App : Microsoft.UI.Xaml.Application
{
    private MainWindow? window;

    internal static DiagnosticLog Log { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Esti Takeoff Data", "logs"));

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, args) =>
        {
            Log.Error("unhandled", args.Exception);
            if (window is null) return;
            args.Handled = true;
            window.Report(args.Exception.Message);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
        if (Environment.GetCommandLineArgs() is [_, var file] && File.Exists(file)) window.OpenWhenReady(file);
    }
}
