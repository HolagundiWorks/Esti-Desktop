using System.Text.Json;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Esti.WinUI.RegionalZoningWindow;

namespace Esti.WinUI;

internal static class ByloDefinitions
{
    private sealed record Definition(string Clause, string Text)
    {
        public string Label
        {
            get
            {
                var end = Text.IndexOf('’', 1);
                if (end < 0) end = Text.IndexOf(':');
                return end > 0 ? $"{Clause} · {Text[1..end].Trim()}" : Clause;
            }
        }
    }

    internal static FrameworkElement Create()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Catalogues", "kalaburagi-definitions.json");
        var entries = JsonSerializer.Deserialize<Definition[]>(File.ReadAllText(source), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
        var search = Field("Search definitions");
        var list = new ListView { SelectionMode = ListViewSelectionMode.Single };
        var term = ToolWindows.Heading("Definitions");
        var text = ToolWindows.Body("Select a term to read its definition.");
        term.TextWrapping = text.TextWrapping = TextWrapping.Wrap;
        var reference = new HyperlinkButton { Content = "Kalaburagi Draft 2041 · Section 2", NavigateUri = new Uri(KalaburagiZoning.Source) };
        var terms = new Grid { RowSpacing = WorkspaceSpacing.Related };
        terms.RowDefinitions.Add(new() { Height = GridLength.Auto });
        terms.RowDefinitions.Add(new());
        Grid.SetRow(list, 1);
        terms.Children.Add(search);
        terms.Children.Add(list);
        var columns = new Grid { ColumnSpacing = WorkspaceSpacing.Gutter, Padding = ToolWindows.PagePadding };
        columns.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
        var detail = new ScrollViewer
        {
            Content = new StackPanel { Spacing = WorkspaceSpacing.Related, Children = { term, text, reference } }
        };
        Grid.SetColumn(detail, 1);
        columns.Children.Add(terms);
        columns.Children.Add(detail);

        Definition[] filtered = [];
        search.TextChanged += (_, _) => Filter();
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0) return;
            var selected = filtered[list.SelectedIndex];
            term.Text = selected.Label;
            text.Text = selected.Text;
            detail.ChangeView(null, 0, null);
        };
        Filter();
        return columns;

        void Filter()
        {
            var query = search.Text.Trim();
            filtered = entries.Where(entry => entry.Clause.Contains(query, StringComparison.OrdinalIgnoreCase)
                || entry.Text.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            list.ItemsSource = filtered.Select(entry => entry.Label).ToArray();
            list.SelectedIndex = filtered.Length == 0 ? -1 : 0;
            if (filtered.Length != 0) return;
            term.Text = "No matching definitions";
            text.Text = "Try a different search term.";
        }
    }
}
