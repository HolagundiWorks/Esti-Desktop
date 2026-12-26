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
        "estimates" or "links" or "mapper" or "mapped-use" or "estimate-edit" or "draft" or "assembly" or "measurement-edit" or "price" or "rate-analysis" => "estimates",
        "agreement" or "site" or "billing" or "bill" or "received-bill" or "tenders" or "bid" or "transmittals" or "transmittal-edit" or "schedule" or "task-edit" or "work-calendar" or "material-needs" or "additional-work" or "additional-work-edit" => "agreement",
        _ => null
    };

    private string? EstimateTab => tabEstimate is null ? null :
        activeSection is "price" or "rate-analysis" ? "price" : "draft";

    // The open estimate keeps tabs on the page; every other destination is in the side panel.
    private void SyncProjectTabs(bool? enabled = null)
    {
        RefreshMenus();
        if (enabled is { } show) projectTabsEnabled = show;
        var section = HasWorkbook && projectTabsEnabled && ProjectTab(activeSection) == "estimates" ? EstimateTab : null;
        syncingProjectTabs = true;
        try
        {
            EstimateTabs.Visibility = section is null ? Visibility.Collapsed : Visibility.Visible;
            if (section is not null && (EstimateTabs.SelectedItem as TabViewItem)?.Tag as string != section)
                EstimateTabs.SelectedItem = EstimateTabs.TabItems.OfType<TabViewItem>().First(item => (string)item.Tag == section);
        }
        finally { syncingProjectTabs = false; }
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
}
