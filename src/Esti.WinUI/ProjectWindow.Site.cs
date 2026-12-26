using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>What the phones sent from site for the open project: records to answer, and measured bills to take into the RA bills.</summary>
public sealed partial class ProjectWindow
{
    private static readonly Dictionary<string, string> SiteKinds = new()
    {
        [SiteProjects.BillKind] = "Running bill", ["SNAG"] = "Snag", ["MINUTES"] = "Minutes", ["VISIT"] = "Site visit", ["DAILY"] = "Daily log",
        ["TASK"] = "Task", ["QUERY"] = "Query (RFI)", ["SUBMITTAL"] = "Submittal", ["INSTRUCTION"] = "Site instruction", ["ORDER"] = "Material order",
        ["DRAWING"] = "Drawing", ["TRANSMITTAL"] = "Transmittal", ["APPROVAL"] = "Approval", ["DECISION"] = "Decision", ["ACTIVITY"] = "Programme",
        ["SELECTION"] = "Selection", ["LETTER"] = "Letter", ["LEVEL"] = "Level and rooms"
    };

    private sealed record SiteRow(SiteRecord Record, SiteContent Content)
    {
        public string Kind => SiteKinds.GetValueOrDefault(Record.Kind, Record.Kind);
        public string Changed => DateTimeOffset.FromUnixTimeMilliseconds(Record.Changed).ToLocalTime().ToString("d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture);
    }

    // A project taken out of the office server has its site records there, not in this PC's company folder.
    private OfficeClient? SiteServer() => officeClient is { } client && projectPath is { } path
        && Path.GetFullPath(path).StartsWith(OfficeFolder(client), StringComparison.OrdinalIgnoreCase) ? client : null;

    private async Task<SiteRow[]> ReadSite(string projectId)
    {
        var records = SiteServer() is { } server ? await server.SiteRecords(projectId) : new SiteRecords(company.Folder).For(projectId);
        return records.Select(record => new SiteRow(record, record.Content())).ToArray();
    }

    private async Task SaveSite(SiteRecord record)
    {
        if (SiteServer() is { } server) await server.SaveSite(record);
        else new SiteRecords(company.Folder).Save(record, signedInUser?.Name ?? "Office");
    }

    private async Task ShowSite(string kind = "All", string? selected = null)
    {
        if (project is null || projectPath is null) return;
        var owner = project;
        var path = projectPath;
        Show("site", "From site", ProjectBreadcrumbs());
        var all = await ReadSite(owner.Id);
        if (activeSection != "site" || project?.Id != owner.Id) return;
        var page = Show("site", "From site", ProjectBreadcrumbs());
        if (all.Length == 0)
        {
            page.Children.Add(EmptyState("documentation", "Nothing from site yet. Turn on Network sharing under Administration, " + (IsBuilder
                ? "sign in from the phone app under More, COBIT on the PC, and add this project's agreement there."
                : "connect ARTO on the phone to it, and join this project there.")));
            page.Children.Add(Action("Refresh", () => ShowSite()));
            return;
        }
        var kinds = all.Select(row => row.Kind).Distinct().Order(StringComparer.Ordinal).ToArray();
        if (!kinds.Contains(kind)) kind = "All";
        var filter = new ComboBox { Header = "Show", ItemsSource = kinds.Prepend("All").ToArray(), SelectedItem = kind, MinWidth = 240 };
        filter.SelectionChanged += async (_, _) => await Run(async () =>
        {
            if (filter.SelectedItem is not string choice || choice == kind) return;
            if (await CanLeave()) await ShowSite(choice);
            else filter.SelectedItem = kind;
        });
        var rows = all.Where(row => kind == "All" || row.Kind == kind).ToArray();
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { filter } };
        var refresh = Action("Refresh", async () => { if (await CanLeave()) await ShowSite(kind); });
        refresh.VerticalAlignment = VerticalAlignment.Bottom;
        bar.Children.Add(refresh);
        page.Children.Add(bar);
        var list = new ListView { ItemsSource = rows, MaxHeight = 360 };
        AutomationProperties.SetName(list, "Records from site");
        page.Children.Add(AsTable(list, Column<SiteRow>("Kind", 1.2, row => row.Kind), Column<SiteRow>("Title", 3, row => row.Content.Title),
            Column<SiteRow>("Date", 1, row => FormatBillDate(row.Content.Date)), Column<SiteRow>("Status", 1.4, row => row.Content.Status),
            Column<SiteRow>("Changed by", 1, row => row.Record.By), Column<SiteRow>("Changed", 1.5, row => row.Changed)));
        var detail = new StackPanel();
        page.Children.Add(detail);
        SiteRow? shown = null;
        void Draw(SiteRow row)
        {
            shown = row;
            hasPendingEdit = null;
            detail.Children.Clear();
            detail.Children.Add(SiteDetailSection(row, owner.Id, path, kind));
        }
        list.SelectionChanged += async (_, _) => await Run(async () =>
        {
            if (list.SelectedItem is not SiteRow row || row == shown) return;
            if (shown is null || await CanLeave()) Draw(row);
            else list.SelectedItem = shown;
        });
        // Drawn here: the list reports its first selection while this page is still being made.
        var first = rows.FirstOrDefault(row => row.Record.Id == selected) ?? rows[0];
        Draw(first);
        list.SelectedItem = first;
    }

    private StackPanel SiteDetailSection(SiteRow row, string projectId, string path, string kind)
    {
        var (record, content) = row;
        var section = WorkspaceSection($"{row.Kind} · {content.Title}");
        foreach (var fact in content.Details ?? []) section.Children.Add(SummaryRow(fact.Name, fact.Value));
        var bill = record.Kind == SiteProjects.BillKind;
        if (readOnly || record.Locked && !bill)
        {
            if (content.Reply is { Length: > 0 } said) section.Children.Add(SummaryRow("Reply", said));
            return section;
        }
        var fields = FormFields(section);
        ComboBox? status = null;
        if (!bill && content.Steps is { Length: > 0 } steps) status = AddChoice(fields, "Status", content.Status, steps.Prepend(content.Status).Distinct());
        var reply = AddText(fields, "Reply to site", content.Reply ?? "");
        reply.MaxLength = 2000;
        reply.AcceptsReturn = true;
        reply.TextWrapping = TextWrapping.Wrap;
        string Status() => status?.SelectedItem as string ?? content.Status;
        hasPendingEdit = () => reply.Text.Trim() != (content.Reply ?? "") || Status() != content.Status;

        async Task Store(string state, bool locked, string done)
        {
            await SaveSite(record with { Locked = locked, Payload = (content with { Status = state, Reply = reply.Text.Trim() }).Text() });
            hasPendingEdit = null;
            await ShowSite(kind, record.Id);
            ReportStatus(done);
        }
        if (!bill)
        {
            section.Children.Add(Actions(Action("Save reply", () => Store(Status(), false, "Saved. The phone gets it at its next sync."), true)));
            return section;
        }
        var returned = Action("Return to site", () => Store("Returned to site", false, "Returned. The site can correct it and send it again."));
        section.Children.Add(Label(record.Locked
            ? "This bill is in the RA bills. Returning it lets the site send it again; discard its draft first."
            : "Taking it makes a draft RA bill at the frozen agreement. Check the measurements there, then finalise it."));
        section.Children.Add(record.Locked ? Actions(returned) : Actions(returned, Action("Take into RA bills", async () =>
        {
            RequireRole(UserRole.Estimator, "take a site bill");
            var taken = SiteProjects.Take(workbook, path, projectId, record);
            await SaveSite(record with { Locked = true, Payload = (content with
                { Status = $"Taken as RA bill {taken.Number}", Reply = reply.Text.Trim() }).Text() });
            hasPendingEdit = null;
            ShowBill(taken);
            ReportStatus($"RA bill {taken.Number} is a draft with the site's measurements.");
        }, true)));
        return section;
    }
}
