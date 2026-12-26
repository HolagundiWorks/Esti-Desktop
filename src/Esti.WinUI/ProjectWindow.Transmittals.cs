using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>The project's transmittal register: what was sent or received, to whom, and whether it was acknowledged.</summary>
public sealed partial class ProjectWindow
{
    /// <summary>Puts the shared project code at the front of a suggested file name.</summary>
    private string Coded(string name) => project?.Details.Number is { Length: > 0 } code &&
        !name.StartsWith(code, StringComparison.OrdinalIgnoreCase) ? DocumentReference.For(code, name) : name;

    private void ShowTransmittals()
    {
        if (project is null || projectPath is null) return;
        var owner = project;
        var entries = (owner.Details.Profile.Transmittals ?? []).OrderByDescending(entry => entry.Number).ToArray();
        var page = Show("transmittals", "Transmittals", ProjectBreadcrumbs());
        if (!readOnly) page.Children.Add(Action("New transmittal", () => { EditTransmittal(null); return Task.CompletedTask; }, true));
        page.Children.Add(Actions(Action("Drawing tree", () => { ShowDrawingTree(); return Task.CompletedTask; })));
        if (entries.Length == 0)
        {
            page.Children.Add(EmptyState("documentation", "No transmittals yet. Record the drawings and documents you send or receive."));
            return;
        }
        var list = new ListView { ItemsSource = entries, MaxHeight = 420, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Transmittal register");
        AsTable(list, Column<Transmittal>("Number", 1, item => item.Reference), Column<Transmittal>("Date", 1.4, item => item.Date),
            Column<Transmittal>("Direction", 1, item => item.Direction), Column<Transmittal>("Party", 2, item => item.Party),
            Column<Transmittal>("Subject", 3, item => item.Subject),
            Column<Transmittal>("Documents", 1, item => item.Documents.Count.ToString(CultureInfo.InvariantCulture), true),
            Column<Transmittal>("Acknowledged", 1.4, item => item.AcknowledgedDate));
        page.Children.Add(list);
        Transmittal Selected() => list.SelectedItem as Transmittal ?? throw new ArgumentException("Select a transmittal.");
        var selected = WorkspaceSection("Selected transmittal");
        var buttons = new List<Button>
        {
            Action("Excel…", () => ExportReport(() => ProjectReports.Transmittal(owner.Details, Selected()), Selected().Reference, ".xlsx")),
            Action("PDF…", () => ExportReport(() => ProjectReports.Transmittal(owner.Details, Selected()), Selected().Reference, ".pdf"))
        };
        if (owner.Details.Profile.Sync is not null) buttons.Add(Action("Send with drawings", () => SendTransmittal(Selected())));
        if (!readOnly) buttons.Insert(0, Action("Edit transmittal", () => { EditTransmittal(Selected()); return Task.CompletedTask; }));
        selected.Children.Add(Actions([.. buttons]));
        page.Children.Add(selected);
    }

    private void EditTransmittal(Transmittal? existing)
    {
        if (project is null || projectPath is null || readOnly) return;
        var path = projectPath;
        var owner = project;
        var entries = owner.Details.Profile.Transmittals ?? [];
        var number = existing?.Number ?? entries.Select(entry => entry.Number).DefaultIfEmpty(0).Max() + 1;
        var page = Show("transmittal-edit", existing is null ? $"New transmittal TR-{number:0000}" : $"Edit {existing.Reference}",
            [.. ProjectBreadcrumbs(), new("Transmittals", ShowTransmittals)]);
        var parties = new[] { owner.Details.Client, owner.Details.Profile.Contractor, existing?.Party ?? "" }
            .Concat(office.Read().Clients.Select(item => item.Name)).Concat(office.Read().Contractors.Select(item => item.Name))
            .Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        var main = WorkspaceSection("Transmittal");
        var fields = FormFields(main);
        var date = AddText(fields, "Date (year-month-day)", existing?.Date ?? DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        var direction = AddChoice(fields, "Direction", existing?.Direction ?? "Sent", Transmittal.Directions);
        // An editable ComboBox shows a value set before it loads only when that value is its selected item.
        var recipient = existing?.Party ?? owner.Details.Client;
        var choices = recipient.Length == 0 || parties.Contains(recipient) ? parties.ToArray() : [recipient, .. parties];
        var party = new ComboBox { Header = "Sent to or received from", ItemsSource = choices, IsEditable = true,
            SelectedItem = recipient.Length == 0 ? null : recipient, HorizontalAlignment = HorizontalAlignment.Stretch };
        fields.Children.Add(party);
        var attention = AddText(fields, "Attention", existing?.Attention ?? "");
        var method = AddChoice(fields, "Method", existing?.Method ?? "By hand", Transmittal.Methods);
        var purpose = AddChoice(fields, "Purpose", existing?.Purpose ?? "For information", Transmittal.Purposes);
        var subject = AddText(fields, "Subject", existing?.Subject ?? "");
        var remarks = AddText(fields, "Remarks", existing?.Remarks ?? "");
        remarks.AcceptsReturn = true;
        remarks.TextWrapping = TextWrapping.Wrap;
        var acknowledgedBy = AddText(fields, "Acknowledged by", existing?.AcknowledgedBy ?? "");
        var acknowledgedDate = AddText(fields, "Acknowledged on (year-month-day)", existing?.AcknowledgedDate ?? "");
        page.Children.Add(main);

        var documents = (existing?.Documents ?? []).ToList();
        var section = WorkspaceSection("Documents");
        var list = new ListView { MaxHeight = 280 };
        AutomationProperties.SetName(list, "Documents");
        AsTable(list, Column<TransmittalDocument>("Reference", 1, item => item.Reference),
            Column<TransmittalDocument>("Title", 4, item => item.Title), Column<TransmittalDocument>("Revision", 1, item => item.Revision),
            Column<TransmittalDocument>("Copies", 1, item => item.Copies.ToString(CultureInfo.InvariantCulture), true));
        section.Children.Add(list);
        var entry = FormFields(section);
        var reference = AddText(entry, "Drawing or document number", "");
        var title = AddText(entry, "Title", "");
        var revision = AddText(entry, "Revision", "");
        var copies = AddText(entry, "Copies", "1");
        var dirty = false;
        void Refresh() => list.ItemsSource = documents.ToArray();
        void Clear() => (reference.Text, title.Text, revision.Text, copies.Text) = ("", "", "", "1");
        TransmittalDocument Typed()
        {
            if (title.Text.Trim().Length == 0 || !int.TryParse(copies.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count < 1)
                throw new ArgumentException("Enter a document title and a whole number of copies.");
            return new(reference.Text.Trim(), title.Text.Trim(), revision.Text.Trim(), count);
        }
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not TransmittalDocument chosen) return;
            (reference.Text, title.Text, revision.Text, copies.Text) =
                (chosen.Reference, chosen.Title, chosen.Revision, chosen.Copies.ToString(CultureInfo.InvariantCulture));
        };
        Refresh();
        section.Children.Add(Actions(Action("Add from drawing tree", async () =>
        {
            var picked = await PickDrawings();
            // A drawing already listed is brought to its latest revision, not listed twice.
            foreach (var drawing in picked)
            {
                var at = documents.FindIndex(d => d.Reference.Equals(drawing.Reference, StringComparison.OrdinalIgnoreCase));
                if (at < 0) documents.Add(drawing);
                else documents[at] = drawing with { Copies = documents[at].Copies };
            }
            dirty |= picked.Count > 0;
            Refresh();
        }), Action("Add document", () =>
        {
            documents.Add(Typed());
            dirty = true;
            Clear();
            Refresh();
            return Task.CompletedTask;
        }), Action("Update document", () =>
        {
            var index = list.SelectedIndex;
            if (index < 0 || list.SelectedItem is not TransmittalDocument chosen) throw new ArgumentException("Select a document to update.");
            documents[documents.IndexOf(chosen)] = Typed();
            dirty = true;
            Clear();
            Refresh();
            return Task.CompletedTask;
        }), Action("Remove", () =>
        {
            if (list.SelectedItem is not TransmittalDocument chosen) throw new ArgumentException("Select a document to remove.");
            documents.Remove(chosen);
            dirty = true;
            Clear();
            Refresh();
            return Task.CompletedTask;
        })));
        page.Children.Add(section);

        foreach (var box in new[] { date, attention, subject, remarks, acknowledgedBy, acknowledgedDate, title, reference })
            box.TextChanged += (_, _) => dirty |= box.FocusState != FocusState.Unfocused;
        foreach (var box in new[] { direction, method, purpose, party }) box.SelectionChanged += (_, _) => dirty = true;

        Task Save()
        {
            var value = new Transmittal(existing?.Id ?? Guid.NewGuid().ToString("N"), number, date.Text,
                direction.SelectedItem as string ?? "", party.Text, attention.Text, method.SelectedItem as string ?? "",
                purpose.SelectedItem as string ?? "", subject.Text, remarks.Text, documents.ToArray())
                { AcknowledgedBy = acknowledgedBy.Text, AcknowledgedDate = acknowledgedDate.Text };
            var updated = entries.Where(item => item.Id != value.Id).Append(value).OrderBy(item => item.Number).ToArray();
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = owner.Details.Profile with { Transmittals = updated } } });
            hasPendingEdit = null;
            ShowTransmittals();
            ReportStatus($"{value.Reference} saved.");
            return Task.CompletedTask;
        }
        hasPendingEdit = () => dirty;
        SaveEditor = Save;
        SetFormActions(Action("Cancel", async () => { if (await CanLeave()) ShowTransmittals(); }), Action("Save", Save, true));
    }
}
