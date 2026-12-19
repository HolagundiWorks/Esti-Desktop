using Esti.Domain;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>Read-only definitions and tables for one planning authority.</summary>
internal static class ZoningReferencePage
{
    internal static ScrollViewer Create(ZoningReferenceSet set)
    {
        var body = new StackPanel { Spacing = WorkspaceSpacing.Section, MaxWidth = 1100,
            HorizontalAlignment = HorizontalAlignment.Left };
        var source = ToolWindows.Caption($"Source: {set.Source}");
        source.TextWrapping = TextWrapping.Wrap;
        body.Children.Add(source);
        body.Children.Add(Section("Definitions", null, DefinitionList(set.Definitions)));
        foreach (var category in ZoningReference.Categories)
            foreach (var table in set.Tables.Where(table => table.Category == category))
                body.Children.Add(Section(table.Title, $"{category} · {table.Citation}", TableGrid(table), table.Note));
        var scroll = new ScrollViewer { Content = new Border {
            Padding = new Thickness(0, WorkspaceSpacing.Related, WorkspaceSpacing.Padding, WorkspaceSpacing.Padding), Child = body } };
        AutomationProperties.SetName(scroll, $"{set.Name} zoning reference tables");
        return scroll;
    }

    private static StackPanel Section(string title, string? caption, FrameworkElement content, string? note = null)
    {
        var section = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { ToolWindows.Heading(title) } };
        if (caption is not null) section.Children.Add(ToolWindows.Caption(caption));
        section.Children.Add(content);
        if (note is not null) section.Children.Add(Wrapped(ToolWindows.Caption(note)));
        return section;
    }

    private static StackPanel DefinitionList(IReadOnlyList<ZoningDefinition> definitions)
    {
        var list = new StackPanel { Spacing = WorkspaceSpacing.Related };
        foreach (var definition in definitions)
        {
            var term = ToolWindows.Body(definition.Term);
            term.FontWeight = FontWeights.SemiBold;
            list.Children.Add(new StackPanel { Spacing = WorkspaceSpacing.Fine,
                Children = { term, Wrapped(ToolWindows.Caption(definition.Meaning)) } });
        }
        return list;
    }

    private static StackPanel TableGrid(ZoningReferenceTable table)
    {
        var rows = new StackPanel();
        rows.Children.Add(Line(table.Columns, header: true));
        rows.Children.Add(ToolWindows.Divider());
        foreach (var row in table.Rows)
        {
            rows.Children.Add(Line(row, header: false));
            rows.Children.Add(ToolWindows.Divider());
        }
        AutomationProperties.SetName(rows, table.Title);
        return rows;
    }

    private static Grid Line(IReadOnlyList<string> cells, bool header)
    {
        var grid = new Grid { ColumnSpacing = WorkspaceSpacing.Gutter, Padding = new Thickness(0, WorkspaceSpacing.Micro, 0, WorkspaceSpacing.Micro) };
        for (var column = 0; column < cells.Count; column++)
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(column == 0 ? 1.6 : 1, GridUnitType.Star), MinWidth = 72 });
        for (var column = 0; column < cells.Count; column++)
        {
            var cell = Wrapped(header ? ToolWindows.Caption(cells[column]) : ToolWindows.Body(cells[column]));
            if (header) cell.FontWeight = FontWeights.SemiBold;
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }
        return grid;
    }

    private static TextBlock Wrapped(TextBlock text)
    {
        text.TextWrapping = TextWrapping.Wrap;
        text.IsTextSelectionEnabled = true;
        return text;
    }
}
