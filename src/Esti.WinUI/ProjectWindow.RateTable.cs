using System.Globalization;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using XamlApplication = Microsoft.UI.Xaml.Application;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record RateColumn(string Title, double Width, Func<RateCardRow, string> Value,
        bool Numeric = false, bool WorkSpecification = false);

    private void ConfigureRateColumns()
    {
        if (rateColumnCategory == rateCategory) return;

        rateColumnCategory = rateCategory;
        sortedRateColumn = null;
        rateSortDescending = false;
        var code = new RateColumn("Code", 92, row => row.Code);
        var description = Field("Description", 360, "description");
        var unit = Field("Unit", 90, "unit");
        var source = new RateColumn("Source", 220, row => row.SourceReference);
        rateColumns = rateCategory switch
        {
            "Materials" => [code, description, unit, Field("Category", 144, "category"), Field("HSN", 80, "hsn_code"),
                Field("GST", 72, "gst"), Field("Market rate (₹)", 152, "market_rate_inr", true), source],
            "Labour" => [code, description, Field("Employment class", 150, "employment_class"),
                .. Enumerable.Range(1, 3).SelectMany(zone => new[]
                {
                    Field($"Zone {zone} basic", 108, $"zone_{zone}_basic", true),
                    Field($"Zone {zone} DA", 108, $"zone_{zone}_da", true),
                    Field($"Zone {zone} total", 112, $"zone_{zone}_total", true)
                }), source],
            "Hire charges" => [code, description, unit, Field("Hire charge (₹)", 152, "operating_cost_inr", true), source],
            "Notes" => [new("Chapter", 220, row => rates.Chapters.GetValueOrDefault(row.Chapter, "")),
                Field("Note", 550, "description"), source],
            _ => [code, new("Specification", 510, row => string.Join(Environment.NewLine, row.Parents.Append(row.Description)),
                WorkSpecification: true),
                unit, Field("Rate (₹)", 128, "rate_inr", true), source]
        };

        var header = new Grid { Style = (Style)XamlApplication.Current.Resources["RateTableHeader"] };
        var buttons = new List<(RateColumn Column, Button Button)>();
        foreach (var column in rateColumns)
        {
            var button = new Button
            {
                Content = column.Title,
                Style = (Style)XamlApplication.Current.Resources["SubtleButtonStyle"],
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = column.Numeric ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            carbonDesktop.StyleButton(button);
            button.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            button.Click += (_, _) =>
            {
                rateSortDescending = sortedRateColumn == column && !rateSortDescending;
                sortedRateColumn = column;
                foreach (var (candidate, control) in buttons)
                {
                    control.Content = candidate == column
                        ? $"{candidate.Title} {(rateSortDescending ? "↓" : "↑")}" : candidate.Title;
                    AutomationProperties.SetName(control, candidate == column
                        ? $"{candidate.Title}, sorted {(rateSortDescending ? "descending" : "ascending")}" : candidate.Title);
                }
                ratePage = 0;
                RenderRatePage();
            };
            buttons.Add((column, button));
            AddRateCell(header, column, button);
        }
        rateTableHeader!.Content = header;
        rateTable!.Width = rateColumns.Sum(column => column.Width) + 16;
    }

    private static RateColumn Field(string title, double width, string key, bool numeric = false) =>
        new(title, width, row => row.Get(key), numeric);

    private IEnumerable<RateCardRow> DisplayedRateRows()
    {
        if (sortedRateColumn is not { } column) return rateMatches;
        if (!column.Numeric)
            return rateSortDescending
                ? rateMatches.OrderByDescending(column.Value, StringComparer.CurrentCultureIgnoreCase)
                : rateMatches.OrderBy(column.Value, StringComparer.CurrentCultureIgnoreCase);

        var rows = rateMatches.Select(row => (Row: row, Value: decimal.TryParse(column.Value(row),
            NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? (decimal?)value : null))
            .OrderBy(item => item.Value is null);
        return (rateSortDescending ? rows.ThenByDescending(item => item.Value) : rows.ThenBy(item => item.Value))
            .Select(item => item.Row);
    }

    private ListViewItem CreateRateRow(RateCardRow row)
    {
        var grid = new Grid();
        var details = new List<string>();
        foreach (var column in rateColumns)
        {
            var value = column.Value(row);
            var label = Label(value);
            if (column.WorkSpecification && row.Parents.Count > 0)
            {
                label.Text = "";
                label.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run
                    { Text = string.Join(Environment.NewLine, row.Parents) + Environment.NewLine });
                label.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run
                    { Text = row.Description, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            }
            label.Margin = CarbonDesktop.CellPadding;
            label.TextAlignment = column.Numeric ? TextAlignment.Right : TextAlignment.Left;
            if (value.Length > 0) details.Add($"{column.Title}: {value}");
            AddRateCell(grid, column, label);
        }
        var item = new ListViewItem
        {
            Tag = row, Content = grid, Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
        item.RegisterPropertyChangedCallback(Microsoft.UI.Xaml.Controls.Primitives.SelectorItem.IsSelectedProperty,
            (_, _) => MarkSelected(grid, item.IsSelected));
        AutomationProperties.SetName(item, string.Join(", ", details));
        return item;
    }

    private static void AddRateCell(Grid grid, RateColumn column, UIElement element)
    {
        var cell = new Border { Child = element, Style = (Style)XamlApplication.Current.Resources["RateTableCell"] };
        Grid.SetColumn(cell, grid.ColumnDefinitions.Count);
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(column.Width) });
        grid.Children.Add(cell);
    }
}
