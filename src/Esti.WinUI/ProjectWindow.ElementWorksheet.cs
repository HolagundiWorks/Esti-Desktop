using Esti.Application;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    /// <summary>Reads a measurement worksheet saved as CSV, shows every row's check, and adds the elements only if all pass.</summary>
    private async Task ImportElementWorksheet()
    {
        if (readOnly || projectPath is not { } path || project is not { } owner) return;
        var source = await PickOpen(".csv");
        if (source is null) return;
        if (new FileInfo(source).Length > ElementWorksheet.MaxBytes)
        {
            ReportStatus("The worksheet is larger than 4 MiB.");
            return;
        }
        var profile = owner.Details.Profile;
        var import = await Working("Reading the worksheet…", () => ElementWorksheet.Read(File.ReadAllText(source), profile,
            $"Worksheet {Path.GetFileName(source)}", () => Guid.NewGuid().ToString("N")));
        var page = Show("measured-elements", "Review worksheet import", MeasuredElementBreadcrumbs());
        page.Children.Add(Label(import.CanImport
            ? $"{import.Rows.Count} element(s) are ready to add. Nothing is saved until you import."
            : "Fix the worksheet and import it again. Nothing is added unless every row passes."));
        foreach (var message in import.FileErrors) page.Children.Add(Label(message));
        var worksheet = new ListView
        {
            MaxHeight = 360, SelectionMode = ListViewSelectionMode.None, Header = "Worksheet rows",
            ItemsSource = import.Rows.Select(row => (Line: $"{row.Line}", Result: row.Valid ? "OK" : "Fix", Name: $"{row.Name}",
                Detail: row.Valid ? $"{row.Kind} · {row.Level}" : string.Join(" ", row.Errors))).ToArray()
        };
        page.Children.Add(AsTable(worksheet,
            Column<(string Line, string Result, string Name, string Detail)>("Line", 1, row => row.Line),
            Column<(string Line, string Result, string Name, string Detail)>("Result", 1, row => row.Result),
            Column<(string Line, string Result, string Name, string Detail)>("Name", 3, row => row.Name),
            Column<(string Line, string Result, string Name, string Detail)>("Type and level, or problem", 5, row => row.Detail)));
        var import1 = Action("Add elements", () =>
        {
            var saved = (profile.MeasuredElements ?? []).Concat(import.Elements).ToArray();
            project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with { MeasuredElements = saved } } });
            ShowMeasuredElements();
            ReportStatus($"Added {import.Elements.Count} measured element(s) from the worksheet.");
            return Task.CompletedTask;
        }, true);
        import1.IsEnabled = import.CanImport;
        SetFormActions(Action("Back", () => { ShowMeasuredElements(); return Task.CompletedTask; }), import1);
    }

    private async Task SaveWorksheetTemplate()
    {
        var target = await PickSave(".csv", "Worksheet CSV", "measurement-worksheet");
        if (target is null) return;
        await File.WriteAllTextAsync(target, ElementWorksheet.Template());
        ReportStatus("Saved a blank worksheet with the columns ESTI reads.");
    }
}
