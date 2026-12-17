using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;

namespace Esti.WinUI;

public partial class App : Microsoft.UI.Xaml.Application
{
    private ProjectWindow? window;
    private CalculatorWindow? calculator;
    private Window? zoning;

    /// <summary>The app's local diagnostic log, in the same data folder as preferences and office records.</summary>
    internal static DiagnosticLog Log { get; } = new(Path.Combine(ProjectWindow.DataFolder(), "logs"));

    public App()
    {
        InitializeComponent();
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
        var commandLine = Environment.GetCommandLineArgs();
        if (commandLine is [_, "--zoning"] || File.Exists(Path.Combine(AppContext.BaseDirectory, "zoning.mode")))
        {
            zoning = new ZoningCalculatorWindow();
            zoning.Closed += (_, _) => Exit();
            zoning.Activate();
            return;
        }

        if (commandLine is [_, "--karnataka-zoning"] || File.Exists(Path.Combine(AppContext.BaseDirectory, "karnataka-zoning.mode")))
        {
            zoning = new KarnatakaZoningWindow();
            zoning.Closed += (_, _) => Exit();
            zoning.Activate();
            return;
        }

        var regional = commandLine is [_, "--belagavi-zoning"] || File.Exists(Path.Combine(AppContext.BaseDirectory, "belagavi-zoning.mode"))
            ? RegionalPlanningArea.Belagavi : commandLine is [_, "--hubballi-zoning"] ||
                File.Exists(Path.Combine(AppContext.BaseDirectory, "hubballi-zoning.mode"))
                ? RegionalPlanningArea.HubballiDharwad : (RegionalPlanningArea?)null;
        if (regional is { } city)
        {
            zoning = new RegionalZoningWindow(city);
            zoning.Closed += (_, _) => Exit();
            zoning.Activate();
            return;
        }

        if (commandLine is [_, "--bbmp-zoning"] || File.Exists(Path.Combine(AppContext.BaseDirectory, "bbmp-zoning.mode")))
        {
            zoning = new BengaluruZoningWindow();
            zoning.Closed += (_, _) => Exit();
            zoning.Activate();
            return;
        }

        if (commandLine is [_, "--hampi-zoning"] || File.Exists(Path.Combine(AppContext.BaseDirectory, "hampi-zoning.mode")))
        {
            zoning = new HampiZoningWindow();
            zoning.Closed += (_, _) => Exit();
            zoning.Activate();
            return;
        }

        if (commandLine is [_, "--hospet-zoning"] || File.Exists(Path.Combine(AppContext.BaseDirectory, "hospet-zoning.mode")))
        {
            zoning = new HospetZoningWindow();
            zoning.Closed += (_, _) => Exit();
            zoning.Activate();
            return;
        }

        if (commandLine is [_, "--calculator"] || File.Exists(Path.Combine(AppContext.BaseDirectory, "archi-calc.mode")))
        {
            calculator = new CalculatorWindow();
            calculator.Closed += (_, _) => Exit();
            calculator.Activate();
            return;
        }

        var clock = System.Diagnostics.Stopwatch.StartNew();
        Log.Info("app", $"Start {typeof(App).Assembly.GetName().Version} on {Environment.OSVersion.VersionString}");
        window = new ProjectWindow();
        window.Activate();
        if (Environment.GetCommandLineArgs() is [_, var workbook] &&
            string.Equals(Path.GetExtension(workbook), ".esti", StringComparison.OrdinalIgnoreCase))
            window.OpenFromShell(workbook);
        Log.Timing("startup window", clock.Elapsed);
    }
}
