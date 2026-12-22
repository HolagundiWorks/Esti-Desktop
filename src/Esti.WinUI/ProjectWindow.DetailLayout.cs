using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private static ScrollViewer WorkspacePage(string heading, out StackPanel page)
    {
        var title = new TextBlock
        {
            Text = heading,
            Style = (Style)CarbonDesktop.Resources["WorkspaceHeading"]
        };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        var header = new StackPanel
        {
            Spacing = WorkspaceSpacing.Related,
            Margin = new Thickness(0, 0, 0, WorkspaceSpacing.Related),
            Children = { title, WorkspaceDivider() }
        };
        page = new StackPanel
        {
            Spacing = WorkspaceSpacing.Padding,
            Padding = new Thickness(WorkspaceSpacing.Padding),
            Children = { header }
        };
        return new ScrollViewer { Content = page };
    }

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
        var body = WorkspaceSection(heading);
        // The bordered card supplies the surface and padding here.
        body.Style = null;
        card = new Border { Child = body, Padding = new Thickness(WorkspaceSpacing.Padding),
            Style = (Style)ShellRoot.Resources["DetailCardStyle"] };
        return body;
    }

    private static StackPanel WorkspaceSection(string heading) =>
        new()
        {
            Spacing = WorkspaceSpacing.Related, Tag = CardTag, Style = (Style)CarbonDesktop.Resources["WorkspaceTile"],
            Children = { SectionHeading(heading), WorkspaceDivider() }
        };

    private static Border WorkspaceDivider() => new() { Style = (Style)CarbonDesktop.Resources["WorkspaceDivider"] };

    private static WorkspaceGrid FormFields(Panel section, WorkspaceComposition composition = WorkspaceComposition.Paired)
    {
        var grid = new WorkspaceGrid(composition, WorkspaceSpacing.Gutter);
        section.Children.Add(grid);
        return grid;
    }

    private static WorkspaceGrid SectionLayout(params FrameworkElement[] sections) =>
        Compose(sections.Length == 1 ? WorkspaceComposition.FullWidth : WorkspaceComposition.Paired, sections);

    private static WorkspaceGrid Compose(WorkspaceComposition composition, params FrameworkElement[] content)
    {
        var grid = new WorkspaceGrid(composition)
            { Margin = new Thickness(0, WorkspaceSpacing.Section, 0, WorkspaceSpacing.Micro) };
        foreach (var item in content) grid.Children.Add(item);
        return grid;
    }
}
