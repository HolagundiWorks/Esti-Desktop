using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Esti.WinUI;

/// <summary>Carbon data table for selectable records: a header row, ruled 32 epx rows and aligned columns.</summary>
public sealed partial class ProjectWindow
{
    private sealed record TableColumn(string Title, double Weight, Func<object, string> Value, bool Numeric = false);

    private static TableColumn Column<T>(string title, double weight, Func<T, string> value, bool numeric = false) =>
        new(title, weight, row => row is T item ? value(item) : "", numeric);

    private static DataTemplate? tableRowTemplate;

    /// <summary>Shows the list's records in columns. Selection, items and events stay those of the list.</summary>
    private static ListView AsTable(ListView list, params TableColumn[] columns)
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

        list.ContainerContentChanging += (_, args) =>
        {
            if (args.ItemContainer.ContentTemplateRoot is not Grid cells) return;
            var item = args.Item;
            Fill(cells, columns, column => column.Value(item));
            args.ItemContainer.Padding = new Thickness(0);
            args.ItemContainer.MinHeight = 32;
            args.ItemContainer.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetName(args.ItemContainer,
                string.Join(", ", columns.Select(column => column.Value(item)).Where(value => value.Length > 0)));
            args.Handled = true;
        };
        return list;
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
        grid.Children.Clear();
        grid.ColumnDefinitions.Clear();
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
            var cell = new Border
            {
                Child = text, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["RateTableCell"]
            };
            Grid.SetColumn(cell, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(column.Weight, GridUnitType.Star), MinWidth = column.Numeric ? 96 : 0 });
            grid.Children.Add(cell);
        }
    }
}
