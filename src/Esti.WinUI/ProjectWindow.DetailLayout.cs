using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private static TabView WorkspaceTabs(string name, params (string Header, UIElement Content)[] sections)
    {
        var tabs = new TabView { IsAddTabButtonVisible = false, CanDragTabs = false, CanReorderTabs = false,
            TabWidthMode = TabViewWidthMode.SizeToContent };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(tabs, name);
        foreach (var (header, content) in sections)
            tabs.TabItems.Add(new TabViewItem { Header = header, Content = content, IsClosable = false });
        tabs.SelectedIndex = 0;
        return tabs;
    }

    private StackPanel DetailCard(string heading, out Border card)
    {
        var body = new StackPanel { Spacing = 8, Children = { SectionHeading(heading), WorkspaceDivider() } };
        card = new Border { Child = body, Style = (Style)ShellRoot.Resources["DetailCardStyle"] };
        return body;
    }

    private static Border WorkspaceDivider() => new() { Style = (Style)CarbonDesktop.Resources["WorkspaceDivider"] };

    private static Grid CardLayout(params FrameworkElement[] cards)
    {
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12, Margin = new Thickness(0, 12, 0, 4) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        foreach (var card in cards)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.Children.Add(card);
        }

        void Arrange(int columns)
        {
            grid.ColumnDefinitions[1].Width = columns == 1 ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
            grid.ColumnSpacing = columns == 1 ? 0 : 12;
            for (var i = 0; i < cards.Length; i++)
            {
                Grid.SetRow(cards[i], i / columns);
                Grid.SetColumn(cards[i], i % columns);
            }
        }

        Arrange(1);
        var wide = false;
        grid.SizeChanged += (_, args) =>
        {
            var next = cards.Length > 1 && args.NewSize.Width >= 720;
            if (next == wide) return;
            wide = next;
            Arrange(wide ? 2 : 1);
        };
        return grid;
    }
}
