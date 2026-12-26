using System.Globalization;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record WorkChoice(RateCardRow Row, string Label);
    private sealed record EstimateSource(string Label, ApprovedEstimate Issue);

    private void ShowAgreement(string? selected = null, bool focusContractor = false)
    {
        if (project is null || projectPath is null) return;
        var path = projectPath;
        var owner = project;
        var schedules = workbook.ReadAgreements(path, owner.Id);
        var parties = office.Read().Contractors.Select(item => item.Name).Concat(schedules.Select(item => item.Contractor))
            .Append(owner.Details.Profile.Contractor).Append(IsBuilder ? OwnCompany().Name : "").Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var contractor = selected ?? (owner.Details.Profile.Contractor.Length == 0 && IsBuilder
            ? OwnCompany().Name : owner.Details.Profile.Contractor);
        var record = schedules.FirstOrDefault(item => item.Contractor.Equals(contractor, StringComparison.OrdinalIgnoreCase));
        var versions = rates.Versions();
        var baseVersion = record?.BaseVersion ?? versions.Last();
        var page = Show("agreement", "Agreement schedule", ProjectBreadcrumbs());
        var details = WorkspaceSection("Contractor and rate basis");
        var reports = WorkspaceSection("Reports and quotes");
        var agreementFields = FormFields(details);
        var partyPicker = AddChoice(agreementFields, "Contractor", contractor, parties);
        page.Children.Add(contractor.Length == 0 ? SectionLayout(details) :
            Compose(WorkspaceComposition.MainAndAside, details, reports));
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
        var specifications = owner.Details.Profile.Specifications ?? [];
        var scoped = specifications.Count > 0;
        var catalogueError = "";
        var chapters = editable && !scoped ? ReadRateChapters(out catalogueError) : null;
        if (editable && !scoped && chapters is null)
        {
            editable = false;
            page.Children.Add(Label(catalogueError));
        }
        var basis = AddChoice(agreementFields, "Base rate version", baseVersion, versions);
        basis.IsEnabled = editable;
        var lines = (record?.Works ?? []).ToList();
        var inputs = new Dictionary<string, TextBox>();
        var quantities = new Dictionary<string, TextBox>();
        var rateList = record?.RateList;
        var contractorId = IsBuilder && contractor.Equals(OwnCompany().Name, StringComparison.OrdinalIgnoreCase) ? OwnRatesId
            : office.Read().Contractors.FirstOrDefault(item => item.Name.Equals(contractor, StringComparison.OrdinalIgnoreCase))?.Id ?? "";
        var rateVersions = contractorRates.Versions(contractorId).Reverse().ToArray();
        var rateCaption = Label(rateList is null ? "" : $"Contractor rates applied: {rateList}");
        var schedule = new StackPanel { Spacing = 12 };
        var comparisonRows = new StackPanel { Spacing = WorkspaceSpacing.Micro };
        var comparisonCaption = Label("");
        var comparisonSources = LoadApprovedSources();
        var comparisonPicker = new ComboBox { Header = "Approved estimate", ItemsSource = comparisonSources, DisplayMemberPath = "Label",
            SelectedIndex = comparisonSources.Length > 0 ? 0 : -1, MinWidth = 320 };
        comparisonPicker.SelectionChanged += (_, _) => DrawComparison();
        WorkChoice[] available = [];
        ComboBox? match = null;
        ComboBox? chapter = null;
        TextBox? search = null;
        var finder = new StackPanel { Spacing = WorkspaceSpacing.Related };
        if (editable && !scoped)
        {
            AddFromEstimate();
            chapter = new ComboBox { Header = "Work category", ItemsSource = chapters,
                DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedIndex = 0 };
            var searchFields = FormFields(finder);
            chapter.HorizontalAlignment = HorizontalAlignment.Stretch;
            searchFields.Children.Add(chapter);
            search = AddText(searchFields, "Find work code or specification", "");
            match = new ComboBox { Header = "Matching work items", DisplayMemberPath = "Label", MaxWidth = 460,
                HorizontalAlignment = HorizontalAlignment.Stretch };
            finder.Children.Add(match);
            chapter.SelectionChanged += (_, _) => RefreshWorkMatches();
            search.TextChanged += (_, _) => RefreshWorkMatches();
            finder.Children.Add(Action("Add work item", () =>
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
            if (rates.HasVersion(baseVersion)) available = LoadWork(baseVersion);
        }
        if (editable && scoped)
        {
            page.Children.Add(Label("This contractor schedule uses the project's selected specifications."));
            if (rates.HasVersion(baseVersion)) available = LoadWork(baseVersion);
            AddFromEstimate();
            if (record is null) lines.AddRange(ProjectWorks());
            page.Children.Add(Action("Add missing specifications", () =>
            {
                CaptureRates();
                var included = lines.Select(item => item.SourceId).ToHashSet();
                lines.AddRange(ProjectWorks().Where(item => included.Add(item.SourceId)));
                DrawLines();
                return Task.CompletedTask;
            }));
        }
        if (editable)
        {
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
        }
        if (editable)
        {
            if (rateVersions.Length == 0)
                details.Children.Add(Label(IsBuilder ? "No rate list yet. Publish one under Rates, My rate lists."
                    : "This contractor has no rate list. Add one under Office, Contractors."));
            else
            {
                var picker = new ComboBox { Header = "Contractor rate list", ItemsSource = rateVersions,
                    DisplayMemberPath = nameof(ContractorRateVersion.Label), SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
                details.Children.Add(picker);
                details.Children.Add(Action("Apply contractor rates", () =>
                {
                    if (picker.SelectedItem is not ContractorRateVersion version) return Task.CompletedTask;
                    CaptureRates();
                    // Without selected specifications, SOR works in the list but not yet in the agreement are added first.
                    if (!scoped)
                    {
                        var rows = available.ToDictionary(item => item.Row.Id, item => item.Row);
                        var included = lines.Select(item => item.SourceId).ToHashSet();
                        foreach (var line in version.Lines)
                            if (rows.TryGetValue(line.ItemId, out var row) && included.Add(row.Id))
                                lines.Add(new AgreementWork(row.Id, row.Code, row.Description, row.Get("unit"), row.SourceReference,
                                    row.Parents, SourceRate(row), null));
                    }
                    var priced = 0;
                    for (var index = 0; index < lines.Count; index++)
                        if (version.Lines.FirstOrDefault(line => line.Prices(lines[index])) is { } agreed)
                        {
                            lines[index] = lines[index] with { OverrideRate = agreed.Rate };
                            priced++;
                        }
                    rateList = version.Label;
                    rateCaption.Text = $"Contractor rates applied: {rateList}";
                    DrawLines();
                    RefreshWorkMatches();
                    ReportStatus($"Applied {priced} of {lines.Count} works from rate list v{version.Number}. Review and save.");
                    return Task.CompletedTask;
                }));
            }
        }
        if (record?.RateList is not null || rateVersions.Length > 0) details.Children.Add(rateCaption);
        // Exports the schedule as shown, including unsaved agreed rates on a draft (marked DRAFT).
        reports.Children.Add(Actions(ReportButtons(() =>
        {
            if (editable) CaptureRates();
            var current = editable || record is null
                ? new AgreementSchedule(contractor, baseVersion, record?.Revision ?? 0, lines.ToArray()) { ContractorCode = record?.ContractorCode }
                : record;
            return Esti.Infrastructure.Reports.ProjectReports.Agreement(owner.Details, current);
        }, () => $"{owner.Details.Name} - Agreement {record?.FrozenVersion ?? contractor}")));
        page.Children.Add(schedule);
        if (editable) page.Children.Add(MarketPicker("Add to agreement", (market, type) =>
        {
            CaptureRates();
            var id = $"market:{market.Code}:{type}";
            if (lines.Any(item => item.SourceId == id)) throw new ArgumentException($"{market.Name} is already in this agreement.");
            lines.Add(new AgreementWork(id, market.Code, market.Description(type), market.Unit, MarketSource(type), [], market.BillingRate(type), null));
            DrawLines();
        }));
        page.Children.Add(ComparisonSection());
        if (editable && !scoped) page.Children.Add(new Expander { Header = "Find SOR work", Content = finder, IsExpanded = lines.Count == 0,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });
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
        var initialLines = lines.ToArray();
        hasPendingEdit = () => rateList != record?.RateList || baseVersion != (record?.BaseVersion ?? versions.Last()) ||
            !lines.SequenceEqual(initialLines) ||
            lines.Any(item => inputs.TryGetValue(item.SourceId, out var input) && input.Text.Trim() != FormatRate(item.OverrideRate)) ||
            lines.Any(item => quantities.TryGetValue(item.SourceId, out var input) && input.Text.Trim() != FormatRate(item.Quantity));
        SaveEditor = () => Save(false);
        reports.Children.Add(Actions(Action("Quote request…", async () =>
        {
            if (lines.Count == 0) throw new ArgumentException("Add work items before exporting a quote request.");
            var output = await PickSave(".csv", "Contractor quote CSV", "Contractor quote request");
            if (output is null) return;
            ContractorQuoteCsv.Export(output, owner.Id, contractor, lines);
            ReportStatus("Quote request exported with blank rate cells.");
        }), Action("Import quote…", async () =>
        {
            var input = await PickOpen(".csv");
            if (input is null) return;
            CaptureRates();
            var quoted = ContractorQuoteCsv.Read(input, owner.Id, contractor, lines);
            lines = lines.Select(item => quoted.TryGetValue(item.SourceId, out var rate) ? item with { OverrideRate = rate } : item).ToList();
            DrawLines();
            ReportStatus($"Applied {quoted.Count} quoted rates to the draft. Review and save.");
        })));
        SetFormActions(Action("Save draft", SaveEditor),
            Action("Freeze agreement", async () =>
            {
                RequireRole(UserRole.Manager, "freeze an agreement");
                var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Freeze these agreement rates?",
                    PrimaryButtonText = "Freeze", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirm) == ContentDialogResult.Primary) await Save(true);
            }, true));
        page.Children.Insert(page.Children.IndexOf(schedule), Label("Draft agreement. A blank override uses the base rate."));
        Status.Text = "Draft agreement.";

        IEnumerable<AgreementWork> ProjectWorks()
        {
            Dictionary<string, RateCardRow> source = [];
            try
            {
                if (rates.HasVersion(baseVersion)) source = rates.Rows(baseVersion)
                    .Where(row => row.Category == "Works").ToDictionary(row => row.Id);
            }
            catch (IOException) { ReportStatus("SOR files are unavailable. Enter or import rates for the selected specifications."); }
            return specifications.OrderBy(item => item.Category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Code, StringComparer.OrdinalIgnoreCase)
                .Select(item => new AgreementWork(item.SourceId, item.Code, item.Specification, item.Unit, item.Source,
                    item.ParentSpecifications, source.TryGetValue(item.SourceId, out var row) ? SourceRate(row) : null, null));
        }

        void CaptureRates()
        {
            var updated = lines.Select(item => inputs.TryGetValue(item.SourceId, out var input)
                ? item with { OverrideRate = ParseOverride(input.Text, item.Code), Quantity = ParseQuantity(quantities[item.SourceId].Text, item.Code) }
                : item).ToList();
            lines = updated;
        }

        Task Save(bool freeze)
        {
            CaptureRates();
            var saved = workbook.SaveAgreement(path, owner.Id, new(contractor, baseVersion, record?.Revision ?? 0, lines) { RateList = rateList }, freeze);
            ShowAgreement(contractor);
            Status.Text = freeze ? $"Frozen agreement · {saved.FrozenVersion}" : "Draft agreement saved.";
            return Task.CompletedTask;
        }

        // Agreement schedule as a table: Sl | Code | Specification | Unit | SOR rate | Agreed rate | (remove)
        void DrawLines()
        {
            schedule.Children.Clear();
            inputs.Clear();
            quantities.Clear();
            schedule.Children.Add(SectionHeading($"Agreement work items · {baseVersion} SOR"));
            if (lines.Count == 0)
            {
                schedule.Children.Add(Label(editable ? "No work items yet. Add them from an approved estimate or find them below." : "No work items in this agreement."));
                DrawComparison();
                return;
            }
            GridLength[] widths = [new(44), new(84), new(1, GridUnitType.Star), new(64), new(110), new(140), new(110), new(editable ? 52 : 0)];
            Grid TableRow()
            {
                var grid = new Grid();
                foreach (var width in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
                return grid;
            }
            var table = new StackPanel();
            var head = TableRow();
            head.BorderThickness = new Thickness(0, 1, 0, 0);
            head.BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"];
            string[] titles = ["Sl", "Code", "Specification", "Unit", "Base rate", editable ? "Agreed rate (blank = base)" : "Agreed rate", "Agreed quantity", ""];
            for (var column = 0; column < titles.Length - (editable ? 0 : 1); column++)
                head.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(titles[column], true), column, header: true, right: column >= 4));
            table.Children.Add(head);
            foreach (var (work, number) in lines.Select((work, index) => (work, index + 1)))
            {
                var row = TableRow();
                row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(number.ToString(CultureInfo.InvariantCulture)), 0));
                row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(work.Code, true), 1));
                var text = new StackPanel { Spacing = 2 };
                if (work.ParentSpecifications.Count > 0)
                    text.Children.Add(MeasurementBook.Text(MeasurementBook.Reflow(string.Join(" ", work.ParentSpecifications))));
                text.Children.Add(MeasurementBook.Text(MeasurementBook.Reflow(work.Specification), work.ParentSpecifications.Count > 0));
                row.Children.Add(MeasurementBook.Cell(text, 2));
                row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(work.Unit), 3));
                row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Money(work.BaseRate)), 4, right: true));
                if (editable)
                {
                    var input = new TextBox { Text = FormatRate(work.OverrideRate), PlaceholderText = MeasurementBook.Money(work.BaseRate),
                        TextAlignment = TextAlignment.Right, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
                    AutomationProperties.SetName(input, $"Agreed rate for {work.Code} (₹)");
                    inputs[work.SourceId] = input;
                    row.Children.Add(MeasurementBook.Cell(input, 5));
                    var quantity = new TextBox { Text = FormatRate(work.Quantity), TextAlignment = TextAlignment.Right, MinWidth = 0,
                        VerticalAlignment = VerticalAlignment.Center };
                    AutomationProperties.SetName(quantity, $"Agreed quantity for {work.Code}");
                    quantities[work.SourceId] = quantity;
                    row.Children.Add(MeasurementBook.Cell(quantity, 6));
                    var remove = new Button { MinWidth = CarbonDesktop.CompactControlHeight, MinHeight = CarbonDesktop.CompactControlHeight,
                        Padding = new Thickness(WorkspaceSpacing.Micro) };
                    CarbonButtons.Ghost(remove, danger: true);
                    CarbonActionIcons.SetMeasurementIcon(remove, true, $"Remove {work.Code}");
                    remove.Click += async (_, _) => await Run(() =>
                    {
                        CaptureRates();
                        lines.RemoveAll(entry => entry.SourceId == work.SourceId);
                        DrawLines();
                        RefreshWorkMatches();
                        return Task.CompletedTask;
                    });
                    row.Children.Add(MeasurementBook.Cell(remove, 7));
                }
                else
                {
                    row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Money(work.Rate), work.OverrideRate is not null), 5, right: true));
                    row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Quantity(work.Quantity)), 6, right: true));
                }
                table.Children.Add(row);
            }
            var scroller = new ScrollViewer { Content = table, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            scroller.SizeChanged += (_, args) => table.Width = Math.Max(880, args.NewSize.Width);
            schedule.Children.Add(scroller);
            DrawComparison();
        }

        EstimateSource[] LoadApprovedSources() => workbook.ListEstimates(path, owner.Id)
            .Select(estimate => (estimate, issue: workbook.ReadApprovals(path, owner.Id, estimate.Id).FirstOrDefault()))
            .Where(pair => pair.issue is not null)
            .Select(pair => new EstimateSource($"{pair.estimate.Details.Name} · approved revision {pair.issue!.Revision}", pair.issue))
            .ToArray();

        // What the approved estimate priced against what this agreement would cost for the same quantities.
        StackPanel ComparisonSection()
        {
            var section = new StackPanel { Spacing = WorkspaceSpacing.Related };
            section.Children.Add(SectionHeading("Compare with the approved estimate"));
            section.Children.Add(WorkspaceDivider());
            if (comparisonSources.Length == 0)
            {
                section.Children.Add(Label("Approve an estimate in Pricing and issue to compare its quantities and rates with this agreement."));
                return section;
            }
            // An editable agreement shares the picker in "Add from an approved estimate" above, so only a caption shows here.
            section.Children.Add(editable ? comparisonCaption : comparisonPicker);
            section.Children.Add(comparisonRows);
            return section;
        }

        void DrawComparison()
        {
            comparisonRows.Children.Clear();
            if (comparisonPicker.SelectedItem is not EstimateSource source) return;
            comparisonCaption.Text = $"Compared with {source.Label}.";
            // Use the rates as typed, so the comparison follows unsaved overrides on a draft.
            var current = lines.Select(item =>
            {
                if (!inputs.TryGetValue(item.SourceId, out var input)) return item;
                try { return item with { OverrideRate = ParseOverride(input.Text, item.Code) }; }
                catch (ArgumentException) { return item; }
            }).ToArray();
            var comparison = AgreementComparer.Compare(source.Issue, new AgreementSchedule(contractor, baseVersion, record?.Revision ?? 0, current));
            var compared = comparison.Count(ComparisonStatus.Compared);
            comparisonRows.Children.Add(Label($"{compared} of {source.Issue.Pricing.Lines.Count} estimate lines compared. " +
                $"Amounts in ₹. Estimate {MeasurementBook.Money(comparison.EstimateTotal)} · Agreement {MeasurementBook.Money(comparison.AgreedTotal)} · " +
                (comparison.Difference == 0 ? "No difference." : $"{(comparison.Difference < 0 ? "Saving" : "Excess")} {MeasurementBook.Money(Math.Abs(comparison.Difference))}.")));
            var attention = comparison.Lines.Where(line => line.Status != ComparisonStatus.Compared).ToArray();
            if (attention.Length == 0)
            {
                comparisonRows.Children.Add(Label("Every estimate work is in this agreement with a rate."));
                return;
            }
            comparisonRows.Children.Add(Label($"{attention.Length} item(s) need attention before billing:"));
            foreach (var line in attention)
                comparisonRows.Children.Add(Label($"{line.Code} · {line.Description} — " + line.Status switch
                {
                    ComparisonStatus.NotInAgreement => "priced in the estimate but not in this agreement. Use Add its SOR works.",
                    ComparisonStatus.NotInEstimate => "in the agreement but not priced in the estimate.",
                    ComparisonStatus.NoAgreedRate => "has no agreed or SOR rate, or its estimate amount is incomplete.",
                    _ => "a custom estimate item, which has no SOR row and cannot be agreed here."
                }));
        }

        // Fill the agreement from an approved estimate: each SOR work it prices becomes an agreement item at the
        // agreement's base version. Custom items and works missing from that version are reported, not added.
        void AddFromEstimate()
        {
            var approved = comparisonSources;
            var picker = comparisonPicker;
            var add = Action("Add its SOR works", () =>
            {
                if (picker.SelectedItem is not EstimateSource source) throw new ArgumentException("Approve an estimate first.");
                CaptureRates();
                var rows = available.ToDictionary(item => item.Row.Id, item => item.Row);
                var included = lines.Select(item => item.SourceId).ToHashSet();
                int added = 0, skipped = 0;
                foreach (var item in source.Issue.Draft.Items)
                {
                    // Pinned SOR works record their catalogue row as "<source> · <row id>".
                    var rowId = AgreementComparer.RowId(source.Issue, item);
                    if (rowId is null || !rows.TryGetValue(rowId, out var row)) { skipped++; continue; }
                    if (!included.Add(row.Id)) continue;
                    lines.Add(new AgreementWork(row.Id, row.Code, row.Description, row.Get("unit"), row.SourceReference, row.Parents, SourceRate(row), null));
                    added++;
                }
                // The estimate's quantity is what was agreed, where the schedule does not already say otherwise.
                var priced = AgreementComparer.Compare(source.Issue, new AgreementSchedule(contractor, baseVersion, 0, lines.ToArray())).Lines
                    .Where(line => line.EstimateQuantity is not null).ToDictionary(line => line.SourceId, line => line.EstimateQuantity);
                lines = lines.Select(item => item.Quantity is null && priced.TryGetValue(item.SourceId, out var quantity)
                    ? item with { Quantity = quantity } : item).ToList();
                DrawLines();
                RefreshWorkMatches();
                ReportStatus(skipped == 0 ? $"Added {added} work item(s) from the estimate."
                    : $"Added {added} work item(s). {skipped} item(s) are custom or not in the {baseVersion} SOR.");
                return Task.CompletedTask;
            });
            add.IsEnabled = approved.Length > 0;
            page.Children.Add(new StackPanel { Spacing = 8, Children =
            {
                SectionHeading("Add from an approved estimate"),
                Label(approved.Length > 0 ? "Each SOR work the estimate prices is added at this agreement's rate version. Agreed rates start blank, so the SOR rate applies until you enter one."
                    : "No approved estimates yet. Approve an estimate to add its works here, or find SOR works below."),
                picker, add
            } });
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

    private static decimal? ParseQuantity(string value, string code)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return decimal.TryParse(value.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var quantity) && quantity >= 0
            ? quantity : throw new ArgumentException($"Enter the agreed quantity for {code} as a number, or leave it blank.");
    }

    private static decimal? ParseOverride(string value, string code)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (decimal.TryParse(value.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)) return rate;
        throw new ArgumentException($"Enter a nonnegative decimal for work {code}.");
    }
}
