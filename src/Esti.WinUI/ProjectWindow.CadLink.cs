using System.Data.Common;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private object? estimateRegisterPage;

    private CadDrawingLink? CadLink => project?.Details.Profile.CadDrawing;

    /// <summary>The linked CAD Kit push file, when it has changes not yet applied.</summary>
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
            problem = $"The CAD Kit push file could not be read. {error.Message}";
            return null;
        }
    }

    private void CheckCadPush(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated || busy || PendingCadPush(out _) is null) return;
        try
        {
            if (estimateRegisterPage is not null && ReferenceEquals(Workspace.Content, estimateRegisterPage)) ShowEstimates();
            ReportStatus("The CAD Kit pushed changes. Review them in Estimates.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException or InvalidDataException)
        {
            App.Log.Error("CAD push check", error);
        }
    }

    /// <summary>Called once a project is open: reports changes waiting from the CAD Kit.</summary>
    private void ReportPendingCadPush()
    {
        if (PendingCadPush(out _) is not null) Status.Text += " · The CAD Kit pushed changes. Review them in Estimates.";
    }

    private void SaveCadLink(CadDrawingLink? link)
    {
        var owner = project!;
        project = workbook.Save(projectPath!, owner with { Details = owner.Details with
            { Profile = owner.Details.Profile with { CadDrawing = link } } });
    }

    private StackPanel CadDrawingSection()
    {
        var section = WorkspaceSection("CAD Kit takeoff");
        var link = CadLink;
        async Task Link()
        {
            var file = await PickOpen(".csv");
            if (file is null) return;
            SaveCadLink(new CadDrawingLink(file));
            ShowEstimates();
            ReportStatus("Push file linked. Changes pushed from CAD are offered for review.");
        }
        if (link is null)
        {
            section.Children.Add(Label("No push file is linked. In CAD, run ESTIPUSH, then link the .esti-push.csv file it writes."));
            if (!readOnly) section.Children.Add(Actions(Action("Link push file…", Link)));
            return section;
        }
        section.Children.Add(Label(link.PushFile));
        var batch = PendingCadPush(out var problem);
        section.Children.Add(Label(problem ?? (batch is not null ? "The CAD Kit pushed changes that are not applied yet."
            : link.AppliedHash is null ? "Nothing pushed yet. In CAD, run ESTIPUSH." : "Up to date with the last push.")));
        if (readOnly) return section;
        var buttons = new List<Button>
        {
            Action("Change push file…", Link),
            Action("Unlink", () =>
            {
                SaveCadLink(null);
                ShowEstimates();
                ReportStatus("Push file unlinked. Its estimate is kept.");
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
