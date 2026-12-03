using System.Globalization;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Esti.WinUI;

/// <summary>
/// A separate window listing SOR works as chapter → specification → item, with code, unit and rate.
/// Double-clicking an item (or Add to estimate) sends it to the estimate open in the main window.
/// </summary>
internal sealed class SorReferenceWindow : Window
{
    private readonly RateCard rates;
    private readonly Func<RateCardRow, string, Task<string>> add;
    private readonly ComboBox version = new() { Header = "SOR rate version", MinWidth = 160 };
    private readonly TextBox search = new() { Header = "Find by code or text", PlaceholderText = "e.g. 8.1 or plaster", MinWidth = 260 };
    private readonly TreeView tree = new() { SelectionMode = TreeViewSelectionMode.Single };
    private readonly StackPanel detail = new() { Spacing = ToolWindows.Spacing, Padding = new Thickness(24, 0, 24, 16) };
    private readonly TextBlock status = ToolWindows.Caption("");
    private readonly Button addButton = new() { Content = "Add to estimate", IsEnabled = false };
    private Node? root;
    private Dictionary<string, string> chapters = [];

    private sealed class Node(string label, RateCardRow? row = null)
    {
        public string Label { get; } = label;
        public RateCardRow? Row { get; } = row;
        public string Text { get; init; } = "";
        public List<Node> Children { get; } = [];
        public override string ToString() => Label;
    }

    public SorReferenceWindow(RateCard rates, IReadOnlyList<string> versions, string initial, ElementTheme theme,
        Func<RateCardRow, string, Task<string>> add)
    {
        this.rates = rates;
        this.add = add;
        AutomationProperties.SetName(tree, "SOR items by chapter");
        AutomationProperties.SetName(addButton, "Add selected SOR item to the open estimate");

        var pin = ToolWindows.KeepOnTop(this);
        pin.VerticalAlignment = VerticalAlignment.Bottom;
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = ToolWindows.Spacing, Padding = new Thickness(24, 16, 24, 8),
            Children = { version, search, pin } };
        var hint = ToolWindows.Body("Double-click an item to add it to the estimate open in ESTI. Its unit sets the measurement dimensions.");
        hint.Margin = new Thickness(24, 0, 24, 8);
        var body = new Grid { ColumnSpacing = 0 };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star), MinWidth = 260 });
        body.Children.Add(new ScrollViewer { Content = tree, Padding = new Thickness(16, 0, 8, 0) });
        var side = new ScrollViewer { Content = detail };
        Grid.SetColumn(side, 1);
        body.Children.Add(side);
        var footer = new Grid { Padding = new Thickness(24, 8, 24, 16), ColumnSpacing = ToolWindows.Spacing };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(status);
        Grid.SetColumn(addButton, 1);
        footer.Children.Add(addButton);
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(toolbar);
        Grid.SetRow(hint, 1);
        layout.Children.Add(hint);
        Grid.SetRow(body, 2);
        layout.Children.Add(body);
        Grid.SetRow(footer, 3);
        layout.Children.Add(footer);
        ToolWindows.Prepare(this, layout, "ESTI · SOR item reference", 980, 720, theme);

        version.ItemsSource = versions;
        version.SelectedItem = versions.Contains(initial) ? initial : versions.LastOrDefault();
        version.SelectionChanged += (_, _) => Load();
        search.TextChanged += (_, _) => Fill();
        tree.Expanding += (_, args) => Realise(args.Node);
        tree.SelectionChanged += (_, _) => ShowDetail();
        tree.DoubleTapped += async (_, args) =>
        {
            if (Selected() is not null) { args.Handled = true; await AddSelected(); }
        };
        tree.KeyDown += async (_, args) =>
        {
            if (args.Key == Windows.System.VirtualKey.Enter && Selected() is not null) { args.Handled = true; await AddSelected(); }
        };
        addButton.Click += async (_, _) => await AddSelected();
        Load();
    }

    /// <summary>Points the reference at another version, for example when a different estimate is opened.</summary>
    public void UseVersion(string value)
    {
        if (version.ItemsSource is IEnumerable<string> list && list.Contains(value) && (string?)version.SelectedItem != value)
            version.SelectedItem = value;
    }

    private string? Version => version.SelectedItem as string;

    private void Load()
    {
        if (Version is not { } current) return;
        try
        {
            chapters = rates.Chapters.ToDictionary(pair => pair.Key, pair => pair.Value);
            var rows = rates.Rows(current).Where(row => row.Category == "Works" && row.DisplayWorkItem && row.Code.Length > 0).ToArray();
            root = new Node("SOR");
            var byChapter = new Dictionary<string, Node>();
            foreach (var row in rows)
            {
                if (!byChapter.TryGetValue(row.Chapter, out var chapter))
                {
                    // Chapter names already start with their number, such as "1.0 EARTH WORK".
                    chapter = new Node(chapters.TryGetValue(row.Chapter, out var name) ? Reflow(name) : row.Chapter);
                    byChapter[row.Chapter] = chapter;
                    root.Children.Add(chapter);
                }
                var parent = chapter;
                foreach (var heading in row.Parents)
                {
                    var text = Reflow(heading);
                    var next = parent.Children.FirstOrDefault(node => node.Row is null && node.Text == text);
                    if (next is null)
                    {
                        next = new Node(Shorten(text, 150)) { Text = text };
                        parent.Children.Add(next);
                    }
                    parent = next;
                }
                parent.Children.Add(new Node(ItemLabel(row), row) { Text = Reflow(row.Description) });
            }
            root.Children.Sort((left, right) => ChapterOrder(left).CompareTo(ChapterOrder(right)));
            status.Text = $"{rows.Length:N0} work items in the {current} SOR.";
            Fill();
        }
        catch (IOException error)
        {
            status.Text = error.Message;
        }
    }

    private static int ChapterOrder(Node node) =>
        decimal.TryParse(node.Label.Split(' ')[0], NumberStyles.Number, CultureInfo.InvariantCulture, out var number) ? (int)number : int.MaxValue;

    /// <summary>Shows the chapter tree, or a flat list of matches while searching.</summary>
    private void Fill()
    {
        tree.RootNodes.Clear();
        if (root is null) return;
        var query = search.Text.Trim();
        if (query.Length == 0)
        {
            foreach (var chapter in root.Children) tree.RootNodes.Add(Lazy(chapter));
            ShowDetail();
            return;
        }
        var matches = Leaves(root).Where(node => node.Row!.Code.StartsWith(query, StringComparison.OrdinalIgnoreCase)
            || node.Row.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
            || node.Row.Parents.Any(text => text.Contains(query, StringComparison.OrdinalIgnoreCase))).Take(300).ToArray();
        foreach (var match in matches) tree.RootNodes.Add(new TreeViewNode { Content = match });
        status.Text = matches.Length switch
        {
            0 => $"No SOR work matches \"{query}\".",
            1 => "1 match.",
            300 => "300+ matches. Type more to narrow the list.",
            var count => $"{count:N0} matches."
        };
        ShowDetail();
    }

    private static IEnumerable<Node> Leaves(Node node) =>
        node.Row is not null ? [node] : node.Children.SelectMany(Leaves);

    private static TreeViewNode Lazy(Node node) => new() { Content = node, HasUnrealizedChildren = node.Children.Count > 0 };

    private static void Realise(TreeViewNode node)
    {
        if (!node.HasUnrealizedChildren || node.Content is not Node data) return;
        foreach (var child in data.Children) node.Children.Add(Lazy(child));
        node.HasUnrealizedChildren = false;
    }

    private Node? Selected() => tree.SelectedNode?.Content is Node { Row: not null } node ? node : null;

    private void ShowDetail()
    {
        detail.Children.Clear();
        var node = tree.SelectedNode?.Content as Node;
        addButton.IsEnabled = node?.Row is not null;
        if (node is null)
        {
            detail.Children.Add(ToolWindows.Body("Select an item to see its full specification."));
            return;
        }
        if (node.Row is not { } row)
        {
            detail.Children.Add(ToolWindows.Body(node.Text.Length > 0 ? node.Text : node.Label));
            return;
        }
        detail.Children.Add(ToolWindows.Heading(row.Code));
        detail.Children.Add(Field("Unit", Unit(row.Get("unit"))));
        detail.Children.Add(Field("Rate", Rate(row.Get("rate_inr")) is { Length: > 0 } rate ? $"₹ {rate} per {Unit(row.Get("unit"))}" : "No rate"));
        detail.Children.Add(Field("Chapter", chapters.TryGetValue(row.Chapter, out var name) ? Reflow(name) : row.Chapter));
        var specification = string.Join(Environment.NewLine + Environment.NewLine, row.Parents.Select(Reflow));
        if (specification.Length > 0) detail.Children.Add(Field("Specification", specification));
        detail.Children.Add(Field("Item", Reflow(row.Description)));
        detail.Children.Add(Field("Source", row.SourceReference));
    }

    /// <summary>Label and value in the shell's summary-row style: semibold body label over body text.</summary>
    private static StackPanel Field(string label, string value)
    {
        var heading = ToolWindows.Body(label);
        heading.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        var text = ToolWindows.Body(value);
        text.IsTextSelectionEnabled = true;
        return new StackPanel { Spacing = 2, Children = { heading, text } };
    }

    private async Task AddSelected()
    {
        if (Selected() is not { Row: { } row } || Version is not { } current) return;
        addButton.IsEnabled = false;
        try { status.Text = await add(row, current); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or InvalidDataException or IOException)
        {
            status.Text = error.Message;
        }
        finally { addButton.IsEnabled = Selected() is not null; }
    }

    private static string ItemLabel(RateCardRow row)
    {
        var rate = Rate(row.Get("rate_inr"));
        return $"{row.Code} · {Shorten(Reflow(row.Description), 110)} · {Unit(row.Get("unit"))}{(rate.Length > 0 ? $" · ₹ {rate}" : "")}";
    }

    private static string Rate(string value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var rate)
            ? rate.ToString("N2", CultureInfo.GetCultureInfo("en-IN")) : "";

    private static string Unit(string unit) => unit.Trim() switch { "m3" => "m³", "m2" => "m²", var other => other };

    private static string Shorten(string text, int length) => text.Length <= length ? text : text[..(length - 1)].TrimEnd() + "…";

    private static string Reflow(string text) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(text.Replace("\r", ""), @"(?<=[a-z])-\n(?=[a-z])", ""), @"\s*\n\s*", " ").Trim();
}
