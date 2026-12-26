using Esti.Infrastructure;
using System.Globalization;
using System.Text.Json;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    /// <summary>Running account bills for one contractor, priced at their frozen agreement.</summary>
    private void ShowBilling(string? selected = null)
    {
        if (project is null || projectPath is null) return;
        var path = projectPath;
        var owner = project;
        var page = Show("billing", "RA bills", ProjectBreadcrumbs());
        page.Children.Add(Actions(Action("From site", () => ShowSite(SiteKinds[SiteProjects.BillKind])), Action("Open bill file…", OpenBillFile)));
        var agreements = workbook.ReadAgreements(path, owner.Id).Where(item => item.FrozenVersions().Any()).ToArray();
        if (agreements.Length == 0)
        {
            page.Children.Add(EmptyState("receipt", "Bills are priced at a contractor's frozen agreement. Freeze an agreement first."));
            page.Children.Add(Action("Open agreement", () => { ShowAgreement(); return Task.CompletedTask; }, true));
            return;
        }
        var contractor = agreements.FirstOrDefault(item => item.Contractor.Equals(selected ?? owner.Details.Profile.Contractor,
            StringComparison.OrdinalIgnoreCase))?.Contractor ?? agreements[0].Contractor;
        var agreement = agreements.First(item => item.Contractor == contractor);
        var selection = WorkspaceSection("Contractor and agreement");
        var newBill = WorkspaceSection("Create a bill");
        var picker = new ComboBox { Header = "Contractor", ItemsSource = agreements.Select(item => item.Contractor).ToArray(),
            SelectedItem = contractor, HorizontalAlignment = HorizontalAlignment.Stretch };
        picker.SelectionChanged += async (_, _) => await Run(() =>
        {
            if (picker.SelectedItem is string choice && choice != contractor) ShowBilling(choice);
            return Task.CompletedTask;
        });
        selection.Children.Add(picker);
        var current = agreement.FrozenVersions().Last().FrozenVersion!;
        selection.Children.Add(Label($"New bills are priced at agreement {current} (base SOR {agreement.FrozenVersions().Last().BaseVersion})."
            + (agreement.IsFrozen ? "" : " A revision of this agreement is in draft; freeze it to bill at the revised rates.")));

        var bills = workbook.ReadBills(path, owner.Id).Where(item => item.Contractor.Equals(contractor, StringComparison.OrdinalIgnoreCase)).ToArray();
        var draft = bills.FirstOrDefault(item => !item.Final);
        page.Children.Add(!readOnly && draft is null ? SectionLayout(selection, newBill) : SectionLayout(selection));
        if (!readOnly && draft is null)
        {
            var date = new CalendarDatePicker { Header = "Bill date", Date = DateTimeOffset.Now.Date, MinWidth = 200 };
            newBill.Children.Add(date);
            newBill.Children.Add(Action($"New RA bill {bills.Length + 1}", () =>
            {
                if (date.Date is not { } chosen) throw new ArgumentException("Choose the bill date.");
                var created = workbook.CreateBill(path, owner.Id, contractor,
                    DateOnly.FromDateTime(chosen.Date).ToString(RaBill.DateFormat, CultureInfo.InvariantCulture));
                ShowBill(created);
                return Task.CompletedTask;
            }, true));
        }
        page.Children.Add(SectionHeading("Bills"));
        if (bills.Length == 0)
        {
            page.Children.Add(EmptyState("receipt", "No bills yet."));
            return;
        }
        // No. | Date | Agreement | Status | This bill | Up to date | (open)
        GridLength[] widths = [new(56), new(110), new(1, GridUnitType.Star), new(150), new(130), new(130), new(96)];
        Grid TableRow()
        {
            var grid = new Grid();
            foreach (var width in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            return grid;
        }
        var table = new StackPanel();
        var head = TableRow();
        string[] titles = ["No.", "Date", "Agreement", "Status", "This bill", "Up to date", ""];
        for (var column = 0; column < titles.Length; column++)
            head.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(titles[column], true), column, header: true, right: column is 4 or 5));
        table.Children.Add(head);
        foreach (var bill in bills.OrderByDescending(item => item.Number))
        {
            var lines = bill.Final ? bill.Lines : PriceBill(path, owner.Id, bill, bills);
            var row = TableRow();
            row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(bill.Number.ToString(CultureInfo.InvariantCulture), true), 0));
            row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(FormatBillDate(bill.BillDate)), 1));
            row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(bill.AgreementVersion), 2));
            row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(bill.Final ? $"Final · {bill.CertifiedBy}" : "Draft"), 3));
            row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Money(Sum(lines, line => line.ThisAmount))), 4, right: true));
            row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Money(Sum(lines, line => line.UpToDateAmount()))), 5, right: true));
            var open = new Button { Content = bill.Final ? "View" : "Open", MinWidth = 0 };
            CarbonButtons.Ghost(open);
            CarbonActionIcons.SetLabel(open, bill.Final ? "View" : "Open");
            AutomationProperties.SetName(open, $"{(bill.Final ? "View" : "Open")} RA bill {bill.Number}");
            open.Click += async (_, _) => await Run(async () => { if (await CanLeave()) ShowBill(bill); });
            row.Children.Add(MeasurementBook.Cell(open, 6));
            table.Children.Add(row);
        }
        page.Children.Add(Wide(table, 820));
        var recentFinalBills = bills.Where(bill => bill.Final).OrderBy(bill => bill.Number)
            .Select(bill => (bill.Number, Amount: Sum(bill.Lines, line => line.ThisAmount)))
            .Where(item => item.Amount.HasValue).TakeLast(12)
            .Select(item => ($"RA {item.Number}", item.Amount.GetValueOrDefault())).ToArray();
        if (recentFinalBills.Length > 1)
            page.Children.Add(WorkspaceCharts.Columns("Recent final bill amounts (₹)", recentFinalBills));
    }

    private IReadOnlyList<BillLine> PriceBill(string path, string projectId, RaBill bill, IEnumerable<RaBill> all) =>
        BillPricing.Calculate(bill, workbook.BillAgreement(path, projectId, bill),
            all.Where(item => item.Contractor.Equals(bill.Contractor, StringComparison.OrdinalIgnoreCase)));

    private static decimal? Sum(IEnumerable<BillLine> lines, Func<BillLine, decimal?> value)
    {
        decimal total = 0;
        foreach (var line in lines)
        {
            if (value(line) is not { } amount) return null;
            total += amount;
        }
        return total;
    }

    private static string FormatBillDate(string iso) =>
        DateOnly.TryParseExact(iso, RaBill.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : iso;

    private static ScrollViewer Wide(FrameworkElement table, double minimum)
    {
        var scroller = new ScrollViewer { Content = table, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        scroller.SizeChanged += (_, args) => table.Width = Math.Max(minimum, args.NewSize.Width);
        return scroller;
    }

    /// <summary>One bill: measurement book of executed work (drafts) and the bill abstract.</summary>
    private void ShowBill(RaBill bill)
    {
        var path = projectPath!;
        var owner = project!;
        var agreement = workbook.BillAgreement(path, owner.Id, bill);
        var all = workbook.ReadBills(path, owner.Id);
        var earlier = all.Where(item => item.Contractor.Equals(bill.Contractor, StringComparison.OrdinalIgnoreCase)).ToArray();
        var page = Show("bill", $"RA bill {bill.Number} · {bill.Contractor}",
            [.. ProjectBreadcrumbs(), new("RA bills", () => ShowBilling(bill.Contractor))], $"RA bill {bill.Number}");
        var editable = !readOnly && !bill.Final;
        page.Children.Add(Label($"Agreement {bill.AgreementVersion} · base SOR {agreement.BaseVersion}. "
            + (bill.Final ? $"Final, certified by {bill.CertifiedBy}{(bill.FinalisedAt is { } at ? $" on {at.ToLocalTime():d MMM yyyy}" : "")}."
                : "Draft. Measure the work executed since the previous bill.")));
        DateOnly.TryParseExact(bill.BillDate, RaBill.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var billDate);
        var date = new CalendarDatePicker { Header = "Bill date", Date = new DateTimeOffset(billDate.ToDateTime(TimeOnly.MinValue)),
            IsEnabled = editable, MinWidth = 200 };
        string DateText() => date.Date is { } chosen
            ? DateOnly.FromDateTime(chosen.Date).ToString(RaBill.DateFormat, CultureInfo.InvariantCulture) : bill.BillDate;

        // Every agreement item is a measurement-book item; the template follows its unit.
        var billable = BillPricing.Works(bill, agreement, earlier);
        var works = billable.ToDictionary(work => work.SourceId);
        var items = billable.Select(work => bill.Items.FirstOrDefault(item => item.SourceId == work.SourceId)
            ?? new BillItem(work.SourceId, MeasurementTemplate.Suggest(work.Unit, string.Join(" ", work.ParentSpecifications.Append(work.Specification))).Key, []))
            .Select(item => BillPricing.Sheet(item, MeasurementBook.Reflow(works[item.SourceId].Specification))).ToArray();
        var uses = new List<(MappedUse Use, Func<MappedUse> Read, FrameworkElement View)>();
        MappedUse[] Uses() => uses.Select(entry => entry.Read()).ToArray();
        RaBill Compose(DraftEstimate sheet) => bill with
        {
            BillDate = DateText(),
            Items = sheet.Items.Where(item => item.Rows.Count > 0).Select(item => new BillItem(item.Id, item.Template, item.Rows)).ToArray()
        };
        // The bill with the dimensions typed for its mapped items written into its items.
        RaBill Measured(DraftEstimate sheet)
        {
            var composed = Compose(sheet) with { Uses = Uses() };
            return composed with { Items = BillPricing.ApplyUses(composed.Uses, billable, composed.Items) };
        }
        var abstractPanel = new StackPanel { Spacing = 8 };
        var book = new MeasurementBook(new DraftEstimate(bill.Version, items), editable,
            item => (works[item.Id].Code, MeasurementBook.Reflow(string.Join(" ", works[item.Id].ParentSpecifications))),
            sheet => BillPricing.Calculate(Compose(sheet), agreement, earlier).Where(line => works.ContainsKey(line.SourceId))
                .ToDictionary(line => line.SourceId, line => new BookPrice(line.Unit, line.Rate, line.ThisAmount, line.Status)),
            openDetails: null, quantityHeader: "This bill quantity", emptyIsZero: true);

        var commands = new List<Button>();
        var details = WorkspaceSection("Bill parameters");
        var billFields = FormFields(details);
        date.HorizontalAlignment = HorizontalAlignment.Stretch;
        billFields.Children.Add(date);
        if (editable) details.Children.Add(AdditionalItems(bill, path, owner.Id, () => Measured(book.Read())));
        else if (bill.Additions.Count > 0) details.Children.Add(Label($"{bill.Additions.Count} additional item(s) first billed here."));
        TabView? billTabs = null;
        // Exports what is on screen: a draft's unsaved measurements are included and marked DRAFT.
        var exports = ReportButtons(() =>
        {
            var current = bill.Final ? bill : Measured(book.Read());
            var lines = bill.Final ? bill.Lines : BillPricing.Calculate(current, agreement, earlier);
            return Esti.Infrastructure.Reports.ProjectReports.Bill(owner.Details, current, lines, agreement);
        }, () => $"{owner.Details.Name} - RA bill {bill.Number}");
        if (editable)
        {
            SaveEditor = () =>
            {
                var saved = workbook.SaveBill(path, owner.Id, Measured(book.Read()));
                ShowBill(saved);
                ReportStatus($"RA bill {saved.Number} saved.");
                return Task.CompletedTask;
            };
            var storedUses = JsonSerializer.Serialize(bill.Uses);
            bool Changed() => book.Changed() || DateText() != bill.BillDate || JsonSerializer.Serialize(Uses()) != storedUses;
            hasPendingEdit = Changed;
            var certifier = AddText(billFields, "Certified by", owner.Details.Profile.CheckedBy);
            AutomationProperties.SetIsRequiredForForm(certifier, true);
            var confirmation = WorkspaceSection("Confirm finalisation");
            confirmation.Visibility = Visibility.Collapsed;
            confirmation.Children.Add(Label("A final bill is locked. Its measurements and amounts carry forward to subsequent bills."));
            details.Children.Add(confirmation);
            Button? prepare = null;
            var cancel = Action("Cancel finalisation", () =>
            {
                confirmation.Visibility = Visibility.Collapsed;
                prepare?.Focus(FocusState.Programmatic);
                return Task.CompletedTask;
            });
            var confirm = Action("Confirm finalisation", () =>
            {
                var certifiedBy = certifier.Text.Trim();
                if (!CheckRequiredName(certifier, "Enter the certifier before finalising the bill.")) return Task.CompletedTask;
                var saved = Changed() ? workbook.SaveBill(path, owner.Id, Measured(book.Read())) : bill;
                var final = workbook.FinaliseBill(path, owner.Id, saved, certifiedBy);
                ShowBill(final);
                ReportStatus($"RA bill {final.Number} is final.");
                return Task.CompletedTask;
            }, true);
            confirmation.Children.Add(Actions(cancel, confirm));
            prepare = Action("Finalise bill", () =>
            {
                RequireRole(UserRole.Manager, "finalise a bill");
                if (billTabs is not null) billTabs.SelectedIndex = 0;
                if (!CheckRequiredName(certifier, "Enter the certifier before finalising the bill.")) return Task.CompletedTask;
                confirmation.Visibility = Visibility.Visible;
                DispatcherQueue.TryEnqueue(() => cancel.Focus(FocusState.Programmatic));
                return Task.CompletedTask;
            });
            commands.Add(prepare);
            commands.Add(Action("Discard draft", async () =>
            {
                var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = $"Discard draft RA bill {bill.Number}?",
                    Content = Label("Its measurements are deleted. This cannot be undone."),
                    PrimaryButtonText = "Discard", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
                workbook.DiscardBill(path, owner.Id, bill);
                hasPendingEdit = null;
                ShowBilling(bill.Contractor);
                ReportStatus($"Draft RA bill {bill.Number} discarded.");
            }));
        }
        if (commands.Count > 0)
        {
            commands.Add(Action("Save bill", SaveEditor!, true));
            SetFormActions([.. commands]);
        }
        var reports = WorkspaceSection("Reports");
        reports.Children.Add(Actions([.. exports, Action("Export bill file…", () =>
        {
            var current = bill.Final ? bill : Measured(book.Read());
            return ExportBillFile(current, bill.Final ? bill.Lines : BillPricing.Calculate(current, agreement, earlier));
        })]));
        var billDetails = SectionLayout(details);
        var mapped = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var tables = new StackPanel { Spacing = WorkspaceSpacing.Related };
        if (editable)
        {
            var saved = MappedItems.Read().Select(item => new MappedChoice(item)).ToArray();
            var picker = new ComboBox { Header = "Mapped item", ItemsSource = saved, DisplayMemberPath = nameof(MappedChoice.Label),
                PlaceholderText = saved.Length == 0 ? $"Define one under {(IsBuilder ? "Rates" : "Reference")}, Mapped items" : "Choose a mapped item", MinWidth = 420 };
            mapped.Children.Add(picker);
            mapped.Children.Add(Actions(Action("Add to bill", () =>
            {
                if (picker.SelectedItem is not MappedChoice choice) throw new ArgumentException("Choose a mapped item.");
                if (choice.Item.Outputs.All(output => BillPricing.Match(output.Source!, billable) is null))
                    throw new ArgumentException($"None of the items of {choice.Item.Name} is in agreement {bill.AgreementVersion}.");
                AddTable(new MappedUse(Guid.NewGuid().ToString("N"), choice.Item, []));
                DrawAbstract();
                return Task.CompletedTask;
            }, true)));
        }
        mapped.Children.Add(tables);
        foreach (var use in bill.Uses) AddTable(use);
        var tabs = new List<(string, FrameworkElement)> { ("Bill details", billDetails) };
        if (editable || bill.Uses.Count > 0) tabs.Add(("Mapped items", mapped));
        if (editable || bill.Items.Count > 0) tabs.Add(("Measurements", book.View));
        tabs.Add(("Abstract", abstractPanel));
        billTabs = WorkspaceTabs("RA bill sections", [.. tabs]);
        page.Children.Add(billTabs);
        page.Children.Add(reports);
        void AddTable(MappedUse use)
        {
            (FrameworkElement View, Func<MappedUse> Read) table = default;
            table = DimensionTable(use, editable, () => DrawAbstract(),
                source => BillPricing.Match(source, billable) is { } work ? work.Code : "not in the agreement, not billed",
                "this bill", "Its dimension rows and the quantities they gave are removed from the bill.", () =>
                {
                    uses.RemoveAll(entry => entry.View == table.View);
                    tables.Children.Remove(table.View);
                    DrawAbstract();
                });
            uses.Add((use, table.Read, table.View));
            tables.Children.Add(table.View);
        }
        void DrawAbstract()
        {
            abstractPanel.Children.Clear();
            try
            {
                var lines = bill.Final ? bill.Lines : BillPricing.Calculate(Measured(book.Read()), agreement, earlier);
                abstractPanel.Children.Add(BillAbstract(lines));
            }
            catch (ArgumentException problem) { abstractPanel.Children.Add(Label(problem.Message)); }
        }
        book.Updated += DrawAbstract;
        DrawAbstract();
    }

    /// <summary>Work outside the agreement, added to this draft with its own rate and then measured like any other item.</summary>
    private StackPanel AdditionalItems(RaBill bill, string path, string projectId, Func<RaBill> draft)
    {
        var section = new StackPanel { Spacing = WorkspaceSpacing.Related };
        section.Children.Add(SectionHeading("Additional items"));
        section.Children.Add(Label("Approved additional work is listed with the items to measure. Raise or check it under Additional work."));
        void Store(IReadOnlyList<AdditionalItem> additions, IReadOnlyList<BillItem> items, string done)
        {
            var saved = workbook.SaveBill(path, projectId, draft() with { Additions = additions, Items = items });
            ShowBill(saved);
            ReportStatus(done);
        }
        foreach (var added in bill.Additions)
        {
            var line = new StackPanel { Spacing = WorkspaceSpacing.Micro };
            line.Children.Add(Label($"{added.Code} · {added.Specification} · {added.Unit} at ₹{MeasurementBook.Money(added.Rate)}"
                + (added.Reference.Length > 0 ? $" · {added.Reference}" : " · no reference")));
            line.Children.Add(Action($"Remove {added.Code}", () =>
            {
                var current = draft();
                Store(current.Additions.Where(item => item.SourceId != added.SourceId).ToArray(),
                    current.Items.Where(item => item.SourceId != added.SourceId).ToArray(), $"{added.Code} removed.");
                return Task.CompletedTask;
            }));
            section.Children.Add(line);
        }
        section.Children.Add(Actions(Action("Open additional work", async () => { if (await CanLeave()) ShowAdditionalWork(); })));
        return section;
    }

    /// <summary>Code | Item | Unit | Rate | Previous, This bill and Up to date quantities and amounts, with totals.</summary>
    private static FrameworkElement BillAbstract(IReadOnlyList<BillLine> lines)
    {
        GridLength[] widths = [new(64), new(1, GridUnitType.Star), new(48), new(84), new(80), new(80), new(80), new(104), new(104), new(104), new(80), new(80)];
        Grid TableRow()
        {
            var grid = new Grid();
            foreach (var width in widths) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            return grid;
        }
        var table = new StackPanel();
        var groups = TableRow();
        groups.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(""), 0, header: true, span: 4));
        groups.Children.Add(MeasurementBook.Cell(MeasurementBook.Text("Quantity", true), 4, header: true, span: 3));
        groups.Children.Add(MeasurementBook.Cell(MeasurementBook.Text("Amount (₹)", true), 7, header: true, span: 3));
        groups.Children.Add(MeasurementBook.Cell(MeasurementBook.Text("Against agreement", true), 10, header: true, span: 2));
        table.Children.Add(groups);
        var head = TableRow();
        string[] titles = ["Code", "Item", "Unit", "Rate", "Previous", "This bill", "Up to date", "Previous", "This bill", "Up to date", "Agreed", "Additional"];
        for (var column = 0; column < titles.Length; column++)
            head.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(titles[column], true), column, header: true, right: column >= 3));
        table.Children.Add(head);
        foreach (var line in lines)
        {
            var row = TableRow();
            var text = new StackPanel { Spacing = 2, Children = { MeasurementBook.Text(MeasurementBook.Reflow(line.Specification)) } };
            if (line.Additional)
                text.Children.Add(MeasurementBook.Text(line.Reference.Length > 0 ? $"Additional item · {line.Reference}" : "Additional item · no reference", true));
            if (line.Status.Length > 0)
            {
                var status = MeasurementBook.Text(line.Status);
                status.Foreground = (Microsoft.UI.Xaml.Media.Brush)Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
                text.Children.Add(status);
            }
            string[] cells = [line.Code, "", line.Unit, MeasurementBook.Money(line.Rate), MeasurementBook.Quantity(line.PreviousQuantity),
                MeasurementBook.Quantity(line.ThisQuantity), MeasurementBook.Quantity(line.UpToDateQuantity()),
                MeasurementBook.Money(line.PreviousAmount), MeasurementBook.Money(line.ThisAmount), MeasurementBook.Money(line.UpToDateAmount()),
                line.AgreedQuantity is { } agreed ? MeasurementBook.Quantity(agreed) : "",
                line.ExcessQuantity > 0 ? MeasurementBook.Quantity(line.ExcessQuantity) : ""];
            for (var column = 0; column < cells.Length; column++)
                row.Children.Add(MeasurementBook.Cell(column == 1 ? text : MeasurementBook.Text(cells[column], column == 0), column, right: column >= 3));
            table.Children.Add(row);
        }
        var total = TableRow();
        total.Children.Add(MeasurementBook.Cell(MeasurementBook.Text("Total", true), 0, header: true, span: 7));
        total.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Money(Sum(lines, line => line.PreviousAmount)), true), 7, header: true, right: true));
        total.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Money(Sum(lines, line => line.ThisAmount)), true), 8, header: true, right: true));
        total.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(MeasurementBook.Money(Sum(lines, line => line.UpToDateAmount())), true), 9, header: true, right: true));
        table.Children.Add(total);
        AutomationProperties.SetName(table, "Bill abstract");
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { Wide(table, 1060) } };
        panel.Children.Add(Label($"Up to date: additional quantities ₹{MeasurementBook.Money(lines.Sum(line => line.ExcessAmount))}, "
            + $"additional items ₹{MeasurementBook.Money(lines.Where(line => line.Additional).Sum(line => line.UpToDateAmount() ?? 0))}. Both are within the totals above."));
        return panel;
    }
}
