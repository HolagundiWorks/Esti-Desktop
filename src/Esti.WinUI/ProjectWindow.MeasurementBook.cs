using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    /// <summary>
    /// The measurement-book view of a draft: for each work item, a header (item, UOM, rate, total quantity, amount)
    /// over an editable table of Sl, item, deduct, Nos, Length, Breadth, Height and Quantity. Only the dimensions
    /// the item's quantity template uses are enabled, so the unit decides what is measured.
    /// </summary>
    /// <summary>Price shown in a measurement-book item header. An empty status means ready.</summary>
    private sealed record BookPrice(string Unit, decimal? Rate, decimal? Amount, string Status);

    private sealed class MeasurementBook
    {
        private static readonly CultureInfo Indian = CultureInfo.GetCultureInfo("en-IN");
        private static readonly string[] DefaultHeaders = ["Length", "Breadth", "Height"];
        // Sl, Item, Deduct, Nos, Length, Breadth, Height, Quantity, Remove
        private static readonly GridLength[] Columns =
        [
            new(48), new(1, GridUnitType.Star), new(72), new(72), new(96), new(96), new(96), new(112), new(92)
        ];

        private readonly DraftEstimate draft;
        private readonly Func<DraftItem, (string Code, string Specification)> describe;
        private readonly Func<DraftEstimate, IReadOnlyDictionary<string, BookPrice>> price;
        private readonly bool editable;
        private readonly Action<string, string>? openDetails;
        private readonly Action<string>? openAssembly;
        private readonly string quantityHeader;
        private readonly bool emptyIsZero;
        private readonly List<ItemBlock> items = [];

        /// <param name="describe">The SOR code and full specification shown for an item.</param>
        /// <param name="price">Unit, rate, amount and status per item id for the rows currently on screen.</param>
        /// <param name="openDetails">Opens the formula and notes editor for an item id and row id; null hides it.</param>
        public MeasurementBook(DraftEstimate draft, bool editable, Func<DraftItem, (string Code, string Specification)> describe,
            Func<DraftEstimate, IReadOnlyDictionary<string, BookPrice>> price, Action<string, string>? openDetails,
            string quantityHeader = "Measured quantity", bool emptyIsZero = false, Action<string>? openAssembly = null,
            DraftEstimate? shown = null)
        {
            this.openDetails = openDetails;
            this.openAssembly = openAssembly;
            this.draft = draft;
            this.describe = describe;
            this.price = price;
            this.editable = editable;
            this.quantityHeader = quantityHeader;
            this.emptyIsZero = emptyIsZero;
            // Large estimates open with item summaries only; each item's rows are built when it is expanded.
            var expandAll = draft.Items.Count <= ExpandAllLimit;
            foreach (var (item, index) in (shown ?? draft).Items.Select((item, index) => (item, index + 1)))
                items.Add(new ItemBlock(this, item, index, expandAll));
            pricing = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
            pricing.Interval = TimeSpan.FromMilliseconds(200);
            pricing.IsRepeating = false;
            pricing.Tick += (_, _) => Recalculate();
            Recalculate();
        }

        /// <summary>Up to this many items open fully expanded; larger estimates expand items on demand.</summary>
        public const int ExpandAllLimit = 15;

        // Whole-estimate pricing runs once typing pauses; the edited item's quantities update at once.
        private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer pricing;
        private IReadOnlyDictionary<string, BookPrice> prices = new Dictionary<string, BookPrice>();

        private void Edited(ItemBlock block)
        {
            block.Refresh(prices.GetValueOrDefault(block.Item.Id));
            pricing.Stop();
            pricing.Start();
        }

        /// <summary>The estimate view: SOR text from pinned works, prices from <see cref="EstimatePricing"/>.</summary>
        public static MeasurementBook ForEstimate(DraftEstimate draft, IReadOnlyList<WorkDefinition> resources, bool editable,
            Action<string, string> openDetails, Action<string>? openAssembly = null, DraftEstimate? shown = null) => new(draft, editable,
            item =>
            {
                var resource = item.ResourceId is null ? null
                    : resources.FirstOrDefault(entry => entry.Id == item.ResourceId && entry.Version == item.ResourceVersion);
                return (resource?.Code ?? "", resource is not null && resource.Name != item.Description ? resource.Name : "");
            },
            current =>
            {
                try
                {
                    return EstimatePricing.Calculate(current, resources).Lines.ToDictionary(line => line.ItemId,
                        line => new BookPrice(line.PricingUnit, line.Rate, line.Amount, line.Status == "Ready" ? "" : line.Status));
                }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException)
                {
                    return new Dictionary<string, BookPrice>();
                }
            }, openDetails, openAssembly: openAssembly, shown: shown);

        /// <summary>
        /// All items in one horizontally scrollable panel. One scroller sizes the whole book once; a scroller per item
        /// queued a layout pass per item and exceeded WinUI's layout limit on large estimates (LayoutCycleException).
        /// </summary>
        public FrameworkElement View
        {
            get
            {
                if (view is not null) return view;
                var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left };
                var header = Row(top: true);
                header.Children.Add(Cell(Text("Item", true), 0, header: true, span: 4));
                header.Children.Add(Cell(Text("Billing UOM", true), 4, header: true));
                header.Children.Add(Cell(Text("Rate", true), 5, header: true, right: true));
                header.Children.Add(Cell(Text(quantityHeader, true), 6, header: true, right: true));
                header.Children.Add(Cell(Text("Amount", true), 7, header: true, span: 2, right: true));
                panel.Children.Add(header);
                foreach (var block in items) panel.Children.Add(block.Root);
                var scroller = new ScrollViewer
                {
                    Content = panel, HorizontalScrollMode = ScrollMode.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
                };
                // Fit the table to the visible width so the Item column does not grow to the SOR text; scroll below 820.
                scroller.SizeChanged += (_, args) =>
                {
                    var width = Math.Max(820, args.NewSize.Width);
                    if (Math.Abs(panel.Width - width) > 0.5 || double.IsNaN(panel.Width)) panel.Width = width;
                };
                var section = new StackPanel { Spacing = WorkspaceSpacing.Related };
                if (items.Count > 1)
                {
                    var filter = new TextBox { Header = "Find work item", PlaceholderText = "Code or description" };
                    var empty = Text("No matching work items.");
                    empty.Visibility = Visibility.Collapsed;
                    filter.TextChanged += (_, _) =>
                    {
                        var query = filter.Text.Trim();
                        var matches = false;
                        foreach (var block in items)
                        {
                            var visible = block.Title.Contains(query, StringComparison.OrdinalIgnoreCase);
                            block.Root.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                            matches |= visible;
                        }
                        scroller.Visibility = matches ? Visibility.Visible : Visibility.Collapsed;
                        empty.Visibility = matches ? Visibility.Collapsed : Visibility.Visible;
                    };
                    section.Children.Add(FormColumn(filter));
                    section.Children.Add(empty);
                }
                section.Children.Add(scroller);
                return view = section;
            }
        }

        private FrameworkElement? view;

        public Control? FirstInput(string? itemId) =>
            (items.FirstOrDefault(block => block.Item.Id == itemId) ?? items.FirstOrDefault())?.FirstInput;

        public DraftEstimate Read() => draft with { Items = items.Select(block => block.Read()).ToArray() };

        public bool Changed() => !Read().Items.SequenceEqual(draft.Items, ItemComparer.Instance);

        public static bool SameItems(IReadOnlyList<DraftItem> left, IReadOnlyList<DraftItem> right) => left.SequenceEqual(right, ItemComparer.Instance);

        /// <summary>Raised after any edit has been recalculated.</summary>
        public event Action? Updated;

        private void Recalculate()
        {
            pricing?.Stop();
            prices = price(Read());
            foreach (var block in items) block.Refresh(prices.GetValueOrDefault(block.Item.Id));
            Updated?.Invoke();
        }

        /// <summary>Joins the line breaks and end-of-line hyphenation the SOR text carries over from its PDF source.</summary>
        public static string Reflow(string text) =>
            System.Text.RegularExpressions.Regex.Replace(
                System.Text.RegularExpressions.Regex.Replace(text.Replace("\r", ""), @"(?<=[a-z])-\n(?=[a-z])", ""), @"\s*\n\s*", " ").Trim();

        public static string Quantity(decimal? value) => value?.ToString("0.00", CultureInfo.InvariantCulture) ?? "—";
        public static string Money(decimal? value) => value?.ToString("N2", Indian) ?? "—";

        /// <summary>Which of the Length / Breadth / Height columns each template field fills, and the headers to show.</summary>
        private static (int[] Slots, string[] Headers) Layout(MeasurementTemplate template)
        {
            var headers = DefaultHeaders.ToArray();
            var slots = new int[template.Fields.Length];
            var used = new bool[3];
            var hasHeight = template.Fields.Any(field => field.Label is "Height" or "Depth");
            for (var index = 0; index < template.Fields.Length; index++)
            {
                var label = template.Fields[index].Label;
                int? slot = label switch
                {
                    "Length" => 0,
                    "Breadth" or "Width" => 1,
                    "Height" or "Depth" => 2,
                    "Thickness" => hasHeight ? 1 : 2,
                    _ => null
                };
                if (slot is null || used[slot.Value])
                {
                    slot = Array.IndexOf(used, false);
                    headers[slot.Value] = $"{label} ({template.Fields[index].Unit})";
                }
                else if (label is "Depth" or "Thickness") headers[slot.Value] = label;
                slots[index] = slot.Value;
                used[slot.Value] = true;
            }
            return (slots, headers);
        }

        public static Border Cell(UIElement content, int column, bool header = false, int span = 1, bool right = false)
        {
            var border = new Border
            {
                Child = content, Padding = CarbonDesktop.CellPadding,
                Style = (Style)CarbonDesktop.Resources[header ? "TableHeaderCell" : "RateTableCell"],
                BorderThickness = new Thickness(column == 0 ? 1 : 0, 0, 1, 1)
            };
            if (content is FrameworkElement element && right) element.HorizontalAlignment = HorizontalAlignment.Right;
            // A figure too long for its column is drawn smaller rather than broken across lines.
            if (right && content is TextBlock figure && (!header || figure.Text.Any(char.IsDigit)))
            {
                figure.TextWrapping = TextWrapping.NoWrap;
                border.Child = null;
                border.Child = new Viewbox { Child = figure, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right };
            }
            Grid.SetColumn(border, column);
            Grid.SetColumnSpan(border, span);
            return border;
        }

        public static TextBlock Text(string value, bool strong = false) => new()
        {
            Text = value, Style = (Style)CarbonDesktop.Resources["WorkspaceBody"], VerticalAlignment = VerticalAlignment.Center,
            FontWeight = strong ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal
        };

        private static Grid Row(bool top = false)
        {
            var grid = new Grid();
            foreach (var width in Columns) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            if (top) grid.BorderThickness = new Thickness(0, 1, 0, 0);
            if (top) grid.BorderBrush = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"];
            return grid;
        }

        private sealed class ItemBlock
        {
            private readonly MeasurementBook book;
            private readonly MeasurementTemplate template;
            private readonly int[] slots;
            private readonly string[] headers;
            private readonly List<RowEditor> rows = [];
            private readonly StackPanel rowPanel = new();
            private readonly TextBlock total = Text("", true);
            private readonly TextBlock amount = Text("", true);
            private readonly TextBlock rate = Text("");
            private readonly TextBlock unit = Text("");
            private readonly TextBlock diagnostic = Text("");
            private readonly StackPanel details = new() { Visibility = Visibility.Collapsed };
            private readonly Button toggle = new() { MinHeight = CarbonDesktop.CompactControlHeight,
                Padding = CarbonDesktop.ControlPadding, FontFamily = CarbonDesktop.Font, FontSize = CarbonDesktop.BodySize };
            private readonly TextBlock pasteNote = Text("");
            private readonly int number;
            private bool built;

            public ItemBlock(MeasurementBook book, DraftItem item, int number, bool expand)
            {
                this.book = book;
                this.number = number;
                Item = item;
                template = MeasurementTemplate.Find(item.Template);
                (slots, headers) = Layout(template);
                var (code, _) = book.describe(item);
                Title = $"{number}. {(code.Length > 0 ? $"{code} · " : "")}{item.Description}";
                var body = Row();
                var describe = new StackPanel { Spacing = WorkspaceSpacing.Micro, Children = { Text(Title, true) } };
                describe.Children.Add(Text($"{template.Label} · {string.Join(" × ", template.Fields.Select(field => field.Label))}"
                    + (item.Package.Length + item.Chapter.Length > 0 ? $" · {string.Join(" / ", new[] { item.Package, item.Chapter }.Where(part => part.Length > 0))}" : "")));
                describe.Children.Add(diagnostic);
                CarbonButtons.Ghost(toggle);
                toggle.Click += (_, _) => { if (details.Visibility == Visibility.Visible) Collapse(); else Expand(); };
                toggle.HorizontalAlignment = HorizontalAlignment.Left;
                describe.Children.Add(toggle);
                body.Children.Add(Cell(describe, 0, span: 4));
                body.Children.Add(Cell(unit, 4));
                body.Children.Add(Cell(rate, 5, right: true));
                body.Children.Add(Cell(total, 6, right: true));
                body.Children.Add(Cell(amount, 7, span: 2, right: true));

                var stack = new StackPanel { Children = { body, details } };
                AutomationProperties.SetName(stack, $"Work item {number}: {item.Description}");
                Root = stack;
                if (expand) Expand();
                else UpdateToggle();
            }

            public DraftItem Item { get; }
            public string Title { get; }
            public FrameworkElement Root { get; }

            public Control? FirstInput
            {
                get
                {
                    Expand();
                    return rows.FirstOrDefault(row => row.Editable)?.First;
                }
            }

            private void UpdateToggle()
            {
                var count = built ? rows.Count(row => !row.Removed && row.Read() is not null) : Item.Rows.Count;
                var open = details.Visibility == Visibility.Visible;
                toggle.Content = open ? "Hide measurements" : $"Show measurements ({count} row{(count == 1 ? "" : "s")})";
                AutomationProperties.SetName(toggle, $"{(open ? "Hide" : "Show")} measurements for item {number}");
            }

            private void Collapse()
            {
                details.Visibility = Visibility.Collapsed;
                UpdateToggle();
            }

            /// <summary>Builds the specification text and row table on first use, then shows them.</summary>
            private void Expand()
            {
                if (!built)
                {
                    built = true;
                    var (_, text) = book.describe(Item);
                    if (text.Length > 0)
                    {
                        var specification = Row();
                        var source = new Expander { Header = "Work specification", Content = Text(Reflow(text)),
                            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                        specification.Children.Add(Cell(source, 0, span: 9));
                        details.Children.Add(specification);
                    }
                    // Sl | Item | Deduct | Nos | Length | Breadth | Height | Quantity
                    var columns = Row();
                    columns.Children.Add(Cell(Text("Sl", true), 0, header: true));
                    columns.Children.Add(Cell(Text("Item", true), 1, header: true));
                    columns.Children.Add(Cell(Text("Deduct", true), 2, header: true));
                    columns.Children.Add(Cell(Text("Nos", true), 3, header: true, right: true));
                    for (var slot = 0; slot < 3; slot++)
                    {
                        var active = slots.Contains(slot);
                        var label = Text(active ? headers[slot] : "—", true);
                        if (!active) label.Opacity = 0.45;
                        columns.Children.Add(Cell(label, 4 + slot, header: true, right: true));
                    }
                    columns.Children.Add(Cell(Text("Quantity", true), 7, header: true, right: true));
                    columns.Children.Add(Cell(Text(""), 8, header: true));
                    details.Children.Add(columns);
                    details.Children.Add(rowPanel);
                    foreach (var row in Item.Rows) AddRow(row);
                    if (book.editable)
                    {
                        AddRow(null);
                        var add = new Button { MinHeight = CarbonDesktop.CompactControlHeight, Padding = CarbonDesktop.ControlPadding,
                            Margin = new Thickness(0, 8, 0, 0) };
                        CarbonActionIcons.SetLabel(add, "Add row");
                        CarbonButtons.Ghost(add);
                        add.Click += (_, _) => AddRow(null).Focus();
                        AutomationProperties.SetName(add, $"Add measurement row to item {number}");
                        var paste = new Button { MinHeight = CarbonDesktop.CompactControlHeight, Padding = CarbonDesktop.ControlPadding };
                        CarbonActionIcons.SetLabel(paste, "Paste rows");
                        CarbonButtons.Ghost(paste);
                        paste.Click += async (_, _) => await PasteRows();
                        AutomationProperties.SetName(paste, $"Paste measurement rows from the clipboard into item {number}");
                        ToolTipService.SetToolTip(paste, "Paste tab-separated spreadsheet rows: Item, Deduct, Nos, Length, Breadth, Height. Ctrl+D in a cell copies the cell above.");
                        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related,
                            Margin = new Thickness(0, 8, 0, 0), Children = { add, paste } };
                        if (book.openAssembly is { } assemble && (Item.Assembly is not null || template.Unit is "m²" or "m³"))
                        {
                            var assembly = new Button { MinHeight = CarbonDesktop.CompactControlHeight, Padding = CarbonDesktop.ControlPadding };
                            CarbonActionIcons.SetLabel(assembly, Item.Assembly is null ? "Add assembly" : "Edit assembly");
                            CarbonButtons.Ghost(assembly);
                            assembly.Click += (_, _) => assemble(Item.Id);
                            AutomationProperties.SetName(assembly, $"Edit the measurement assembly of item {number}");
                            actions.Children.Add(assembly);
                        }
                        add.Margin = new Thickness(0);
                        details.Children.Add(actions);
                        details.Children.Add(pasteNote);
                    }
                    Refresh(book.prices.GetValueOrDefault(Item.Id));
                }
                details.Visibility = Visibility.Visible;
                UpdateToggle();
            }

            private RowEditor AddRow(MeasurementRow? row)
            {
                var editor = new RowEditor(this, row, rows.Count + 1);
                rows.Add(editor);
                rowPanel.Children.Add(editor.Root);
                return editor;
            }

            /// <summary>Fills new rows from spreadsheet text on the clipboard; the table then previews every quantity before saving.</summary>
            private async Task PasteRows()
            {
                string? text;
                try { text = await Windows.ApplicationModel.DataTransfer.Clipboard.GetContent().GetTextAsync(); }
                catch (Exception error) when (error is System.Runtime.InteropServices.COMException or InvalidOperationException)
                {
                    pasteNote.Text = "The clipboard is busy. Try again.";
                    return;
                }
                var result = MeasurementPaste.Parse(text);
                if (result.Error is { } problem) { pasteNote.Text = problem; return; }
                for (var index = 0; index < result.Rows.Count; index++)
                    foreach (var slot in Enumerable.Range(0, 3).Where(slot => !slots.Contains(slot) && result.Rows[index].Dimensions[slot].Length > 0))
                    {
                        pasteNote.Text = $"Paste row {index + 1}: this item has no {DefaultHeaders[slot]} column.";
                        return;
                    }
                foreach (var pasted in result.Rows)
                {
                    var target = rows.LastOrDefault(row => !row.Removed && row.Editable && row.Read() is null) ?? AddRow(null);
                    target.Fill(pasted);
                }
                AddRow(null);
                pasteNote.Text = $"Pasted {result.Rows.Count} row{(result.Rows.Count == 1 ? "" : "s")}. Review the quantities, then save.";
                book.Edited(this);
                UpdateToggle();
            }

            /// <summary>Ctrl+D: copies the cell above into this cell.</summary>
            private void FillDown(RowEditor current, int column)
            {
                var above = rows.TakeWhile(row => row != current).LastOrDefault(row => !row.Removed);
                if (above is null) return;
                if (!current.Take(column, above)) pasteNote.Text = "Replace linked quantities in the drawing viewer.";
            }

            private bool MoveDown(RowEditor current, int column)
            {
                var index = rows.IndexOf(current);
                var next = rows.Skip(index + 1).FirstOrDefault(row => !row.Removed && row.Editable);
                if (next is null && current.Read() is not null) next = AddRow(null);
                return next?.Focus(column) == true;
            }

            /// <summary>The item as edited; an item that was never expanded is unchanged.</summary>
            public DraftItem Read() => !built ? Item : Item with
            {
                Rows = rows.Where(row => !row.Removed).Select(row => row.Read()).OfType<MeasurementRow>().ToArray()
            };

            public void Changed() => book.Edited(this);

            public void Remove(RowEditor editor)
            {
                editor.Removed = true;
                rowPanel.Children.Remove(editor.Root);
                var serial = 1;
                foreach (var row in rows.Where(row => !row.Removed)) row.Number(serial++);
                book.Edited(this);
                UpdateToggle();
            }

            public void Refresh(BookPrice? line)
            {
                var current = Read();
                var sheet = MeasurementCalculator.Calculate(current);
                foreach (var row in rows.Where(row => !row.Removed)) row.Show(row.Id is { } id ? sheet.Rows.GetValueOrDefault(id) : null);
                unit.Text = line?.Unit is { Length: > 0 } pricing ? pricing : template.Unit;
                rate.Text = Money(line?.Rate);
                var none = book.emptyIsZero && current.Rows.Count == 0;
                total.Text = $"{Quantity(none ? 0m : sheet.Net)} {template.Unit}";
                amount.Text = Money(line?.Amount);
                diagnostic.Text = (none ? null : sheet.Diagnostic) ?? line?.Status ?? "";
                diagnostic.Visibility = diagnostic.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            public sealed class RowEditor
            {
                private readonly ItemBlock owner;
                private readonly MeasurementRow? original;
                private readonly MeasurementRow seed;
                private readonly TextBlock serial = Text("");
                private readonly TextBox description;
                private readonly CheckBox deduct;
                private readonly TextBox count;
                private readonly TextBox[] dimensions = new TextBox[3];
                private readonly TextBlock quantity = Text("");
                private readonly List<(Button Button, string Name)> actionButtons = [];

                public RowEditor(ItemBlock owner, MeasurementRow? row, int number)
                {
                    this.owner = owner;
                    original = row;
                    seed = row ?? new MeasurementRow(Guid.NewGuid().ToString("N"), "", false, "1", "", "", "", "", "");
                    Editable = owner.book.editable && row?.Evidence is null && row?.AssemblyOutput != true && row?.LinkedFrom is null && row?.MappedFrom is null;
                    // A row drawn in ARTO drawing takeoff shows the sizes it was measured with; they are not typed values.
                    var values = seed.Evidence is { Xref: not null }
                        ? [.. XrefMeasure.Sizes(owner.Item, seed), "", "", ""] : new[] { seed.A, seed.B, seed.C };
                    description = Input(seed.Description, "Location or description", column: 0, left: true);
                    deduct = new CheckBox { IsChecked = seed.Deduct, MinWidth = 0, IsEnabled = Editable, HorizontalAlignment = HorizontalAlignment.Center };
                    AutomationProperties.SetName(deduct, "Deduct");
                    count = Input(original is null ? "" : seed.Count, "Nos", column: 1);
                    for (var slot = 0; slot < 3; slot++)
                    {
                        var field = Array.IndexOf(owner.slots, slot);
                        dimensions[slot] = Input(field >= 0 ? values[field] : "", owner.headers[slot], column: slot + 2);
                        if (field < 0) { dimensions[slot].IsEnabled = false; dimensions[slot].PlaceholderText = "—"; }
                    }
                    if (seed.Formula.Length > 0)
                        ToolTipService.SetToolTip(quantity, $"Formula: {seed.Formula}");

                    Root = Row();
                    Root.Children.Add(Cell(serial, 0));
                    Root.Children.Add(Cell(description, 1));
                    Root.Children.Add(Cell(deduct, 2));
                    Root.Children.Add(Cell(count, 3));
                    for (var slot = 0; slot < 3; slot++) Root.Children.Add(Cell(dimensions[slot], 4 + slot));
                    Root.Children.Add(Cell(quantity, 7, right: true));
                    // A drawing takeoff row cannot be retyped, but it can be removed.
                    if (Editable || owner.book.editable && row?.Evidence is not null && row.LinkedFrom is null && row.MappedFrom is null)
                    {
                        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Micro };
                        Button Icon(string name, RoutedEventHandler click, bool remove = false)
                        {
                            var button = new Button { Padding = new Thickness(WorkspaceSpacing.Micro),
                                MinWidth = CarbonDesktop.CompactControlHeight, MinHeight = CarbonDesktop.CompactControlHeight };
                            CarbonActionIcons.SetMeasurementIcon(button, remove, name);
                            CarbonButtons.Ghost(button, remove);
                            button.Click += click;
                            actionButtons.Add((button, name));
                            return button;
                        }
                        if (Editable && owner.book.openDetails is { } open)
                            actions.Children.Add(Icon("Formula and notes", (_, _) =>
                            {
                                if (Read() is { } current) open(owner.Item.Id, current.Id);
                            }));
                        actions.Children.Add(Icon("Remove row", (_, _) => owner.Remove(this), remove: true));
                        Root.Children.Add(Cell(actions, 8));
                    }
                    deduct.Click += (_, _) => owner.Changed();
                    Number(number);
                }

                public Grid Root { get; }
                public bool Editable { get; }
                public bool Removed { get; set; }
                public TextBox Box(int column) => column switch { 0 => description, 1 => count, _ => dimensions[column - 2] };

                /// <summary>Sets the cell at <paramref name="column"/> from the same cell of another row, when this row is editable there.</summary>
                public bool Take(int column, RowEditor source)
                {
                    var box = Box(column);
                    if (!Editable || !box.IsEnabled) return false;
                    box.Text = source.Box(column).Text;
                    return true;
                }

                /// <summary>Loads one pasted line into this row.</summary>
                public void Fill(PastedMeasurement pasted)
                {
                    description.Text = pasted.Description;
                    deduct.IsChecked = pasted.Deduct;
                    count.Text = pasted.Count;
                    for (var slot = 0; slot < 3; slot++)
                        if (dimensions[slot].IsEnabled) dimensions[slot].Text = pasted.Dimensions[slot];
                }

                public Control First => description;
                public string? Id => Read()?.Id;

                public bool Focus(int column = 0) => (column switch
                {
                    0 => description, 1 => count, _ => dimensions[column - 2]
                }).Focus(FocusState.Programmatic);
                /// <summary>Numbers the row, and names each of its controls with that number so no two rows sound alike.</summary>
                public void Number(int number)
                {
                    serial.Text = number.ToString(CultureInfo.InvariantCulture);
                    var where = $"row {number} of item {owner.number}";
                    AutomationProperties.SetName(description, $"Location or description, {where}");
                    AutomationProperties.SetName(deduct, $"Deduct, {where}");
                    AutomationProperties.SetName(count, $"Nos, {where}");
                    for (var slot = 0; slot < 3; slot++)
                        AutomationProperties.SetName(dimensions[slot], $"{owner.headers[slot]}, {where}");
                    foreach (var (button, name) in actionButtons) AutomationProperties.SetName(button, $"{name}, {where}");
                }

                private TextBox Input(string value, string name, int column, bool left = false)
                {
                    var box = new TextBox { Text = value, IsReadOnly = !Editable, MinWidth = 0, BorderThickness = new Thickness(0),
                        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                        FontFamily = CarbonDesktop.Font,
                        FontSize = CarbonDesktop.BodySize, MinHeight = CarbonDesktop.CompactControlHeight,
                        Padding = CarbonDesktop.ControlPadding,
                        TextAlignment = left ? TextAlignment.Left : TextAlignment.Right, TextWrapping = left ? TextWrapping.Wrap : TextWrapping.NoWrap };
                    AutomationProperties.SetName(box, name);
                    box.TextChanged += (_, _) => owner.Changed();
                    box.KeyDown += (_, args) =>
                    {
                        if (Editable && args.Key == Windows.System.VirtualKey.Enter)
                            args.Handled = owner.MoveDown(this, column);
                        else if (Editable && args.Key == Windows.System.VirtualKey.D &&
                            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control)
                                .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down))
                        {
                            owner.FillDown(this, column);
                            args.Handled = true;
                        }
                    };
                    return box;
                }

                /// <summary>The row as entered, or null for an untouched blank row.</summary>
                public MeasurementRow? Read()
                {
                    var values = new[] { seed.A, seed.B, seed.C };
                    for (var field = 0; field < owner.slots.Length && field < 3 && seed.Evidence is not { Xref: not null }; field++)
                        values[field] = dimensions[owner.slots[field]].Text.Trim();
                    var row = seed with
                    {
                        Description = description.Text.Trim(), Deduct = deduct.IsChecked == true,
                        Count = count.Text.Trim().Length == 0 ? "1" : count.Text.Trim(), A = values[0], B = values[1], C = values[2]
                    };
                    var blank = original is null && row.Description.Length == 0 && count.Text.Trim().Length == 0
                        && dimensions.All(box => box.Text.Trim().Length == 0) && !row.Deduct;
                    return blank ? null : row;
                }

                public void Show(MeasurementResult? result)
                {
                    quantity.Text = result is null ? "" : Quantity(result.Quantity);
                    quantity.Foreground = result?.Diagnostic is null
                        ? (Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextFillColorPrimaryBrush"]
                        : (Brush)Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
                    if (result?.Diagnostic is { } message)
                    {
                        quantity.Text = result.Quantity is null ? "Check" : quantity.Text;
                        ToolTipService.SetToolTip(quantity, message);
                        AutomationProperties.SetHelpText(quantity, message);
                    }
                    else
                    {
                        var help = seed.Formula.Length == 0 ? "" : $"Formula: {seed.Formula}";
                        ToolTipService.SetToolTip(quantity, help.Length == 0 ? null : help);
                        AutomationProperties.SetHelpText(quantity, help);
                    }
                }
            }
        }

        /// <summary>Compares items by value, including their measurement rows.</summary>
        private sealed class ItemComparer : IEqualityComparer<DraftItem>
        {
            public static ItemComparer Instance { get; } = new();
            public bool Equals(DraftItem? x, DraftItem? y) =>
                x is not null && y is not null && (x with { Rows = [] }) == (y with { Rows = [] }) && x.Rows.SequenceEqual(y.Rows);
            public int GetHashCode(DraftItem item) => item.Id.GetHashCode(StringComparison.Ordinal);
        }
    }
}
