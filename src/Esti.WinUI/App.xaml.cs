using Esti.Infrastructure;
using Microsoft.UI.Xaml;

namespace Esti.WinUI;

public partial class App : Microsoft.UI.Xaml.Application
{
    private ProjectWindow? window;

    /// <summary>The app's local diagnostic log, in the same data folder as preferences and office records.</summary>
    internal static DiagnosticLog Log { get; } = new(Path.Combine(ProjectWindow.DataFolder(), "logs"));

    public App()
    {
#if ESTI_ESTIMATE_UI_SMOKE
        try { InitializeComponent(); }
        catch (Exception error)
        {
            if (Environment.GetEnvironmentVariable("ESTI_ESTIMATE_UI_SMOKE_OUTPUT") is { Length: > 0 } report)
                File.WriteAllText(report, "FAIL during App.InitializeComponent: " + error);
            throw;
        }
#else
        InitializeComponent();
#endif
        // Record unexpected failures instead of closing without a trace. UI-thread failures are reported and
        // ESTI keeps running, because workbook writes are transactional and the unsaved editor stays on screen.
        UnhandledException += (_, args) =>
        {
            Log.Error("unhandled", args.Exception);
            if (window is not null)
            {
                args.Handled = true;
                window.ReportFailure(args.Exception);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("unobserved-task", args.Exception);
            args.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception error) Log.Error("fatal", error);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Log.Info("app", $"Start {typeof(App).Assembly.GetName().Version} on {Environment.OSVersion.VersionString}");
        window = new ProjectWindow();
        window.Activate();
        Log.Timing("startup window", clock.Elapsed);
#if ESTI_ESTIMATE_UI_SMOKE
        if (Environment.GetEnvironmentVariable("ESTI_ESTIMATE_UI_SMOKE_OUTPUT") is { Length: > 0 } output)
            _ = window.RunEstimateUiSmoke(output);
#endif
    }
}
