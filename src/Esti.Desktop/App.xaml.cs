using System.IO;
using System.Windows;
using Esti.Application;
using Esti.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Esti.Desktop;

public partial class App : System.Windows.Application
{
    private ServiceProvider? services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ApplyContrast();
        SystemParameters.StaticPropertyChanged += ContrastChanged;
        var appDirectory = AppContext.BaseDirectory;
        var dataDirectory = File.Exists(Path.Combine(appDirectory, "ESTI.portable"))
            ? Path.Combine(appDirectory, "Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ESTI");
        services = new ServiceCollection()
            .AddLogging(logging => logging.AddDebug())
            .AddSingleton<IProjectWorkbook, SqliteProjectWorkbook>()
            .AddSingleton<IResourceLibrary>(new SqliteResourceLibrary(Path.Combine(dataDirectory, "resources.sqlite"),
                Path.Combine(appDirectory, "Esti_SOR_CSV")))
            .AddSingleton<IProjectHistory>(new SqliteProjectHistory(Path.Combine(dataDirectory, "preferences.sqlite")))
            .AddSingleton(new OfficeDirectory(Path.Combine(dataDirectory, "office.json")))
            .AddSingleton(new RateCard(Path.Combine(appDirectory, "Esti_SOR_CSV"), Path.Combine(dataDirectory, "RateCards")))
            .AddSingleton<ProjectViewModel>()
            .AddSingleton<MainWindow>()
            .BuildServiceProvider();

        MainWindow = services.GetRequiredService<MainWindow>();
        MainWindow.Show();
        if (e.Args is [var workbook] && string.Equals(Path.GetExtension(workbook), ".esti", StringComparison.OrdinalIgnoreCase))
            Dispatcher.InvokeAsync(() => services.GetRequiredService<ProjectViewModel>().OpenWorkbook(workbook));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= ContrastChanged;
        services?.Dispose();
        base.OnExit(e);
    }

    private void ContrastChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast) || SystemParameters.HighContrast)
            Dispatcher.InvokeAsync(ApplyContrast);
    }

    private void ApplyContrast()
    {
        var brushes = new Dictionary<string,System.Windows.Media.Brush>
        {
            ["background"] = SystemColors.WindowBrush,
            ["layer-01"] = SystemColors.WindowBrush,
            ["text-primary"] = SystemColors.WindowTextBrush,
            ["button-primary"] = SystemColors.HighlightBrush,
            ["button-primary-hover"] = SystemColors.HighlightBrush,
            ["button-primary-active"] = SystemColors.HighlightBrush,
            ["button-secondary"] = SystemColors.HighlightBrush,
            ["button-secondary-hover"] = SystemColors.HighlightBrush,
            ["button-secondary-active"] = SystemColors.HighlightBrush,
            ["button-disabled"] = SystemColors.WindowBrush,
            ["text-on-color-disabled"] = SystemColors.GrayTextBrush,
            ["field-01"] = SystemColors.WindowBrush,
            ["focus"] = SystemColors.WindowTextBrush,
            ["focus-inset"] = SystemColors.HighlightTextBrush,
            ["border-interactive"] = SystemColors.HighlightBrush,
            ["support-error"] = SystemColors.WindowTextBrush,
            ["text-on-color"] = SystemColors.HighlightTextBrush,
            ["border-strong-01"] = SystemColors.WindowTextBrush,
            ["border-subtle-01"] = SystemColors.WindowTextBrush
        };
        foreach (var (key,brush) in brushes)
        {
            if (SystemParameters.HighContrast) Resources[key] = brush;
            else Resources.Remove(key);
        }
    }
}
