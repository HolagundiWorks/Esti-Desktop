using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private bool syncingSidebar;
    private bool syncingProjectTabs;
    private bool projectTabsEnabled = true;
    private Estimate? tabEstimate;
    private BreadcrumbStep[] MeasuredElementBreadcrumbs() =>
        [.. ProjectBreadcrumbs(), new("Measured elements", ShowMeasuredElements)];

    private static string? ProjectTab(string? section) => section switch
    {
        "dashboard" => "dashboard",
        "details" => "details", "project-zoning" => "project-zoning",
        "levels" or "elements" or "specifications" or "level-specifications" or "measured-elements" or "room-finishes" => "levels",
        "estimates" or "estimate-edit" or "draft" or "assembly" or "measurement-edit" or "price" or "rate-analysis" => "estimates",
        "agreement" or "billing" or "bill" => "agreement",
        _ => null
    };

    private string? EstimateTab => tabEstimate is null ? null :
        activeSection is "price" or "rate-analysis" ? "price" : "draft";

    private void SetSidebarSelection(string section)
    {
        syncingSidebar = true;
        try { Sidebar.SelectedItem = SidebarItem(section); }
        finally { syncingSidebar = false; }
    }

    private void SyncProjectTabs(bool? enabled = null)
    {
        RefreshMenus();
        if (enabled is { } show) projectTabsEnabled = show;
        var parent = HasWorkbook && projectTabsEnabled ? ProjectTab(activeSection) : null;
        syncingProjectTabs = true;
        try
        {
            Select(ProjectTabs, parent);
            Select(DesignTabs, parent == "levels" ? activeSection == "specifications" ? "elements" : activeSection : null);
            Select(ContractTabs, parent == "agreement" ? activeSection == "bill" ? "billing" : activeSection : null);
            Select(EstimateTabs, parent == "estimates" ? EstimateTab : null);
            Select(OfficeTabs, activeSection is "Company settings" or "Clients" or "Contractors" ? activeSection : null);
            var reference = activeSection switch
            {
                "zoning" => "zoning", "materials" => "materials", "branded-works" => "branded-works", "library" => "library", "is-standards" => "is-standards",
                "rates" or "rate-card-unavailable" => "rates", _ => null
            };
            Select(ReferenceTabs, reference);
            Select(RateTabs, activeSection == "rates" ? $"rates:{rateCategory}" : null);
        }
        finally { syncingProjectTabs = false; }

        static void Select(TabView tabs, string? section)
        {
            tabs.Visibility = section is null ? Visibility.Collapsed : Visibility.Visible;
            if (section is not null && (tabs.SelectedItem as TabViewItem)?.Tag as string != section)
                tabs.SelectedItem = tabs.TabItems.OfType<TabViewItem>().First(item => (string)item.Tag == section);
        }
    }

    private async void SelectEstimateTab(object sender, SelectionChangedEventArgs args)
    {
        if (syncingProjectTabs || tabEstimate is not { } estimate ||
            EstimateTabs.SelectedItem is not TabViewItem { Tag: string section } || section == EstimateTab) return;
        if (busy) { SyncProjectTabs(); return; }
        await Run(async () =>
        {
            if (!await CanLeave()) { SyncProjectTabs(); return; }
            if (section == "estimates") ShowEstimates(estimate.Id);
            else if (section == "draft") ShowDraft(estimate);
            else ShowPrice(estimate);
        });
    }

    private async void SelectTopTab(object sender, SelectionChangedEventArgs args)
    {
        if (syncingProjectTabs || sender is not TabView tabs || tabs.SelectedItem is not TabViewItem { Tag: string section }) return;
        if (busy) { SyncProjectTabs(); return; }
        await NavigateToSection(section);
    }

    private async void SelectProjectTab(object sender, SelectionChangedEventArgs args)
    {
        if (syncingProjectTabs || !HasWorkbook || sender is not TabView tabs ||
            tabs.SelectedItem is not TabViewItem { Tag: string section }) return;
        if (tabs == ProjectTabs && section == ProjectTab(activeSection)) return;
        if (tabs == DesignTabs && activeSection == "specifications" && section == "elements") return;
        if (tabs == ContractTabs && activeSection == "bill" && section == "billing") return;
        if (busy) { SyncProjectTabs(); return; }
        await NavigateToSection(section);
    }
}
