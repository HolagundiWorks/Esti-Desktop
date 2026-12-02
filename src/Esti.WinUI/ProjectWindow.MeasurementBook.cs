using System.Globalization;
using Esti.Domain;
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
        private readonly string quantityHeader;
        private readonly bool emptyIsZero;
        private readonly List<ItemBlock> items = [];

        /// <param name="describe">The SOR code and full specification shown for an item.</param>
        /// <param name="price">Unit, rate, amount and status per item id for the rows currently on screen.</param>
        /// <param name="openDetails">Opens the formula and notes editor for an item id and row id; null hides it.</param>
        public MeasurementBook(DraftEstimate draft, bool editable, Func<DraftItem, (string Code, string Specification)> describe,
            Func<DraftEstimate, IReadOnlyDictionary<string, BookPrice>> price, Action<string, string>? openDetails,
            string quantityHeader = "Total quantity", bool emptyIsZero = false)
        {
            this.openDetails = openDetails;
            this.draft = draft;
            this.describe = describe;
            this.price = price;
            this.editable = editable;
            this.quantityHeader = quantityHeader;
            this.emptyIsZero = emptyIsZero;
            foreach (var (item, index) in draft.Items.Select((item, index) => (item, index + 1)))
                items.Add(new ItemBlock(this, item, index));
            Recalculate();
        }

        /// <summary>The estimate view: SOR text from pinned works, prices from <see cref="EstimatePricing"/>.</summary>
        public static MeasurementBook ForEstimate(DraftEstimate draft, IReadOnlyList<WorkDefinition> resources, bool editable,
            Action<string, string> openDetails) => new(draft, editable,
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
            }, openDetails);

        public IEnumerable<FrameworkElement> Blocks => items.Select(block => block.Root);

        public Control? FirstInput(string? itemId) =>
            (items.FirstOrDefault(block => block.Item.Id == itemId) ?? items.FirstOrDefault())?.FirstInput;

        public DraftEstimate Read() => draft with { Items = items.Select(block => block.Read()).ToArray() };

        public bool Changed() => !Read().Items.SequenceEqual(draft.Items, ItemComparer.Instance);

        /// <summary>Raised after any edit has been recalculated.</summary>
        public event Action? Updated;

        private void Recalculate()
        {
            var prices = price(Read());
            foreach (var block in items) block.Refresh(prices.GetValueOrDefault(block.Item.Id));
            Updated?.Invoke();
        }

        /// <summary>Joins the line breaks and end-of-line hyphenation the SOR text carries over from its PDF source.</summary>
        public static string Reflow(string text) =>
            System.Text.RegularExpressions.Regex.Replace(
                System.Text.RegularExpressions.Regex.Replace(text.Replace("\r", ""), @"(?<=[a-z])-\n(?=[a-z])", ""), @"\s*\n\s*", " ").Trim();

        public static string Quantity(decimal? value) => value?.ToString("0.000", CultureInfo.InvariantCulture) ?? "—";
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
                Child = content, Padding = new Thickness(8, 6, 8, 6),
                BorderBrush = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(column == 0 ? 1 : 0, 0, 1, 1)
            };
            if (header) border.Background = (Brush)Microsoft.UI.Xaml.Application.Current.Resources["CardBackgroundFillColorSecondaryBrush"];
            if (content is FrameworkElement element && right) element.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(border, column);
            Grid.SetColumnSpan(border, span);
            return border;
        }

        public static TextBlock Text(string value, bool strong = false) => new()
        {
            Text = value, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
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

            public ItemBlock(MeasurementBook book, DraftItem item, int number)
            {
                this.book = book;
                Item = item;
                template = MeasurementTemplate.Find(item.Template);
                (slots, headers) = Layout(template);
                var (code, text) = book.describe(item);
                var title = $"{number}. {(code.Length > 0 ? $"{code} · " : "")}{item.Description}";
                var specification = text.Length > 0 ? Reflow(text) : "";

                // Item | UOM | Rate | Total quantity | Amount
                var head = Row(top: true);
                head.Children.Add(Cell(Text("Item", true), 0, header: true, span: 4));
                head.Children.Add(Cell(Text("UOM", true), 4, header: true));
                head.Children.Add(Cell(Text("Rate", true), 5, header: true, right: true));
                head.Children.Add(Cell(Text(book.quantityHeader, true), 6, header: true, right: true));
                head.Children.Add(Cell(Text("Amount", true), 7, header: true, span: 2, right: true));
                var body = Row();
                var describe = new StackPanel { Spacing = 4, Children = { Text(title, true) } };
                if (specification.Length > 0) describe.Children.Add(Text(specification));
                describe.Children.Add(Text($"{template.Label} · {string.Join(" × ", template.Fields.Select(field => field.Label))}"
                    + (item.Package.Length + item.Chapter.Length > 0 ? $" · {string.Join(" / ", new[] { item.Package, item.Chapter }.Where(part => part.Length > 0))}" : "")));
                describe.Children.Add(diagnostic);
                body.Children.Add(Cell(describe, 0, span: 4));
                body.Children.Add(Cell(unit, 4));
                body.Children.Add(Cell(rate, 5, right: true));
                body.Children.Add(Cell(total, 6, right: true));
                body.Children.Add(Cell(amount, 7, span: 2, right: true));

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

                foreach (var row in item.Rows) AddRow(row);
                if (book.editable) AddRow(null);

                var stack = new StackPanel { Children = { head, body, columns, rowPanel } };
                if (book.editable)
                {
                    var add = new Button { Content = "Add row", MinHeight = 32, Margin = new Thickness(0, 8, 0, 0) };
                    add.Click += (_, _) =>
                    {
                        var editor = AddRow(null);
                        editor.Focus();
                    };
                    AutomationProperties.SetName(add, $"Add measurement row to item {number}");
                    stack.Children.Add(add);
                }
                AutomationProperties.SetName(stack, $"Work item {number}: {item.Description}");
                // A horizontal scroller measures its content with unlimited width, which would let the Item column
                // grow to the length of the SOR text. Fit the table to the visible width and scroll only below 820.
                var table = new Grid { Children = { stack }, HorizontalAlignment = HorizontalAlignment.Left };
                var scroller = new ScrollViewer
                {
                    Content = table, HorizontalScrollMode = ScrollMode.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollMode = ScrollMode.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 8, 0, 8)
                };
                scroller.SizeChanged += (_, args) => table.Width = Math.Max(820, args.NewSize.Width);
                Root = scroller;
            }

            public DraftItem Item { get; }
            public FrameworkElement Root { get; }
            public Control? FirstInput => rows.FirstOrDefault(row => row.Editable)?.First;

            private RowEditor AddRow(MeasurementRow? row)
            {
                var editor = new RowEditor(this, row, rows.Count + 1);
                rows.Add(editor);
                rowPanel.Children.Add(editor.Root);
                return editor;
            }

            public DraftItem Read() => Item with
            {
                Rows = rows.Where(row => !row.Removed).Select(row => row.Read()).OfType<MeasurementRow>().ToArray()
            };

            public void Changed() => book.Recalculate();

            public void Remove(RowEditor editor)
            {
                editor.Removed = true;
                rowPanel.Children.Remove(editor.Root);
                var number = 1;
                foreach (var row in rows.Where(row => !row.Removed)) row.Number(number++);
                book.Recalculate();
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

                public RowEditor(ItemBlock owner, MeasurementRow? row, int number)
                {
                    this.owner = owner;
                    original = row;
                    seed = row ?? new MeasurementRow(Guid.NewGuid().ToString("N"), "", false, "1", "", "", "", "", "");
                    Editable = owner.book.editable && row?.Evidence is null && row?.AssemblyOutput != true;
                    var values = new[] { seed.A, seed.B, seed.C };
                    description = Input(seed.Description, "Location or description", left: true);
                    deduct = new CheckBox { IsChecked = seed.Deduct, MinWidth = 0, IsEnabled = Editable, HorizontalAlignment = HorizontalAlignment.Center };
                    AutomationProperties.SetName(deduct, "Deduct");
                    count = Input(original is null ? "" : seed.Count, "Nos");
                    for (var slot = 0; slot < 3; slot++)
                    {
                        var field = Array.IndexOf(owner.slots, slot);
                        dimensions[slot] = Input(field >= 0 ? values[field] : "", owner.headers[slot]);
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
                    if (Editable)
                    {
                        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                        Button Icon(string glyph, string name, RoutedEventHandler click)
                        {
                            var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 14 }, Padding = new Thickness(6), MinWidth = 0 };
                            AutomationProperties.SetName(button, name);
                            ToolTipService.SetToolTip(button, name);
                            button.Click += click;
                            return button;
                        }
                        if (owner.book.openDetails is { } open)
                            actions.Children.Add(Icon("", "Formula and notes", (_, _) =>
                            {
                                if (Read() is { } current) open(owner.Item.Id, current.Id);
                            }));
                        actions.Children.Add(Icon("", "Remove row", (_, _) => owner.Remove(this)));
                        Root.Children.Add(Cell(actions, 8));
                    }
                    deduct.Click += (_, _) => owner.Changed();
                    Number(number);
                }

                public Grid Root { get; }
                public bool Editable { get; }
                public bool Removed { get; set; }
                public Control First => description;
                public string? Id => Read()?.Id;

                public void Focus() => description.Focus(FocusState.Programmatic);
                public void Number(int number) => serial.Text = number.ToString(CultureInfo.InvariantCulture);

                private TextBox Input(string value, string name, bool left = false)
                {
                    var box = new TextBox { Text = value, IsReadOnly = !Editable, MinWidth = 0, BorderThickness = new Thickness(0),
                        Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                        TextAlignment = left ? TextAlignment.Left : TextAlignment.Right, TextWrapping = left ? TextWrapping.Wrap : TextWrapping.NoWrap };
                    AutomationProperties.SetName(box, name);
                    box.TextChanged += (_, _) => owner.Changed();
                    return box;
                }

                /// <summary>The row as entered, or null for an untouched blank row.</summary>
                public MeasurementRow? Read()
                {
                    var values = new[] { seed.A, seed.B, seed.C };
                    for (var field = 0; field < owner.slots.Length && field < 3; field++)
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
                    else if (seed.Formula.Length == 0) ToolTipService.SetToolTip(quantity, null);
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
