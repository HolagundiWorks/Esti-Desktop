using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed class BidRow
    {
        public required MeasurementRow Row;
        public string Remark = "";
    }

    private sealed class BidEntry
    {
        public required BidLine Line;
        public TenderItem? Item;
        public string Rate = "", Remarks = "", Proposed = "";
        public bool Omit;
        public required List<BidRow> Rows;

        public BidLine ToLine() => Line with
        {
            Rate = ParseBidRate(Rate, Line.Sheet.Description), Remarks = Remarks.Trim(), ProposedSpecification = Proposed.Trim(),
            ProposeOmission = Omit, Sheet = Line.Sheet with { Rows = Rows.Select(row => row.Row).ToArray() },
            RowRemarks = Rows.Where(row => row.Remark.Trim().Length > 0).ToDictionary(row => row.Row.Id, row => row.Remark.Trim())
        };

        public static BidEntry From(BidLine line, TenderItem? item) => new()
        {
            Line = line, Item = item, Rate = line.Rate?.ToString(CultureInfo.InvariantCulture) ?? "", Remarks = line.Remarks,
            Proposed = line.ProposedSpecification, Omit = line.ProposeOmission,
            Rows = line.Sheet.Rows.Select(row => new BidRow { Row = row, Remark = line.RowRemarks.GetValueOrDefault(row.Id) ?? "" }).ToList()
        };
    }

    private static decimal? ParseBidRate(string text, string item)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)) return rate;
        throw new ArgumentException($"Enter a nonnegative decimal rate for {item}.");
    }

    private async Task OpenTenderOrBid()
    {
        if (!await CanLeave()) return;
        var path = await PickOpen(TenderFiles.TenderExtension, TenderFiles.BidExtension);
        if (path is null) return;
        if (Path.GetExtension(path).Equals(TenderFiles.TenderExtension, StringComparison.OrdinalIgnoreCase))
        {
            var tender = TenderFiles.ReadTender(path);
            RegisterBid(tender, path, 0, null);
            ShowBid(tender, TenderBid.Blank(tender), null);
        }
        else OpenBidFile(path);
    }

    /// <summary>Opens a bid file, or the tender file behind a register entry.</summary>
    private void OpenBidFile(string path)
    {
        if (Path.GetExtension(path).Equals(TenderFiles.TenderExtension, StringComparison.OrdinalIgnoreCase))
        {
            var tender = TenderFiles.ReadTender(path);
            ShowBid(tender, TenderBid.Blank(tender), null);
        }
        else
        {
            var (tender, bid) = TenderFiles.ReadBid(path);
            var amount = tender.Items.Sum(item => TenderEvaluation.Money(
                (bid.Lines.FirstOrDefault(line => line.ItemId == item.Sheet.Id)?.Rate ?? 0) * item.Quantity));
            RegisterBid(tender, path, amount, null);
            ShowBid(tender, bid with { SubmittedAt = null }, path);
        }
    }

    /// <summary>The bidder's workspace: a rate beside each specification, remarks, and editable measurement sheets.</summary>
    private void ShowBid(TenderPackage tender, TenderBid bid, string? bidPath)
    {
        var page = Show("bid", $"Tender bid · {tender.ProjectName}", showProjectTabs: false);
        var issued = tender.Items.ToDictionary(item => item.Sheet.Id);
        var entries = bid.Lines.Select(line => BidEntry.From(line, issued.GetValueOrDefault(line.ItemId))).ToList();
        var dirty = false;
        // The version of the last submitted bid; submitting again raises it.
        var version = bid.Version;
        page.Children.Add(Label(string.Join(" · ", new[] { tender.ProjectCode, version > 0 ? $"bid V{version}" : "", tender.EstimateName, $"revision {tender.Revision}",
            tender.IssuedBy.Length > 0 ? $"issued by {tender.IssuedBy}" : "", tender.DueDate.Length > 0 ? $"due {tender.DueDate}" : "" }
            .Where(part => part.Length > 0))));
        if (tender.Instructions.Length > 0) page.Children.Add(Label(tender.Instructions));
        var head = FormFields(page);
        var bidder = AddText(head, "Bidder name",
            bid.Bidder.Length == 0 && IsBuilder ? office.Read().Company.Name : bid.Bidder);
        var remarks = AddText(head, "General remarks", bid.Remarks);
        remarks.AcceptsReturn = true;
        remarks.TextWrapping = TextWrapping.Wrap;
        bidder.TextChanged += (_, _) => dirty = true;
        remarks.TextChanged += (_, _) => dirty = true;
        var total = Label("");
        total.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        page.Children.Add(total);
        var list = new StackPanel { Spacing = WorkspaceSpacing.Related };
        page.Children.Add(list);
        if (IsBuilder) page.Children.Insert(page.Children.IndexOf(total), OwnRatesSection(version =>
        {
            var applied = 0;
            foreach (var entry in entries.Where(entry => entry.Rate.Trim().Length == 0 && entry.Item is not null))
                if (ContractorRates.Find(version.Lines, entry.Item!.Code, entry.Line.Unit) is { } found)
                {
                    entry.Rate = found.ToString(CultureInfo.InvariantCulture);
                    applied++;
                }
            dirty |= applied > 0;
            DrawList();
            ReportStatus($"{applied} rate(s) applied from version {version.Number}. Rates already entered were kept.");
        }));

        void Totals()
        {
            decimal comparable = 0, proposed = 0;
            var unpriced = 0;
            foreach (var entry in entries)
            {
                decimal.TryParse(entry.Rate, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate);
                if (entry.Item is { } item)
                {
                    if (entry.Rate.Trim().Length == 0) unpriced++;
                    comparable += TenderEvaluation.Money(rate * item.Quantity);
                }
                if (!entry.Omit && Quantity(entry) is decimal quantity) proposed += TenderEvaluation.Money(rate * quantity);
            }
            total.Text = $"On tender quantities ₹{MeasurementBook.Money(comparable)} · With your changes ₹{MeasurementBook.Money(proposed)}" +
                (unpriced > 0 ? $" · {unpriced} item(s) still need a rate" : " · All items priced");
        }

        decimal? Quantity(BidEntry entry)
        {
            try
            {
                return (entry.Line with { Sheet = entry.Line.Sheet with { Rows = entry.Rows.Select(row => row.Row).ToArray() } }).Quantity();
            }
            catch (Exception error) when (error is ArgumentException or InvalidDataException or OverflowException) { return null; }
        }

        void DrawList()
        {
            list.Children.Clear();
            var number = 0;
            foreach (var entry in entries)
            {
                number++;
                var block = new StackPanel { Spacing = WorkspaceSpacing.Micro };
                list.Children.Add(WorkspaceDivider());
                list.Children.Add(block);
                var line = new Grid { ColumnSpacing = 12 };
                line.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
                line.ColumnDefinitions.Add(new() { Width = new GridLength(150) });
                var name = entry.Item is { } item ? $"{number}. {item.Code} {item.Specification}" : $"{number}. Added item: {entry.Line.Sheet.Description}";
                var text = new StackPanel { Spacing = 2 };
                text.Children.Add(MeasurementBook.Text(name, true));
                var amounts = Label("");
                text.Children.Add(amounts);
                line.Children.Add(text);
                var rate = new TextBox { Header = $"Rate (₹ per {entry.Line.Unit})", Text = entry.Rate, TextAlignment = TextAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top };
                AutomationProperties.SetName(rate, $"Rate for item {number}");
                Grid.SetColumn(rate, 1);
                line.Children.Add(rate);
                block.Children.Add(line);
                void Amounts()
                {
                    var quantity = Quantity(entry);
                    decimal.TryParse(entry.Rate, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value);
                    var measured = quantity is { } q ? $"{MeasurementBook.Money(q)} {entry.Line.Unit}" : "incomplete measurements";
                    amounts.Text = (entry.Item is { } original ? $"Tender quantity {MeasurementBook.Money(original.Quantity)} {original.Unit} · " : "")
                        + $"your quantity {measured} · amount ₹{MeasurementBook.Money(value * (entry.Item?.Quantity ?? quantity ?? 0))}";
                }
                void Changed() { dirty = true; Amounts(); Totals(); }
                rate.TextChanged += (_, _) => { entry.Rate = rate.Text; Changed(); };
                Amounts();
                var detail = new Expander { Header = $"Remarks and measurement sheet · item {number}", HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch };
                // Built on first use: a large tender would otherwise create thousands of controls up front.
                detail.Expanding += (_, _) => detail.Content ??= BidDetail(entry, Changed, () =>
                {
                    entries.Remove(entry);
                    dirty = true;
                    DrawList();
                });
                block.Children.Add(detail);
            }
            Totals();
        }

        var added = WorkspaceSection("Add an item");
        var addedFields = FormFields(added);
        var specification = AddText(addedFields, "Specification", "");
        var unit = AddText(addedFields, "Unit (m, m², m³, kg, each, LS)", "");
        added.Children.Add(Action("Add item", () =>
        {
            var name = specification.Text.Trim();
            var measure = unit.Text.Trim();
            if (name.Length == 0 || measure.Length == 0 || MeasurementTemplate.ForRateUnit(measure).Count == 0)
                throw new ArgumentException("Enter a specification and a unit such as m, m², m³, kg, each or LS.");
            var sheet = new DraftItem($"added-{Guid.NewGuid():N}", "Added by bidder", "", name,
                MeasurementTemplate.Suggest(measure, name).Key, null, null, [NewRow("1", measure)]);
            entries.Add(BidEntry.From(new BidLine(sheet, measure, null, "", "", false, new Dictionary<string, string>()), null));
            specification.Text = unit.Text = "";
            dirty = true;
            DrawList();
            return Task.CompletedTask;
        }));
        page.Children.Add(added);

        TenderBid Current(DateTimeOffset? submitted) => bid with
        {
            Version = submitted is null ? version : version + 1, Bidder = bidder.Text.Trim(), Remarks = remarks.Text.Trim(), SubmittedAt = submitted, Lines = entries.Select(entry => entry.ToLine()).ToArray()
        };
        async Task<bool> Write(TenderBid value, bool submitting)
        {
            var target = !submitting && bidPath is not null ? bidPath
                : await PickSave(TenderFiles.BidExtension, "ESTI tender bid", DocumentReference.For(tender.ProjectCode,
                    submitting ? $"BID-V{value.Version}" : "BID-DRAFT", tender.ProjectCode.Length == 0 ? tender.ProjectName : "", value.Bidder));
            if (target is null) return false;
            TenderFiles.WriteBid(target, tender, value);
            RegisterBid(tender, target, value.Lines.Where(line => issued.ContainsKey(line.ItemId))
                .Sum(line => TenderEvaluation.Money((line.Rate ?? 0) * issued[line.ItemId].Quantity)), submitting ? "Submitted" : "Draft", value.Version);
            version = value.Version;
            bidPath = target;
            dirty = false;
            return true;
        }
        async Task SaveDraft()
        {
            if (await Write(Current(null), false)) ReportStatus($"Bid draft saved · {bidPath}");
        }
        hasPendingEdit = () => dirty;
        SaveEditor = SaveDraft;
        SetFormActions(Action("Save draft", SaveDraft), Action("Submit bid…", async () =>
        {
            var value = Current(DateTimeOffset.Now).Validated(tender);
            var unpriced = entries.Count(entry => entry.Item is not null && entry.Rate.Trim().Length == 0);
            var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Submit this bid?",
                Content = unpriced > 0 ? $"{unpriced} item(s) have no rate. An incomplete bid is not ranked."
                    : "The bid file is saved for you to send to the issuer.",
                PrimaryButtonText = "Submit", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
            if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
            if (await Write(value, true)) ReportStatus($"Bid submitted. Send this file to the issuer: {bidPath}");
        }, true));
        DrawList();
        dirty = false;
    }

    private static MeasurementRow NewRow(string id, string unit) =>
        new(id, "", false, "1", "", "", "", "", "");

    private StackPanel BidDetail(BidEntry entry, Action changed, Action removeItem)
    {
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
        var fields = FormFields(panel);
        TextBox Note(string title, string value, Action<string> set)
        {
            var box = AddText(fields, title, value);
            box.AcceptsReturn = true;
            box.TextWrapping = TextWrapping.Wrap;
            box.TextChanged += (_, _) => { set(box.Text); changed(); };
            return box;
        }
        Note("Remarks and justification", entry.Remarks, value => entry.Remarks = value);
        Note("Proposed change to specification", entry.Proposed, value => entry.Proposed = value);
        if (entry.Item is not null)
        {
            var omit = new CheckBox { Content = "Propose omitting this item (still quote a rate)", IsChecked = entry.Omit };
            omit.Click += (_, _) => { entry.Omit = omit.IsChecked == true; changed(); };
            panel.Children.Add(omit);
        }
        else panel.Children.Add(Action("Remove added item", () => { removeItem(); return Task.CompletedTask; }));

        var template = MeasurementTemplate.Find(entry.Line.Sheet.Template);
        var formulas = entry.Rows.Any(row => row.Row.Formula.Length > 0);
        // The bottom padding keeps the horizontal scrollbar, when one is needed, clear of the last row.
        var rows = new StackPanel { Spacing = 2, Padding = new Thickness(0, 0, 0, 16) };
        string[] titles = ["Description", "Nos", .. Enumerable.Range(0, 3).Select(index => index < template.Fields.Length
            ? $"{template.Fields[index].Label} ({template.Fields[index].Unit})" : "—"), "Formula", "Deduct", "Quantity", "Remark", ""];
        GridLength[] widths = [new(1, GridUnitType.Star), new(56), new(80), new(80), new(80), new(formulas ? 120 : 0), new(52), new(72),
            new(1, GridUnitType.Star), new(40)];
        Grid Row()
        {
            var grid = new Grid { ColumnSpacing = 4 };
            foreach (var width in widths) grid.ColumnDefinitions.Add(new() { Width = width });
            return grid;
        }
        void Place(Grid grid, FrameworkElement element, int column)
        {
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
        void DrawRows()
        {
            rows.Children.Clear();
            var header = Row();
            for (var column = 0; column < titles.Length; column++)
                if (widths[column].Value > 0) Place(header, MeasurementBook.Text(titles[column], true), column);
            rows.Children.Add(header);
            var quantities = new List<TextBlock>();
            void Recalculate()
            {
                var result = MeasurementCalculator.Calculate(entry.Line.Sheet with { Rows = entry.Rows.Select(row => row.Row).ToArray() });
                for (var index = 0; index < entry.Rows.Count; index++)
                {
                    var value = result.Rows.GetValueOrDefault(entry.Rows[index].Row.Id);
                    quantities[index].Text = value?.Quantity is { } quantity ? MeasurementBook.Money(quantity) : "—";
                    ToolTipService.SetToolTip(quantities[index], value?.Diagnostic);
                }
            }
            var number = 0;
            foreach (var row in entry.Rows)
            {
                number++;
                var grid = Row();
                void Box(int column, string value, Func<MeasurementRow, string, MeasurementRow> set, bool enabled = true)
                {
                    var box = new TextBox { Text = value, MinWidth = 0, IsEnabled = enabled };
                    AutomationProperties.SetName(box, $"{titles[column].Split(' ')[0]} row {number}");
                    box.TextChanged += (_, _) => { row.Row = set(row.Row, box.Text); Recalculate(); changed(); };
                    Place(grid, box, column);
                }
                Box(0, row.Row.Description, (old, value) => old with { Description = value });
                Box(1, row.Row.Count, (old, value) => old with { Count = value });
                Box(2, row.Row.A, (old, value) => old with { A = value }, template.Fields.Length > 0);
                Box(3, row.Row.B, (old, value) => old with { B = value }, template.Fields.Length > 1);
                Box(4, row.Row.C, (old, value) => old with { C = value }, template.Fields.Length > 2);
                if (formulas) Box(5, row.Row.Formula, (old, value) => old with { Formula = value });
                var deduct = new CheckBox { IsChecked = row.Row.Deduct, MinWidth = 0 };
                AutomationProperties.SetName(deduct, $"Deduct row {number}");
                deduct.Click += (_, _) => { row.Row = row.Row with { Deduct = deduct.IsChecked == true }; Recalculate(); changed(); };
                Place(grid, deduct, 6);
                var quantity = MeasurementBook.Text("");
                quantity.VerticalAlignment = VerticalAlignment.Center;
                quantities.Add(quantity);
                Place(grid, quantity, 7);
                var remark = new TextBox { Text = row.Remark, MinWidth = 0 };
                AutomationProperties.SetName(remark, $"Remark row {number}");
                remark.TextChanged += (_, _) => { row.Remark = remark.Text; changed(); };
                Place(grid, remark, 8);
                var remove = new Button { Content = new FontIcon { Glyph = "\uE74D", FontSize = 14 }, Padding = new Thickness(6), MinWidth = 0 };
                CarbonButtons.Ghost(remove, danger: true);
                AutomationProperties.SetName(remove, $"Remove row {number}");
                remove.Click += (_, _) => { entry.Rows.Remove(row); DrawRows(); changed(); };
                Place(grid, remove, 9);
                rows.Children.Add(grid);
            }
            Recalculate();
        }
        DrawRows();
        panel.Children.Add(Wide(rows, 780));
        panel.Children.Add(Action("Add measurement row", () =>
        {
            var next = 1;
            while (entry.Rows.Any(row => row.Row.Id == $"b{next}")) next++;
            entry.Rows.Add(new BidRow { Row = NewRow($"b{next}", entry.Line.Unit) });
            DrawRows();
            changed();
            return Task.CompletedTask;
        }));
        return panel;
    }
}
