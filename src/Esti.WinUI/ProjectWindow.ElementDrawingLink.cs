using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    /// <summary>
    /// ESTI no longer imports PDF or DXF drawings. New drawing quantities arrive from the Esti CAD Kit CSV. This page only shows
    /// and clears a drawing link that an earlier version saved, so a retained length or count is never stuck behind it.
    /// </summary>
    private void ShowElementDrawingLink(MeasuredElement element)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var page = Show("measured-elements", "Saved drawing link", MeasuredElementBreadcrumbs());
        page.Children.Add(Label(element.LengthEvidence is null && element.CountEvidence is null
            ? "This element has no drawing link. Take new drawing quantities from the Esti CAD Kit and import its CSV from Estimates."
            : "An earlier version linked this element to a saved PDF or DXF measurement. ESTI no longer creates these links. " +
              "Clearing one keeps the saved length or count and removes the drawing evidence."));
        if (element.CountEvidence is not null)
            page.Children.Add(Action("Clear count link and keep count", () =>
            {
                Save(element with { CountEvidence = null });
                ReportStatus("Drawing count link cleared. The saved count is retained.");
                return Task.CompletedTask;
            }));
        if (element.LengthEvidence is not null)
            page.Children.Add(Action("Clear link and keep length", async () =>
            {
                var confirm = new ContentDialog { Title = "Clear drawing link and retain the measured length?", XamlRoot = ShellRoot.XamlRoot,
                    PrimaryButtonText = "Clear link", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
                Save(element with { LengthEvidence = null });
                ReportStatus("Drawing link cleared. The saved length is retained.");
            }));
        page.Children.Add(Action("Back to measured elements", () => { ShowMeasuredElements(); return Task.CompletedTask; }));

        void Save(MeasuredElement updated)
        {
            var profile = owner.Details.Profile;
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = profile with { MeasuredElements = profile.MeasuredElements!.Select(item =>
                    item.Id == updated.Id ? updated : item).ToArray() } } });
            ShowMeasuredElements();
        }
    }
}
