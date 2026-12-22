using System.Data.Common;
using System.Diagnostics;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private object? estimateRegisterPage;
    private readonly HashSet<string> openedDrawings = new(StringComparer.OrdinalIgnoreCase);

    private CadDrawingLink? CadLink => project?.Details.Profile.CadDrawing;

    /// <summary>The push file the CAD kit left next to the linked drawing, when it has changes not yet applied.</summary>
    private Application.CadTakeoffBatch? PendingCadPush(out string? problem)
    {
        problem = null;
        if (CadLink is not { } link || !File.Exists(link.PushFile)) return null;
        try
        {
            var batch = CadTakeoffCsv.Read(link.PushFile);
            return string.Equals(batch.ContentHash, link.AppliedHash, StringComparison.OrdinalIgnoreCase) ? null : batch;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problem = $"The pushed drawing file could not be read. {error.Message}";
            return null;
        }
    }

    private void CheckCadPush(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated || busy || PendingCadPush(out _) is null) return;
        try
        {
            if (estimateRegisterPage is not null && ReferenceEquals(Workspace.Content, estimateRegisterPage)) ShowEstimates();
            ReportStatus("The CAD drawing pushed changes. Review them in Estimates.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException or InvalidDataException)
        {
            App.Log.Error("CAD push check", error);
        }
    }

    private void OpenDrawing(CadDrawingLink link)
    {
        if (!File.Exists(link.DrawingPath))
            throw new FileNotFoundException($"The linked drawing was not found: {link.DrawingPath}");
        Process.Start(new ProcessStartInfo(link.DrawingPath) { UseShellExecute = true });
        openedDrawings.Add(link.DrawingPath);
    }

    /// <summary>Called once a project is open: starts the linked drawing and reports waiting changes.</summary>
    private void OpenLinkedDrawing()
    {
        if (CadLink is not { } link) return;
        if (PendingCadPush(out _) is not null) Status.Text += " · The CAD drawing pushed changes. Review them in Estimates.";
        if (readOnly || !link.OpenWithProject || openedDrawings.Contains(link.DrawingPath)) return;
        try { OpenDrawing(link); }
        catch (Exception error) when (error is IOException or System.ComponentModel.Win32Exception)
        {
            Status.Text += $" · The CAD drawing did not open. {error.Message}";
        }
    }

    private void SaveCadLink(CadDrawingLink? link)
    {
        var owner = project!;
        project = workbook.Save(projectPath!, owner with { Details = owner.Details with
            { Profile = owner.Details.Profile with { CadDrawing = link } } });
    }

    private StackPanel CadDrawingSection()
    {
        var section = WorkspaceSection("CAD drawing");
        var link = CadLink;
        async Task Link()
        {
            var file = await PickOpen(".dwg");
            if (file is null) return;
            SaveCadLink(new CadDrawingLink(file, link?.OpenWithProject ?? true));
            ShowEstimates();
            ReportStatus("Drawing linked. In CAD, run ESTIPUSH to send its takeoff here.");
        }
        if (link is null)
        {
            section.Children.Add(Label("No drawing is linked. Link the DWG you measure with the Esti CAD Kit."));
            if (!readOnly) section.Children.Add(Actions(Action("Link CAD drawing…", Link)));
            return section;
        }
        section.Children.Add(Label(link.DrawingPath));
        var batch = PendingCadPush(out var problem);
        section.Children.Add(Label(problem ?? (batch is not null ? "The drawing pushed changes that are not applied yet."
            : link.AppliedHash is null ? "Nothing pushed yet. In CAD, run ESTIPUSH." : "Up to date with the last push.")));
        var open = Action("Open drawing", () => { OpenDrawing(link); return Task.CompletedTask; });
        if (readOnly) { section.Children.Add(Actions(open)); return section; }
        var auto = new CheckBox { Content = "Open this drawing with the project", IsChecked = link.OpenWithProject };
        auto.Click += async (_, _) => await Run(() =>
        {
            SaveCadLink(link with { OpenWithProject = auto.IsChecked == true });
            ShowEstimates();
            return Task.CompletedTask;
        });
        section.Children.Add(auto);
        var buttons = new List<Button>
        {
            open,
            Action("Change drawing…", Link),
            Action("Unlink drawing", () =>
            {
                SaveCadLink(null);
                ShowEstimates();
                ReportStatus("Drawing unlinked. Its estimate is kept.");
                return Task.CompletedTask;
            })
        };
        if (batch is not null) buttons.Insert(0, Action("Review pushed changes", () => { ReviewCadPush(batch); return Task.CompletedTask; }));
        section.Children.Add(Actions([.. buttons]));
        return section;
    }

    private void ReviewCadPush(Application.CadTakeoffBatch batch)
    {
        var path = projectPath!;
        var owner = project!;
        var changes = workbook.PreviewCadPush(path, owner, batch);
        var page = Show("estimates", "Review pushed drawing changes", EstimateBreadcrumbs());
        page.Children.Add(Label($"{changes.Added.Count} added · {changes.Changed.Count} changed · {changes.Removed.Count} removed · {batch.Rows.Count} rows in the drawing"));
        page.Children.Add(Label("Applying updates the estimate kept for this drawing and keeps your work items and rates. An approved estimate is left as it is and a new one is created."));
        var lines = batch.Rows.Where(row => changes.Added.Contains(row.Mark) || changes.Changed.Contains(row.Mark))
            .Select(row => $"{(changes.Added.Contains(row.Mark) ? "Added" : "Changed")} · {row.Mark} · {row.Work} · {row.Quantity} {row.Unit}")
            .Concat(changes.Removed.Select(mark => $"Removed · {mark}")).ToArray();
        page.Children.Add(lines.Length == 0 ? Label("No quantities differ. Applying records this push.")
            : AsTable(new ListView { Header = "Changes", MaxHeight = 360, ItemsSource = lines }, Column<string>("Change", 1, row => row)));
        var apply = Action("Apply changes", () =>
        {
            var estimate = workbook.ApplyCadPush(path, owner, batch);
            project = workbook.OpenReadOnly(path).Project;
            ShowDraft(estimate);
            ReportStatus("Drawing changes applied.");
            return Task.CompletedTask;
        }, true);
        page.Children.Add(Actions(apply, Action("Cancel", () => { ShowEstimates(); return Task.CompletedTask; })));
    }
}
