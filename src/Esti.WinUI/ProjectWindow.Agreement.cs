using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record WorkChoice(RateCardRow Row, string Label);

    private void ShowAgreement(string? selected = null, bool focusContractor = false)
    {
        if (project is null || projectPath is null) return;
        var path = projectPath;
        var owner = project;
        var schedules = workbook.ReadAgreements(path, owner.Id);
        var parties = office.Read().Contractors.Select(item => item.Name).Concat(schedules.Select(item => item.Contractor))
            .Append(owner.Details.Profile.Contractor).Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var contractor = selected ?? owner.Details.Profile.Contractor;
        var record = schedules.FirstOrDefault(item => item.Contractor.Equals(contractor, StringComparison.OrdinalIgnoreCase));
        var versions = rates.Versions();
        var baseVersion = record?.BaseVersion ?? versions.Last();
        var page = Show("agreement", "Agreement schedule", ProjectBreadcrumbs());
        var partyPicker = AddChoice(page, "Contractor", contractor, parties);
        if (focusContractor) FocusWhenLoaded(partyPicker);
        partyPicker.SelectionChanged += async (_, _) => await Run(async () =>
        {
            var choice = (string?)partyPicker.SelectedItem ?? "";
            if (choice == contractor) return;
            if (await CanLeave()) ShowAgreement(choice, focusContractor: true);
            else partyPicker.SelectedItem = contractor;
        });
        if (contractor.Length == 0)
        {
            page.Children.Add(Label("Choose a contractor from the project directory."));
            return;
        }
        var editable = !readOnly && record?.IsFrozen != true;
        var catalogueError = "";
        var chapters = editable ? ReadRateChapters(out catalogueError) : null;
        if (editable && chapters is null)
        {
            editable = false;
            page.Children.Add(Label(catalogueError));
        }
        var basis = AddChoice(page, "Base rate version", baseVersion, versions);
        basis.IsEnabled = editable;
        var lines = (record?.Works ?? []).ToList();
        var inputs = new Dictionary<string, TextBox>();
        var schedule = new StackPanel { Spacing = 12 };
        WorkChoice[] available = [];
        ComboBox? match = null;
        ComboBox? chapter = null;
        TextBox? search = null;
        if (editable)
        {
            chapter = new ComboBox { Header = "Work category", ItemsSource = chapters,
                DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedIndex = 0 };
            page.Children.Add(chapter);
            search = AddText(page, "Find work code or specification", "");
            match = new ComboBox { Header = "Matching work items", DisplayMemberPath = "Label", MaxWidth = 460,
                HorizontalAlignment = HorizontalAlignment.Stretch };
            page.Children.Add(match);
            chapter.SelectionChanged += (_, _) => RefreshWorkMatches();
            search.TextChanged += (_, _) => RefreshWorkMatches();
            page.Children.Add(Action("Add work item", () =>
            {
                if (match.SelectedItem is not WorkChoice item) throw new ArgumentException("No matching work item. Change the work category or search.");
                CaptureRates();
                var row = item.Row;
                lines.Add(new AgreementWork(row.Id, row.Code, row.Description, row.Get("unit"),
                    row.SourceReference, row.Parents, SourceRate(row), null));
                DrawLines();
                RefreshWorkMatches();
                return Task.CompletedTask;
            }));
            basis.SelectionChanged += async (_, _) => await Run(() =>
            {
                if (basis.SelectedItem is not string choice || choice.Length == 0 || choice == baseVersion)
                {
                    basis.SelectedItem = baseVersion;
                    return Task.CompletedTask;
                }
                try
                {
                    CaptureRates();
                    var rows = LoadWork(choice);
                    var indexed = rows.ToDictionary(item => item.Row.Id);
                    for (var index = 0; index < lines.Count; index++)
                        lines[index] = lines[index] with
                            { BaseRate = indexed.TryGetValue(lines[index].SourceId, out var row) ? SourceRate(row.Row) : null };
                    baseVersion = choice;
                    available = rows;
                    DrawLines();
                    RefreshWorkMatches();
                }
                catch
                {
                    basis.SelectedItem = baseVersion;
                    throw;
                }
                return Task.CompletedTask;
            });
            if (rates.HasVersion(baseVersion)) available = LoadWork(baseVersion);
        }
        page.Children.Add(schedule);
        DrawLines();
        RefreshWorkMatches();
        if (!editable)
        {
            if (!readOnly && record?.IsFrozen == true)
                page.Children.Add(Action("Start contractor rate revision", () =>
                {
                    workbook.SaveAgreement(path, owner.Id, record, freeze: false, beginRevision: true);
                    ShowAgreement(contractor);
                    return Task.CompletedTask;
                }, true));
            if (catalogueError.Length > 0) ReportStatus(catalogueError);
            else Status.Text = record?.FrozenVersion is { } frozen ? $"Frozen agreement · {frozen}" : "Read-only project.";
            return;
        }
        hasPendingEdit = () => baseVersion != (record?.BaseVersion ?? versions.Last()) ||
            !lines.SequenceEqual(record?.Works ?? []) ||
            lines.Any(item => inputs.TryGetValue(item.SourceId, out var input) && input.Text.Trim() != FormatRate(item.OverrideRate));
        SaveEditor = () => Save(false);
        page.Children.Add(Actions(Action("Save draft", SaveEditor),
            Action("Freeze agreement", async () =>
            {
                var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Freeze these agreement rates?",
                    PrimaryButtonText = "Freeze", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await confirm.ShowAsync() == ContentDialogResult.Primary) await Save(true);
            }, true)));
        page.Children.Insert(page.Children.IndexOf(schedule), Label("Draft agreement. A blank override uses the base rate."));
        Status.Text = "Draft agreement.";

        void CaptureRates()
        {
            var updated = lines.Select(item => inputs.TryGetValue(item.SourceId, out var input)
                ? item with { OverrideRate = ParseOverride(input.Text, item.Code) } : item).ToList();
            lines = updated;
        }

        Task Save(bool freeze)
        {
            CaptureRates();
            var saved = workbook.SaveAgreement(path, owner.Id, new(contractor, baseVersion, record?.Revision ?? 0, lines), freeze);
            ShowAgreement(contractor);
            Status.Text = freeze ? $"Frozen agreement · {saved.FrozenVersion}" : "Draft agreement saved.";
            return Task.CompletedTask;
        }

        void DrawLines()
        {
            schedule.Children.Clear();
            inputs.Clear();
            schedule.Children.Add(SectionHeading("Agreement work items"));
            if (lines.Count == 0)
                schedule.Children.Add(Label(editable ? "No work items yet. Find a work item above and add it." : "No work items in this agreement."));
            foreach (var work in lines)
            {
                var item = new StackPanel { Spacing = 4 };
                item.Children.Add(Label($"{work.Code} · {work.Unit}"));
                foreach (var parent in work.ParentSpecifications) item.Children.Add(Label(parent));
                var specification = Label(work.Specification);
                if (work.ParentSpecifications.Count > 0) specification.FontWeight = Microsoft.UI.Text.FontWeights.Bold;
                item.Children.Add(specification);
                item.Children.Add(Label($"{work.Source} · Base rate INR {FormatRate(work.BaseRate)}"));
                if (editable)
                {
                    var input = AddText(item, "Agreement rate override (INR)", FormatRate(work.OverrideRate));
                    AutomationProperties.SetName(input, $"Agreement rate override for {work.Code} (INR)");
                    inputs[work.SourceId] = input;
                    item.Children.Add(Action($"Remove {work.Code}", () =>
                    {
                        CaptureRates();
                        lines.RemoveAll(entry => entry.SourceId == work.SourceId);
                        DrawLines();
                        RefreshWorkMatches();
                        return Task.CompletedTask;
                    }));
                }
                else item.Children.Add(Label($"Agreement rate INR {FormatRate(work.Rate)}"));
                schedule.Children.Add(item);
            }
        }

        void RefreshWorkMatches()
        {
            if (match is null || search is null || chapter is null) return;
            var query = search.Text.Trim();
            var group = chapter.SelectedValue as string ?? "";
            var included = lines.Select(item => item.SourceId).ToHashSet();
            match.ItemsSource = available.Where(item => !included.Contains(item.Row.Id) &&
                (group.Length == 0 || group == item.Row.Chapter) &&
                (query.Length == 0 || item.Row.Code.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 item.Row.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 item.Row.Parents.Any(value => value.Contains(query, StringComparison.OrdinalIgnoreCase))))
                .Take(75).ToArray();
            match.SelectedIndex = 0;
        }
    }

    private WorkChoice[] LoadWork(string version) => rates.Rows(version)
        .Where(row => row.Category == "Works" && row.DisplayWorkItem && row.Code.Length > 0 && row.Get("unit").Length > 0)
        .Select(row => new WorkChoice(row, $"{row.Code} · {row.Description}")).ToArray();

    private static decimal? SourceRate(RateCardRow row) =>
        decimal.TryParse(row.Get("rate_inr"), NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
            CultureInfo.InvariantCulture, out var rate) && rate >= 0 ? rate : null;

    private static string FormatRate(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static decimal? ParseOverride(string value, string code)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (decimal.TryParse(value.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)) return rate;
        throw new ArgumentException($"Enter a nonnegative decimal for work {code}.");
    }
}
