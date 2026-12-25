using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// Every page is laid out the same way, so buttons have three places only: page actions in the top bar beside the
/// heading, form actions in the bottom bar, and actions on particular content inside its card (dialogs keep their own).
/// </summary>
public sealed partial class ProjectWindow
{
    private const string CardTag = "card";
    private const double NarrowTitle = 160;

    private static StackPanel Card() => new()
    {
        Spacing = WorkspaceSpacing.Related, Tag = CardTag, Style = (Style)CarbonDesktop.Resources["WorkspaceTile"]
    };

    /// <summary>Runs once a page has been built: groups loose content into cards and moves page actions to the top bar.</summary>
    private void LayoutPage(StackPanel page)
    {
        if (page.Children.Count < 2 || page.Children[0] is not StackPanel header) return;
        var content = page.Children.Skip(1).ToList();
        while (page.Children.Count > 1) page.Children.RemoveAt(1);
        var top = new List<Button>();
        var segment = new List<UIElement>();

        foreach (var element in content)
        {
            if (element is Button or ActionRow)
            {
                var buttons = element is ActionRow row ? row.Children.OfType<Button>().ToList() : [(Button)element];
                // A way out beside a primary is a form, so it belongs in the bottom bar.
                if (FormCommandBand.Visibility != Visibility.Visible && buttons.Count > 1 && buttons.Any(IsCancel))
                {
                    (element as ActionRow)?.Children.Clear();
                    SetFormActions([.. buttons]);
                }
                else if (segment.Any(item => item is not TextBlock) && !buttons.All(IsBack)) segment.Add(element);
                else
                {
                    (element as ActionRow)?.Children.Clear();
                    top.AddRange(buttons);
                }
            }
            // Cards, column layouts, expanders and tabs already group their own content.
            else if (element is Panel { Tag: CardTag } or WorkspaceGrid or Expander or TabView)
            {
                Flush();
                page.Children.Add(element);
            }
            else
            {
                if (element is TextBlock heading && heading.Style == (Style)CarbonDesktop.Resources["WorkspaceSectionHeading"]) Flush();
                segment.Add(element);
            }
        }
        Flush();
        AddTopBar(header, top);

        void Flush()
        {
            if (segment.Count == 0) return;
            // Plain sentences describe the page; anything with a control or a heading is a card. The measurement book
            // keeps the full width it needs.
            var card = activeSection != "draft" && (segment.Any(item => item is not TextBlock) || segment.Count > 1) ? Card() : null;
            if (card is not null) page.Children.Add(card);
            foreach (var item in segment) (card ?? page).Children.Add(item);
            segment.Clear();
        }

        static bool IsCancel(Button button) => Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button) == "Cancel"
            || button.Content as string == "Cancel";
        static bool IsBack(Button button) => (Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button)
            is { Length: > 0 } name ? name : button.Content as string ?? "").StartsWith("Back", StringComparison.Ordinal);
    }

    /// <summary>
    /// Puts page actions beside the heading with the primary at the far right. Carbon groups at most three, so further
    /// actions go into a "More actions" menu.
    /// </summary>
    private void AddTopBar(StackPanel header, List<Button> buttons)
    {
        if (buttons.Count == 0 || header.Children[0] is not TextBlock title) return;
        var ordered = CarbonButtons.Ordered(buttons, primaryLast: true).ToList();
        var bar = new ActionRow { HorizontalAlignment = HorizontalAlignment.Right };
        if (ordered.Count > 3)
        {
            // The last two stay in view (the primary is last); the rest keep their handlers inside the menu.
            var menu = new StackPanel { Spacing = WorkspaceSpacing.Micro };
            foreach (var button in ordered.Take(ordered.Count - 2))
            {
                CarbonButtons.Ghost(button);
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                menu.Children.Add(button);
            }
            var flyout = new Flyout { Content = menu };
            foreach (var button in menu.Children.OfType<Button>()) button.Click += (_, _) => flyout.Hide();
            var more = new DropDownButton { Content = "More actions", Flyout = flyout };
            carbonDesktop.StyleButton(more);
            CarbonButtons.Apply(more, CarbonButtons.Kind.Ghost);
            bar.Children.Add(more);
            ordered = ordered.Skip(ordered.Count - 2).ToList();
        }
        foreach (var button in ordered) bar.Children.Add(button);
        header.Children.RemoveAt(0);
        var line = new Grid
        {
            ColumnSpacing = WorkspaceSpacing.Padding,
            RowDefinitions = { new() { Height = GridLength.Auto }, new() { Height = GridLength.Auto } },
            ColumnDefinitions = { new() { Width = new GridLength(1, GridUnitType.Star) }, new() { Width = GridLength.Auto } }
        };
        title.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(bar, 1);
        line.Children.Add(title);
        line.Children.Add(bar);
        header.Children.Insert(0, line);

        // A narrow page keeps the title readable and puts the actions under it.
        var natural = 0d;
        line.SizeChanged += (_, args) =>
        {
            if (Grid.GetRow(bar) == 0) natural = bar.DesiredSize.Width;
            var below = args.NewSize.Width < natural + NarrowTitle;
            if (below == (Grid.GetRow(bar) == 1)) return;
            Grid.SetRow(bar, below ? 1 : 0);
            Grid.SetColumn(bar, below ? 0 : 1);
            Grid.SetColumnSpan(bar, below ? 2 : 1);
            line.RowSpacing = below ? WorkspaceSpacing.Related : 0;
        };
    }
}
