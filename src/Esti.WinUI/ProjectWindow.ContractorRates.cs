using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private ContractorRateStore contractorRates = null!;

    private static string RateText(ContractorRateLine line) =>
        $"{line.Code} · {line.Unit} · ₹{MeasurementBook.Money(line.Rate)} · {line.Description}";

    private static (string, string, string, decimal?, string) CsvRow(ContractorRateLine line) =>
        (line.Code, line.Description, line.Unit, line.Rate, line.ItemId);

    /// <summary>The selected contractor's rate list on the Contractors page: versions, rates and ways to publish.</summary>
    private StackPanel ContractorRateSection(OfficeContact contact)
    {
        var section = WorkspaceSection("Rate list");
        // Sits inside the selected contractor card, so it takes no surface of its own.
        section.Style = null;
        if (contact.Id.Length == 0)
        {
            section.Children.Add(Label("Edit and save this contractor once before adding rates."));
            return section;
        }
        var versions = contractorRates.Versions(contact.Id).Reverse().ToArray();
        var latest = versions.FirstOrDefault();
        async Task Import()
        {
            var file = await PickOpen(".csv");
            if (file is null) return;
            ReviewContractorRates(contact, latest, ContractorRateStore.ReadCsv(file));
        }
        var buttons = new List<Button>
        {
            Action("Edit rates", () => { EditContractorRates(contact, latest); return Task.CompletedTask; }),
            Action("Import CSV…", Import),
            Action("Blank template…", async () =>
            {
                var version = rates.Versions().Last();
                var output = await PickSave(".csv", "Rate list CSV", $"{contact.Name} rates");
                if (output is null) return;
                ContractorRateStore.ExportCsv(output, LoadWork(version).Select(item => (item.Row.Code, item.Row.Description,
                    item.Row.Get("unit"), (decimal?)null, item.Row.Id)));
                ReportStatus($"Template exported from the {version} SOR. Fill in the rates you agreed; blank rows are ignored.");
            })
        };
        if (latest is null)
        {
            section.Children.Add(Label("No rate list yet. Import a CSV or enter rates, then publish version 1."));
            section.Children.Add(Actions([.. buttons]));
            return section;
        }
        var picker = new ComboBox { Header = "Version", ItemsSource = versions, DisplayMemberPath = nameof(ContractorRateVersion.Label),
            SelectedIndex = 0, MinWidth = 260 };
        var count = Label("");
        var list = new ListView { MaxHeight = 280 };
        AsTable(list, Column<ContractorRateLine>("Code", 1, line => line.Code), Column<ContractorRateLine>("Description", 4, line => line.Description), Column<ContractorRateLine>("Unit", 1, line => line.Unit), Column<ContractorRateLine>("Rate (₹)", 1, line => MeasurementBook.Money(line.Rate), true));
        AutomationProperties.SetName(list, "Contractor rates");
        void Refresh()
        {
            if (picker.SelectedItem is not ContractorRateVersion shown) return;
            count.Text = $"{shown.Lines.Count} rates" + (shown.Number == latest.Number ? " · current version" : " · earlier version");
            list.ItemsSource = shown.Lines.ToArray();
        }
        picker.SelectionChanged += (_, _) => Refresh();
        Refresh();
        buttons.Add(Action("Export…", async () =>
        {
            if (picker.SelectedItem is not ContractorRateVersion shown) return;
            var output = await PickSave(".csv", "Rate list CSV", $"{contact.Name} rates v{shown.Number}");
            if (output is null) return;
            await Working("Exporting…", () => ContractorRateStore.ExportCsv(output, shown.Lines.Select(CsvRow)));
            ReportStatus($"Version {shown.Number} exported.");
        }));
        section.Children.Add(picker);
        section.Children.Add(count);
        section.Children.Add(list);
        section.Children.Add(Actions([.. buttons]));
        return section;
    }

    private void ReviewContractorRates(OfficeContact contact, ContractorRateVersion? latest, IReadOnlyList<ContractorRateLine> lines)
    {
        var page = Show("Contractors", $"Publish rates · {contact.Name}", [new("Contractors", () => ShowOffice("Contractors", contact))]);
        var before = (latest?.Lines ?? []).ToDictionary(line => line.Key, StringComparer.OrdinalIgnoreCase);
        var added = lines.Count(line => !before.ContainsKey(line.Key));
        var changed = lines.Count(line => before.TryGetValue(line.Key, out var old) && old.Rate != line.Rate);
        var removed = before.Count - (lines.Count - added);
        page.Children.Add(Label($"{lines.Count} rates · {added} added · {changed} changed · {removed} removed. " +
            "Publishing adds a new version; earlier versions are kept."));
        var publishing = new ListView { Header = "Rates to publish", MaxHeight = 360, ItemsSource = lines.ToArray() };
        page.Children.Add(AsTable(publishing, Column<ContractorRateLine>("Code", 1, line => line.Code),
            Column<ContractorRateLine>("Description", 4, line => line.Description), Column<ContractorRateLine>("Unit", 1, line => line.Unit),
            Column<ContractorRateLine>("Rate (₹)", 1, line => MeasurementBook.Money(line.Rate), true)));
        var note = AddText(page, "Version note (optional)", "");
        page.Children.Add(Actions(Action($"Publish version {(latest?.Number ?? 0) + 1}", () =>
        {
            var published = contractorRates.Publish(contact.Id, note.Text, lines, latest?.Number ?? 0);
            ShowOffice("Contractors", contact);
            ReportStatus($"Published rate list version {published.Number}.");
            return Task.CompletedTask;
        }, true), Action("Cancel", () => { ShowOffice("Contractors", contact); return Task.CompletedTask; })));
    }

    private void EditContractorRates(OfficeContact contact, ContractorRateVersion? latest)
    {
        var page = Show("Contractors", $"Edit rates · {contact.Name}", [new("Contractors", () => ShowOffice("Contractors", contact))]);
        var lines = (latest?.Lines ?? []).ToList();
        var list = new ListView { Header = "Rates (select one to change it)", MaxHeight = 320 };
        AsTable(list, Column<ContractorRateLine>("Code", 1, line => line.Code), Column<ContractorRateLine>("Description", 4, line => line.Description), Column<ContractorRateLine>("Unit", 1, line => line.Unit), Column<ContractorRateLine>("Rate (₹)", 1, line => MeasurementBook.Money(line.Rate), true));
        var form = FormFields(page);
        var code = AddText(form, "Work code", "");
        var description = AddText(form, "Description", "");
        var unit = AddText(form, "Unit", "");
        var rate = AddText(form, "Rate (₹)", "");
        var note = AddText(page, "Version note (optional)", "");
        void Refresh() => list.ItemsSource = lines.ToArray();
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not ContractorRateLine line) return;
            (code.Text, description.Text, unit.Text, rate.Text) =
                (line.Code, line.Description, line.Unit, line.Rate.ToString(CultureInfo.InvariantCulture));
        };
        Refresh();
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Add or update rate", () =>
        {
            if (code.Text.Trim().Length == 0 || unit.Text.Trim().Length == 0) throw new ArgumentException("Enter a work code and a unit.");
            if (!decimal.TryParse(rate.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount))
                throw new ArgumentException("Enter a nonnegative decimal rate.");
            var index = lines.FindIndex(line => line.Code.Equals(code.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                && line.Unit.Equals(unit.Text.Trim(), StringComparison.OrdinalIgnoreCase));
            var entry = new ContractorRateLine(code.Text.Trim(), description.Text.Trim(), unit.Text.Trim(), amount,
                index < 0 ? "" : lines[index].ItemId);
            if (index < 0) lines.Add(entry); else lines[index] = entry;
            (code.Text, description.Text, unit.Text, rate.Text) = ("", "", "", "");
            Refresh();
            return Task.CompletedTask;
        }), Action("Remove", () =>
        {
            if (list.SelectedItem is not ContractorRateLine chosen) throw new ArgumentException("Select a rate to remove.");
            lines.Remove(chosen);
            Refresh();
            return Task.CompletedTask;
        })));
        var initial = lines.ToArray();
        hasPendingEdit = () => !lines.SequenceEqual(initial);
        Task Publish()
        {
            var published = contractorRates.Publish(contact.Id, note.Text, lines, latest?.Number ?? 0);
            hasPendingEdit = null;
            ShowOffice("Contractors", contact);
            ReportStatus($"Published rate list version {published.Number}.");
            return Task.CompletedTask;
        }
        SaveEditor = Publish;
        SetFormActions(Action("Cancel", async () => { if (await CanLeave()) ShowOffice("Contractors", contact); }),
            Action($"Publish version {(latest?.Number ?? 0) + 1}", Publish, true));
    }
}
