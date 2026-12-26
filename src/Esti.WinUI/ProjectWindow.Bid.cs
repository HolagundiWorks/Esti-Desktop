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

    /// <summary>Opens a tender package (or an earlier bid file) as a project: a new one, or the one with the same project code.</summary>
    private async Task OpenTender()
    {
        if (!await CanLeave()) return;
        var path = await PickOpen(TenderFiles.TenderExtension, TenderFiles.BidExtension);
        if (path is not null) await ImportTender(path);
    }

    private async Task ImportTender(string source)
    {
        TenderPackage tender;
        TenderBid? bid = null;
        FileSigner? signer;
        if (Path.GetExtension(source).Equals(TenderFiles.TenderExtension, StringComparison.OrdinalIgnoreCase))
            tender = TenderFiles.ReadTender(source, out signer);
        else
        {
            var file = TenderFiles.ReadBid(source, company.Folder, out signer, out _);
            tender = file.Tender;
            bid = file.Bid with { SubmittedAt = null };
        }
        if (await AcceptSigner(signer, bid is null ? "tender" : "bid") is not { } mark) return;
        tender = tender with { FileSource = mark };
        if (bid is not null) bid = bid with { FileSource = mark };

        var target = ProjectFor(tender);
        if (target is null)
        {
            target = company.NewProjectPath(tender.ProjectCode, tender.ProjectName);
            var own = office.Read().Company;
            TenderProjects.Create(workbook, target, tender, own.Name, own.Name.Length > 0 ? office.Snapshot(own) : null);
        }

        Open(target, false);
        if (project is null) return;
        var held = workbook.ReadTenders(target, project.Id).FirstOrDefault(item => item.Package.TenderId == tender.TenderId);
        // A different sender for a tender already held could be someone redirecting the bid to themselves.
        if (!readOnly && bid is null && held is not null && TenderProjects.NewBidKey(held.Package, tender)
            && held.Package.BidKey.Length > 0 && held.Package.FileSource != tender.FileSource)
        {
            var content = new StackPanel { Spacing = WorkspaceSpacing.Related };
            content.Children.Add(Label($"Now: {held.Package.FileSource}"));
            content.Children.Add(Label($"This file: {tender.FileSource}"));
            content.Children.Add(Label("Change only if the issuer told you their PC or key changed."));
            var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Encrypt your bid for a different key?",
                Content = content, PrimaryButtonText = "Change", CloseButtonText = "Keep", DefaultButton = ContentDialogButton.Close };
            if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) tender = tender with { BidKey = "" };
        }
        var record = readOnly ? null : TenderProjects.Add(workbook, target, project.Id, tender, bid);
        var stored = record?.Bids.FirstOrDefault();
        // An entry that already points at this project keeps the status and amount recorded for it.
        if (!BidRegister.Read().Any(entry => entry.TenderId == tender.TenderId && entry.Path == target))
            RegisterBid(tender, target, stored is null ? 0 : TenderProjects.Amount(tender, stored), null, stored?.Version ?? 0);
        ShowTenders(tender.TenderId);
    }

    /// <summary>A project already holding this tender, or one with the same project code, such as for a later revision.</summary>
    private string? ProjectFor(TenderPackage tender)
    {
        var register = BidRegister.Read();
        var candidates = register.Where(entry => entry.TenderId == tender.TenderId).Select(entry => entry.Path)
            .Concat(register.Where(entry => tender.ProjectCode.Length > 0 && entry.ProjectCode == tender.ProjectCode).Select(entry => entry.Path))
            .Concat(company.Projects())
            .Where(path => path.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var path in candidates)
            if (ReadCodes(path) is { } codes && (tender.ProjectCode.Length > 0 ? codes.Shared == tender.ProjectCode
                    : register.Any(entry => entry.TenderId == tender.TenderId && entry.Path == path)))
                return path;
        return null;
    }

    /// <summary>The bidder's workspace: a rate beside each specification, remarks, and editable measurement sheets.</summary>
    private void ShowBid(TenderRecord record)
    {
        if (project is not { } owner || projectPath is not { } file) return;
        var tender = record.Package;
        var bid = record.Bids.FirstOrDefault() ?? TenderBid.Blank(tender);
        var page = Show("bid", $"Tender bid · {tender.ProjectName}",
            [.. ProjectBreadcrumbs(), new("Tenders and bids", () => ShowTenders(tender.TenderId))]);
        var issued = tender.Items.ToDictionary(item => item.Sheet.Id);
        var entries = bid.Lines.Select(line => BidEntry.From(line, issued.GetValueOrDefault(line.ItemId))).ToList();
        var dirty = false;
        // The version of the last submitted bid; submitting again raises it.
        var version = bid.Version;
        page.Children.Add(Label(string.Join(" · ", new[] { tender.ProjectCode, version > 0 ? $"bid V{version}" : "", tender.EstimateName, $"revision {tender.Revision}",
            tender.IssuedBy.Length > 0 ? $"issued by {tender.IssuedBy}" : "", tender.DueDate.Length > 0 ? $"due {tender.DueDate}" : "" }
            .Where(part => part.Length > 0))));
        if (tender.Instructions.Length > 0) page.Children.Add(Label(tender.Instructions));
        if (tender.FileSource.Length > 0) page.Children.Add(Label($"Tender file: {tender.FileSource}"));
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
        // The draft lives in the project; only a submitted bid leaves it, as a file for the issuer.
        void Keep(TenderBid value, string status)
        {
            record = workbook.SaveTender(file, owner.Id, record with { Bids = [value] });
            RegisterBid(tender, file, TenderProjects.Amount(tender, value), status, value.Version);
            version = value.Version;
            dirty = false;
        }
        TenderBid Named(TenderBid value)
        {
            if (value.Bidder.Length > 0) return value;
            var name = office.Read().Company.Name;
            return value with { Bidder = name.Length > 0 ? name : "My company" };
        }
        Task SaveDraft()
        {
            Keep(Named(Current(null)), "Draft");
            ReportStatus("Bid draft saved in the project.");
            return Task.CompletedTask;
        }
        hasPendingEdit = () => dirty;
        SaveEditor = SaveDraft;
        if (readOnly) SaveEditor = null;
        else SetFormActions(Action("Save draft", SaveDraft), Action("Submit bid…", async () =>
        {
            var value = Current(DateTimeOffset.Now).Validated(tender);
            var unpriced = entries.Count(entry => entry.Item is not null && entry.Rate.Trim().Length == 0);
            var content = new StackPanel { Spacing = WorkspaceSpacing.Related };
            content.Children.Add(Label(unpriced > 0 ? $"{unpriced} item(s) have no rate. An incomplete bid is not ranked."
                : "The bid file is saved for you to send to the issuer."));
            content.Children.Add(Label(Recipient(tender)));
            var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Submit this bid?", Content = content,
                PrimaryButtonText = "Submit", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
            if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
            var target = await PickSave(TenderFiles.BidExtension, "ARTO tender bid", DocumentReference.For(tender.ProjectCode,
                $"BID-V{value.Version}", tender.ProjectCode.Length == 0 ? tender.ProjectName : "", value.Bidder));
            if (target is null) return;
            TenderFiles.WriteBid(target, tender, value, SigningKey());
            Keep(value, "Submitted");
            ReportStatus($"Bid submitted. Send this file to the issuer: {target}");
        }, true));
        DrawList();
        dirty = false;
    }

    /// <summary>Who will be able to read the bid file.</summary>
    private static string Recipient(TenderPackage tender) => tender.BidKey.Length > 0
        ? $"It is encrypted: only the office that exported the tender can open it, not even this company. Tender file: {tender.FileSource}"
        : "It is not encrypted: anyone who has the file can read your rates. For an encrypted bid, ask the issuer to export the "
            + "tender again with the current version, and open that file before submitting.";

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
                var remove = new Button { MinWidth = CarbonDesktop.CompactControlHeight, MinHeight = CarbonDesktop.CompactControlHeight,
                    Padding = new Thickness(WorkspaceSpacing.Micro) };
                CarbonButtons.Ghost(remove, danger: true);
                CarbonActionIcons.SetMeasurementIcon(remove, true, $"Remove row {number}");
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
