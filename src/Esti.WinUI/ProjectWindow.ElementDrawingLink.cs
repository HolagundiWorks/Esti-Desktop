using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record CalibratedLength(DrawingEvidence Evidence, decimal Length, string Label);

    private void ShowElementDrawingLink(MeasuredElement element)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var page = Show("measured-elements", "Link saved drawing length", MeasuredElementBreadcrumbs());
        var files = workbook.ListDrawings(path);
        var latest = files.GroupBy(item => item.Number).Select(group => group.MaxBy(item => item.Revision)!)
            .ToDictionary(item => item.Id, StringComparer.Ordinal);
        var choices = new List<CalibratedLength>();
        foreach (var estimate in workbook.ListEstimates(path, owner.Id))
        {
            foreach (var row in workbook.ReadDraft(path, owner.Id, estimate.Id).Items.SelectMany(item => item.Rows))
            {
                if (row.Deduct || row.Evidence is not { Mode: "Length", Unit: "m" } evidence ||
                    !latest.TryGetValue(evidence.DrawingId, out var drawing) || drawing.Hash != evidence.Hash) continue;
                try
                {
                    var value = evidence.Quantity();
                    if (value > 0) choices.Add(new(evidence, value,
                        $"{drawing.Number} r{drawing.Revision} · {row.Description} · {value} m"));
                }
                catch (Exception error) when (error is ArgumentException or ArithmeticException) { }
            }
        }
        page.Children.Add(Label("Choose an existing calibrated length from the current drawing revision."));
        var picker = new ComboBox { Header = "Saved drawing length", ItemsSource = choices, DisplayMemberPath = nameof(CalibratedLength.Label) };
        page.Children.Add(picker);
        page.Children.Add(Actions(Action("Link length to element", () =>
        {
            if (picker.SelectedItem is not CalibratedLength selected)
                throw new ArgumentException("Choose a saved drawing length.");
            var profile = owner.Details.Profile;
            var linked = element with { Length = selected.Length, LengthEvidence = selected.Evidence };
            _ = MeasuredElementQuantities.Calculate(linked, profile.BuildingSetup, profile.ElementSetup);
            Save(linked);
            ReportStatus("Drawing length linked.");
            return Task.CompletedTask;
        }, true), Action("Back to measured elements", () => { ShowMeasuredElements(); return Task.CompletedTask; })));
        if (element.LengthEvidence is not null)
            page.Children.Add(Action("Clear link and keep length", async () =>
            {
                var confirm = new ContentDialog { Title = "Clear drawing link and retain the measured length?", XamlRoot = ShellRoot.XamlRoot,
                    PrimaryButtonText = "Clear link", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
                Save(element with { LengthEvidence = null });
                ReportStatus("Drawing link cleared. The saved length is retained.");
            }));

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
