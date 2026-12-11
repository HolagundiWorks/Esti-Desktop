using System.Globalization;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>A read-only reference for SOR work items, organised by chapter and specification.</summary>
internal sealed class SorReferenceWindow : Window
{
    private readonly RateCard rates;
    private readonly ComboBox version = new() { Header = "SOR rate version" };
    private readonly TextBox search = new() { Header = "Find by code or text", PlaceholderText = "e.g. 8.1 or plaster" };
    private readonly TreeView tree = new() { SelectionMode = TreeViewSelectionMode.Single };
    private readonly StackPanel detail = new() { Spacing = WorkspaceSpacing.Gutter };
    private readonly TextBlock status = ToolWindows.Caption("");
    private Node? root;
    private int workCount;
    private Dictionary<string, string> chapters = [];

    private sealed class Node(string label, RateCardRow? row = null)
    {
        public string Label { get; } = label;
        public RateCardRow? Row { get; } = row;
        public string Text { get; init; } = "";
        public List<Node> Children { get; } = [];
        public override string ToString() => Label;
    }

    public SorReferenceWindow(RateCard rates, IReadOnlyList<string> versions, string initial, ElementTheme theme)
    {
        this.rates = rates;
        ToolWindows.StyleControl(version);
        ToolWindows.StyleControl(search);
        ToolWindows.StyleControl(tree);
        AutomationProperties.SetName(tree, "SOR items by chapter");

        var toolbar = new Grid { ColumnSpacing = WorkspaceSpacing.Related };
        toolbar.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        toolbar.ColumnDefinitions.Add(new());
        toolbar.Children.Add(version);
        Grid.SetColumn(search, 1);
        toolbar.Children.Add(search);

        var list = new Grid { RowSpacing = WorkspaceSpacing.Related };
        list.RowDefinitions.Add(new() { Height = GridLength.Auto });
        list.RowDefinitions.Add(new());
        list.Children.Add(ToolWindows.Heading("Works"));
        Grid.SetRow(tree, 1);
        list.Children.Add(tree);

        var body = new Grid { ColumnSpacing = WorkspaceSpacing.Gutter };
        body.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
        body.Children.Add(list);
        var side = new ScrollViewer { Content = detail, Padding = new Thickness(0, 0, WorkspaceSpacing.Related, 0) };
        Grid.SetColumn(side, 1);
        body.Children.Add(side);

        var layout = new Grid { Padding = ToolWindows.PagePadding, RowSpacing = WorkspaceSpacing.Gutter };
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new());
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var divider = ToolWindows.Divider();
        Grid.SetRow(divider, 1);
        layout.Children.Add(divider);
        layout.Children.Add(toolbar);
        Grid.SetRow(body, 2);
        layout.Children.Add(body);
        Grid.SetRow(status, 3);
        layout.Children.Add(status);
        ToolWindows.Prepare(this, layout, "ESTI · SOR item reference", 760, 540, theme);

        version.ItemsSource = versions;
        version.SelectedItem = versions.Contains(initial) ? initial : versions.LastOrDefault();
        version.SelectionChanged += (_, _) => Load();
        search.TextChanged += (_, _) => Fill();
        tree.Expanding += (_, args) => Realise(args.Node);
        tree.SelectionChanged += (_, _) => ShowDetail();
        Load();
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
            workCount = rows.Length;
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
            status.Text = $"{workCount:N0} work items in the {Version} SOR.";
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

    private void ShowDetail()
    {
        detail.Children.Clear();
        var node = tree.SelectedNode?.Content as Node;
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
        var unit = Unit(row.Get("unit"));
        var rate = Rate(row.Get("rate_inr"));
        var metadata = new Grid { ColumnSpacing = WorkspaceSpacing.Gutter };
        metadata.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        metadata.ColumnDefinitions.Add(new());
        metadata.Children.Add(Field("Unit", unit, numeric: true));
        var rateField = Field("Rate", rate.Length > 0 ? $"₹ {rate}" : "No rate", numeric: true);
        Grid.SetColumn(rateField, 1);
        metadata.Children.Add(rateField);
        detail.Children.Add(metadata);
        detail.Children.Add(ToolWindows.Divider());
        detail.Children.Add(Field("Chapter", chapters.TryGetValue(row.Chapter, out var name) ? Reflow(name) : row.Chapter));
        var specification = string.Join(Environment.NewLine + Environment.NewLine, row.Parents.Select(Reflow));
        if (specification.Length > 0) detail.Children.Add(Field("Specification", specification));
        detail.Children.Add(Field("Item", Reflow(row.Description)));
        detail.Children.Add(Field("Source", row.SourceReference));
    }

    /// <summary>Label and value in the shell's summary-row style: semibold body label over body text.</summary>
    private static StackPanel Field(string label, string value, bool numeric = false)
    {
        var heading = ToolWindows.Caption(label);
        heading.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        var text = ToolWindows.Body(value);
        text.IsTextSelectionEnabled = true;
        if (numeric) text.FontFamily = ToolWindows.NumericFont;
        return new StackPanel { Spacing = WorkspaceSpacing.Fine, Children = { heading, text } };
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
