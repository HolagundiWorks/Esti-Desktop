using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record CalibratedLength(DrawingEvidence Evidence, decimal Length, string Label);
    private sealed record CalibratedCount(DrawingEvidence Evidence, int Count, string Label);

    private void ShowElementDrawingLink(MeasuredElement element)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var page = Show("measured-elements", "Link saved drawing length or count", MeasuredElementBreadcrumbs());
        var files = workbook.ListDrawings(path);
        var latest = files.GroupBy(item => item.Number).Select(group => group.MaxBy(item => item.Revision)!)
            .ToDictionary(item => item.Id, StringComparer.Ordinal);
        var choices = new List<CalibratedLength>();
        var counts = new List<CalibratedCount>();
        foreach (var estimate in workbook.ListEstimates(path, owner.Id))
        {
            foreach (var row in workbook.ReadDraft(path, owner.Id, estimate.Id).Items.SelectMany(item => item.Rows))
            {
                if (row.Deduct || row.Evidence is not { } evidence || evidence.Mode is not ("Length" or "Count") ||
                    !latest.TryGetValue(evidence.DrawingId, out var drawing) || drawing.Hash != evidence.Hash) continue;
                try
                {
                    var value = evidence.Quantity();
                    if (evidence is { Mode: "Length", Unit: "m" } && value > 0) choices.Add(new(evidence, value,
                        $"{drawing.Number} r{drawing.Revision} · {row.Description} · {value} m"));
                    else if (evidence is { Mode: "Count", Unit: "each" } && value is > 0 and <= int.MaxValue && value == decimal.Truncate(value))
                        counts.Add(new(evidence, (int)value, $"{drawing.Number} r{drawing.Revision} · {row.Description} · {value} each"));
                }
                catch (Exception error) when (error is ArgumentException or ArithmeticException) { }
            }
        }
        page.Children.Add(Label("Choose an existing calibrated length from the current drawing revision."));
        var picker = new ComboBox { Header = "Saved drawing length", ItemsSource = choices, DisplayMemberPath = nameof(CalibratedLength.Label) };
        page.Children.Add(picker);
        var countPicker = new ComboBox { Header = "Saved drawing count", ItemsSource = counts, DisplayMemberPath = nameof(CalibratedCount.Label),
            IsEnabled = element.Kind != MeasuredElementKind.MasonryWall };
        page.Children.Add(Label(element.Kind == MeasuredElementKind.MasonryWall
            ? "A masonry wall has no count. Counts link to footings, columns, beams and other repeated members."
            : "Or choose a calibrated count from the current drawing revision. It sets how many identical members this element covers."));
        page.Children.Add(countPicker);
        page.Children.Add(Actions(Action("Link count to element", () =>
        {
            if (countPicker.SelectedItem is not CalibratedCount selected)
                throw new ArgumentException("Choose a saved drawing count.");
            var profile = owner.Details.Profile;
            var linked = element with { Count = selected.Count, CountEvidence = selected.Evidence };
            _ = MeasuredElementQuantities.Calculate(linked, profile.BuildingSetup, profile.ElementSetup, profile.MeasuredElementTypes);
            Save(linked);
            ReportStatus("Drawing count linked.");
            return Task.CompletedTask;
        })));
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
