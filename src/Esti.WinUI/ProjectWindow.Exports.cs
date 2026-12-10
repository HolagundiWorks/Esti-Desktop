using System.Diagnostics;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private static string ReportLabel(string extension) => extension switch
    {
        ".xlsx" => "Excel workbook", ".pdf" => "PDF document", ".csv" => "CSV file", ".json" => "JSON file", _ => "Report"
    };

    /// <summary>Export to Excel and Export to PDF buttons for a report built when the user exports.</summary>
    private Button[] ReportButtons(Func<ReportDocument> build, Func<string> suggestedName) =>
    [
        Action("Export to Excel…", () => ExportReport(build, suggestedName(), ".xlsx")),
        Action("Export to PDF…", () => ExportReport(build, suggestedName(), ".pdf"))
    ];

    private async Task ExportReport(Func<ReportDocument> build, string suggestedName, string extension)
    {
        var output = await PickSave(extension, ReportLabel(extension), suggestedName);
        if (output is null) return;
        var report = build();
        await Task.Run(() => ReportWriter.Write(output, report));
        await Exported(output);
    }

    /// <summary>Reports where the file went and offers to open it in its default app.</summary>
    private async Task Exported(string path)
    {
        ReportStatus($"Exported · {path}");
        var dialog = new ContentDialog
        {
            XamlRoot = ShellRoot.XamlRoot, Title = "Report exported", Content = Label(path),
            PrimaryButtonText = "Open", CloseButtonText = "Close", DefaultButton = ContentDialogButton.Primary
        };
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            ReportStatus($"Exported, but no app is set to open {System.IO.Path.GetExtension(path)} files. {path}");
        }
    }
}
