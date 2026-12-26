using System.Data.Common;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private DispatcherTimer? syncTimer;
    // What was last synced, so that nothing is read in full until one side has changed.
    private (string File, long Revision, string Project, long Version) inStep;
    private bool estimateOpen;

    private ProjectSync? SyncLink => project?.Details.Profile.Sync;

    private void StartSync()
    {
        syncTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        syncTimer.Tick += (_, _) => { if (!busy) KeepInStep(true); };
        syncTimer.Start();
        Closed += (_, _) => syncTimer.Stop();
    }

    /// <summary>Syncs with the linked database and says what changed. Returns whether the project changed.</summary>
    private bool SyncNow()
    {
        if (readOnly || projectPath is not { } path || project is not { } owner || SyncLink is not { } link) return false;
        var result = workbook.SyncProject(path, owner);
        project = result.Project;
        inStep = (link.File, DrawingDatabase.Revision(link.File), project.Id, project.Version);
        if (result.Changes.Count > 0) ReportStatus("Synced with ARTO CAD. " + string.Join(". ", result.Changes) + ".");
        return result.Project.Version != owner.Version;
    }

    private void KeepInStep(bool redraw)
    {
        // A page with unsaved entries or an open estimate is left alone; the sync follows once it is left.
        if (SyncLink is not { } link || readOnly || estimateOpen || hasPendingEdit?.Invoke() == true || !File.Exists(link.File)) return;
        try
        {
            if (inStep == (link.File, DrawingDatabase.Revision(link.File), project!.Id, project.Version)) return;
            // A page holds the project it was drawn from, so it is drawn again after a change.
            if (SyncNow() && redraw) ShowStage(activeSection);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException or InvalidDataException
            or ArgumentException or InvalidOperationException)
        {
            App.Log.Error("project sync", error);
            ReportStatus($"Could not sync with ARTO CAD. {error.Message}");
        }
    }

    private StackPanel SyncSection()
    {
        var section = WorkspaceSection("Live sync with ARTO CAD");
        var link = SyncLink;
        void Save(ProjectSync? value)
        {
            var owner = project!;
            project = workbook.Save(projectPath!, owner with { Details = owner.Details with { Profile = owner.Details.Profile with { Sync = value } } });
        }
        async Task Link()
        {
            var file = await PickOpen(ProjectSync.Extension);
            if (file is null) return;
            var before = SyncLink;
            // Another database starts afresh, with nothing yet agreed.
            Save(new ProjectSync(file) { Standards = before?.Standards, Drawings = before?.Drawings });
            try { SyncNow(); }
            catch
            {
                // A file that cannot be read is not left linked.
                Save(before);
                throw;
            }
            ShowDetails(project!.Details, false);
        }
        if (link is null)
        {
            section.Children.Add(Label("In ARTO CAD, save the drawing and run SYNC. Then link the .artodb file it makes beside the drawing."));
            if (!readOnly) section.Children.Add(Actions(Action("Link drawing database…", Link)));
            return section;
        }
        section.Children.Add(Label(link.File));
        if (!File.Exists(link.File)) section.Children.Add(Label("The database is not there. Link it again where it now is."));
        var standards = link.Standards ?? DrawingStandards.Empty;
        section.Children.Add(SummaryRow("Wall types", $"{standards.Walls.Count}"));
        section.Children.Add(SummaryRow("Component types", $"{standards.Types.Values.Sum(list => list.Count)}"));
        section.Children.Add(SummaryRow("Specifications", $"{standards.Specifications.Count}"));
        section.Children.Add(SummaryRow("Drawings with quantities", link.Drawings is { Count: > 0 } drawings
            ? string.Join(", ", drawings.Select(d => d.Drawing)) : "None"));
        if (readOnly) return section;
        section.Children.Add(Actions(
            Action("Change database…", Link),
            Action("Unlink", () =>
            {
                Save(null);
                ShowDetails(project!.Details, false);
                ReportStatus("Unlinked. The database and the estimates are kept.");
                return Task.CompletedTask;
            })));
        return section;
    }
}
