using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

internal sealed class ZoningResults : ContentControl
{
    private readonly WorkspaceGrid cards = new(WorkspaceComposition.Paired, WorkspaceSpacing.Gutter);

    public ZoningResults()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Clear();
    }

    public void Clear()
    {
        cards.Children.Clear();
        var hint = ToolWindows.Body("Enter site inputs and calculate to see the results.");
        hint.TextWrapping = TextWrapping.Wrap;
        Content = hint;
    }

    public ReportTable[] Show(IEnumerable<(string Label, string Value)> rows)
    {
        cards.Children.Clear();
        Content = cards;
        var sections = rows.ToLookup(row => Section(row.Label));
        var tables = new List<ReportTable>();
        foreach (var title in new[] { "FAR and coverage", "Setbacks and building lines", "Parking", "Corridor width", "Site and proposal checks" })
        {
            if (!sections.Contains(title)) continue;
            var content = new StackPanel { Spacing = WorkspaceSpacing.Related,
                Children = { ToolWindows.Heading(title), ToolWindows.Divider() } };
            foreach (var (label, value) in sections[title])
            {
                var name = ToolWindows.Caption(label);
                var result = ToolWindows.Body(value);
                name.TextWrapping = result.TextWrapping = TextWrapping.Wrap;
                result.TextAlignment = TextAlignment.Right;
                var line = new Grid { ColumnSpacing = WorkspaceSpacing.Related };
                line.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
                line.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
                Grid.SetColumn(result, 1);
                line.Children.Add(name);
                line.Children.Add(result);
                content.Children.Add(line);
            }
            cards.Children.Add(ToolWindows.Layer(content));
            tables.Add(new(title, [new("Measure", 44), new("Result", 56)],
                sections[title].Select(row => new ReportRow([row.Label, row.Value])).ToArray()));
        }
        return tables.ToArray();
    }

    private static string Section(string label)
    {
        if (label.Contains("parking", StringComparison.OrdinalIgnoreCase) || label.StartsWith("Two-wheeler") || label.StartsWith("Car spaces") || label.StartsWith("RMP car bay"))
            return "Parking";
        if (label.Contains("corridor", StringComparison.OrdinalIgnoreCase)) return "Corridor width";
        if (label.Contains("setback", StringComparison.OrdinalIgnoreCase) || label.Contains("building line", StringComparison.OrdinalIgnoreCase)
            || label.StartsWith("2003 Table 4"))
            return "Setbacks and building lines";
        if (label is "Plot area" || label.Contains("FAR", StringComparison.Ordinal) || label.Contains("coverage", StringComparison.OrdinalIgnoreCase)
            || label.Contains("footprint", StringComparison.OrdinalIgnoreCase))
            return "FAR and coverage";
        return "Site and proposal checks";
    }
}
