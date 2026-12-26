using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace Esti.WinUI;

/// <summary>Carbon data table for selectable records: a header row, ruled 28 epx rows and aligned columns.</summary>
public sealed partial class ProjectWindow
{
    private sealed record TableColumn(string Title, double Weight, Func<object, string> Value, bool Numeric = false);

    private static TableColumn Column<T>(string title, double weight, Func<T, string> value, bool numeric = false) =>
        new(title, weight, row => row is T item ? value(item) : "", numeric);

    private static DataTemplate? tableRowTemplate;

    /// <summary>Shows the list's records in columns. Selection, items and events stay those of the list.</summary>
    private ListView AsTable(ListView list, params TableColumn[] columns)
    {
        tableRowTemplate ??= (DataTemplate)XamlReader.Load(
            "<DataTemplate xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Grid /></DataTemplate>");
        list.DisplayMemberPath = string.Empty;
        list.ItemTemplate = tableRowTemplate;

        var headings = TableRow("RateTableHeader", columns, column => column.Title, strong: true);
        var header = new StackPanel { Spacing = WorkspaceSpacing.Related };
        if (list.Header is string caption)
        {
            header.Children.Add(SectionHeading(caption));
            if (AutomationProperties.GetName(list).Length == 0) AutomationProperties.SetName(list, caption);
        }
        header.Children.Add(headings);
        list.Header = header;

        // WinUI insets and rounds its own selection, which does not meet the ruled cells, so the row draws it instead.
        ClearNativeSelection(list);
        var watched = new HashSet<SelectorItem>();
        // Below this width the columns would break words, so the table keeps it and scrolls sideways.
        var least = columns.Sum(LeastWidth);
        var narrow = false;
        list.SizeChanged += (_, args) =>
        {
            var next = args.NewSize.Width < least;
            if (next == narrow) return;
            narrow = next;
            ScrollViewer.SetHorizontalScrollMode(list, narrow ? ScrollMode.Enabled : ScrollMode.Disabled);
            ScrollViewer.SetHorizontalScrollBarVisibility(list, narrow ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
            headings.Width = RowWidth();
            foreach (var row in watched.Select(item => item.ContentTemplateRoot).OfType<Grid>()) row.Width = RowWidth();
        };
        double RowWidth() => narrow ? least : double.NaN;

        list.ContainerContentChanging += (_, args) =>
        {
            if (args.ItemContainer.ContentTemplateRoot is not Grid cells) return;
            var item = args.Item;
            Fill(cells, columns, column => column.Value(item));
            cells.Width = RowWidth();
            MarkSelected(cells, args.ItemContainer.IsSelected);
            if (watched.Add(args.ItemContainer))
                args.ItemContainer.RegisterPropertyChangedCallback(SelectorItem.IsSelectedProperty, (sender, _) =>
                {
                    if (sender is SelectorItem { ContentTemplateRoot: Grid row } container) MarkSelected(row, container.IsSelected);
                });
            args.ItemContainer.Padding = new Thickness(0);
            args.ItemContainer.MinHeight = CarbonDesktop.CommandHeight;
            args.ItemContainer.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetName(args.ItemContainer,
                string.Join(", ", columns.Select(column => column.Value(item)).Where(value => value.Length > 0)));
            args.Handled = true;
        };
        if (list.SelectionMode == ListViewSelectionMode.Single) Paginate(list);
        return list;
    }

    private static double LeastWidth(TableColumn column) => column.Numeric ? 96 : Math.Clamp(column.Weight * 72, 72, 200);

    private static void ClearNativeSelection(ListView list)
    {
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { "", "PointerOver", "Pressed" }) list.Resources["ListViewItemBackgroundSelected" + state] = clear;
        list.Resources["ListViewItemSelectionIndicatorVisualEnabled"] = false;
    }

    private static void MarkSelected(Grid row, bool selected)
    {
        if (row.Children.LastOrDefault() is Border { Tag: "selected" } mark) row.Children.Remove(mark);
        row.Style = selected ? (Style)CarbonDesktop.Resources["TableRowSelected"] : null;
        if (selected) row.Children.Add(new Border { Tag = "selected", Style = (Style)CarbonDesktop.Resources["TableRowMark"] });
    }

    /// <summary>Carbon popover: an information button beside a section heading that opens a short explanation.</summary>
    private void AddTip(Panel section, string explanation)
    {
        if (section.Children[0] is not TextBlock heading) return;
        var tip = new Button { Content = CarbonActionIcons.NavigationIcon("information") };
        CarbonButtons.Ghost(tip);
        tip.Padding = new Thickness(WorkspaceSpacing.Micro);
        AutomationProperties.SetName(tip, $"About {heading.Text.ToLowerInvariant()}");
        ToolTipService.SetToolTip(tip, AutomationProperties.GetName(tip));
        var text = Label(explanation);
        text.MaxWidth = 320;
        tip.Flyout = new Flyout { Content = text };
        section.Children.RemoveAt(0);
        heading.VerticalAlignment = VerticalAlignment.Center;
        section.Children.Insert(0, new StackPanel
            { Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related, Children = { heading, tip } });
    }

    private const int TablePageSize = 25;

    /// <summary>
    /// Carbon pagination under the table. It watches ItemsSource, so callers keep setting all their records; a longer set
    /// is shown a page at a time, starting with the page that holds the selection.
    /// </summary>
    private void Paginate(ListView list)
    {
        Array all = Array.Empty<object>();
        var page = 0;
        var setting = false;
        object? chosen = null;
        var range = Label("");
        range.VerticalAlignment = VerticalAlignment.Center;
        var previous = CreateCommandButton("Previous");
        var next = CreateCommandButton("Next");
        var pager = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = WorkspaceSpacing.Related,
            HorizontalAlignment = HorizontalAlignment.Right, Children = { range, previous, next }
        };

        void ShowPage()
        {
            var count = Math.Min(TablePageSize, all.Length - page * TablePageSize);
            var slice = Array.CreateInstance(all.GetType().GetElementType()!, count);
            Array.Copy(all, page * TablePageSize, slice, 0, count);
            // A record chosen on another page is still chosen when its page comes back.
            var selected = chosen = list.SelectedItem ?? chosen;
            setting = true;
            list.ItemsSource = slice;
            if (selected is not null && Array.IndexOf(slice, selected) >= 0) list.SelectedItem = selected;
            setting = false;
            range.Text = $"{page * TablePageSize + 1}–{page * TablePageSize + count} of {all.Length}";
            previous.IsEnabled = page > 0;
            next.IsEnabled = (page + 1) * TablePageSize < all.Length;
        }

        void Take()
        {
            if (setting) return;
            if (list.ItemsSource is not Array source || source.Length <= TablePageSize)
            {
                list.Footer = null;
                return;
            }
            all = source;
            chosen = null;
            page = list.SelectedItem is { } item ? Math.Max(0, Array.IndexOf(all, item)) / TablePageSize : 0;
            // The page is the scroll limit, so the pager stays under the last row.
            list.MaxHeight = double.PositiveInfinity;
            list.Footer = pager;
            ShowPage();
        }

        previous.Click += (_, _) => { page--; ShowPage(); };
        next.Click += (_, _) => { page++; ShowPage(); };
        list.RegisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, (_, _) => Take());
        Take();
    }

    /// <summary>Carbon empty state: a pictogram above the sentence that says what to do next.</summary>
    private StackPanel EmptyState(string pictogram, string message)
    {
        var text = Label(message);
        var art = CarbonActionIcons.Pictogram(pictogram, text);
        art.HorizontalAlignment = HorizontalAlignment.Left;
        return new() { Spacing = WorkspaceSpacing.Section, Children = { art, text } };
    }

    private static Grid TableRow(string style, TableColumn[] columns, Func<TableColumn, string> value, bool strong)
    {
        var grid = new Grid { Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources[style] };
        Fill(grid, columns, value, strong);
        return grid;
    }

    private static void Fill(Grid grid, TableColumn[] columns, Func<TableColumn, string> value, bool strong = false)
    {
        var cells = new TableCells(columns);
        grid.Children.Clear();
        grid.Children.Add(cells);
        foreach (var column in columns)
        {
            var text = new TextBlock
            {
                // Figures stay on one line; words wrap.
                Text = value(column), TextWrapping = column.Numeric ? TextWrapping.NoWrap : TextWrapping.Wrap, FontFamily = CarbonDesktop.Font,
                FontSize = CarbonDesktop.BodySize, Margin = CarbonDesktop.CellPadding,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = column.Numeric ? TextAlignment.Right : TextAlignment.Left
            };
            if (strong) text.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            cells.Children.Add(new Border
            {
                // A figure too long for its column is drawn smaller rather than cut off or broken.
                Child = column.Numeric ? new Viewbox { Child = text, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Right } : text, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["RateTableCell"]
            });
        }
    }

    /// <summary>Column widths from the table width alone. A Grid also weighs the text, so its rows stop lining up with the header when space is short.</summary>
    private sealed partial class TableCells(TableColumn[] columns) : Panel
    {
        private double[] Widths(double available)
        {
            // Short counts, weighted under one, need less than figures and amounts.
            var least = columns.Select(column => !column.Numeric ? 0 : column.Weight < 1 ? 64d : 96d).ToArray();
            var widths = new double[columns.Length];
            var open = Enumerable.Range(0, columns.Length).ToList();
            while (open.Count > 0)
            {
                var share = Math.Max(0, available - widths.Sum()) / open.Sum(i => columns[i].Weight);
                var held = open.Where(i => columns[i].Weight * share < least[i]).ToArray();
                foreach (var i in held.Length > 0 ? held : [.. open])
                {
                    widths[i] = Math.Max(least[i], columns[i].Weight * share);
                    open.Remove(i);
                }
                if (held.Length == 0) break;
            }
            return widths;
        }

        protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size available)
        {
            var width = double.IsInfinity(available.Width) ? columns.Sum(column => column.Weight) * 96 : available.Width;
            var widths = Widths(width);
            var height = 0d;
            for (var i = 0; i < Children.Count; i++)
            {
                Children[i].Measure(new(widths[i], double.PositiveInfinity));
                height = Math.Max(height, Children[i].DesiredSize.Height);
            }
            return new(width, height);
        }

        protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size final)
        {
            var widths = Widths(final.Width);
            var left = 0d;
            for (var i = 0; i < Children.Count; i++)
            {
                Children[i].Arrange(new(left, 0, widths[i], final.Height));
                left += widths[i];
            }
            return final;
        }
    }
}
