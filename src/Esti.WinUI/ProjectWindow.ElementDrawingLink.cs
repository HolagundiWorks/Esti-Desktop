using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record CadChoice(CadRowEvidence Evidence, string Label);

    /// <summary>
    /// Links an element's length or count to a row of an Esti CAD Kit takeoff CSV, and shows or clears a PDF or DXF link that an
    /// earlier version saved, so a retained length or count is never stuck behind it.
    /// </summary>
    private void ShowElementDrawingLink(MeasuredElement element)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var page = Show("measured-elements", "Drawing links", MeasuredElementBreadcrumbs());
        AddCadLink(page, element, Save);
        if (element.LengthEvidence is not null || element.CountEvidence is not null)
            page.Children.Add(Label("An earlier version linked this element to a saved PDF or DXF measurement. ARTO no longer creates these links. " +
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
        page.Children.Add(Action("Back", () => { ShowMeasuredElements(); return Task.CompletedTask; }));

        void Save(MeasuredElement updated)
        {
            _ = MeasuredElementQuantities.Calculate(updated, owner.Details.Profile.BuildingSetup, owner.Details.Profile.ElementSetup,
                owner.Details.Profile.MeasuredElementTypes);
            var profile = owner.Details.Profile;
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = profile with { MeasuredElements = profile.MeasuredElements!.Select(item =>
                    item.Id == updated.Id ? updated : item).ToArray() } } });
            ShowMeasuredElements();
        }
    }
    private void AddCadLink(StackPanel page, MeasuredElement element, Action<MeasuredElement> save)
    {
        var lengths = new ComboBox { Header = "CAD length (m)", DisplayMemberPath = nameof(CadChoice.Label), MinWidth = 360, IsEnabled = false };
        var counts = new ComboBox { Header = "CAD count (nr)", DisplayMemberPath = nameof(CadChoice.Label), MinWidth = 360, IsEnabled = false,
            Visibility = element.Kind == MeasuredElementKind.MasonryWall ? Visibility.Collapsed : Visibility.Visible };
        var areas = new ComboBox { Header = "CAD area (m²) per member", DisplayMemberPath = nameof(CadChoice.Label), MinWidth = 360, IsEnabled = false,
            Visibility = MeasuredElement.SupportsAreaPlane(element.Kind) ? Visibility.Visible : Visibility.Collapsed };
        var source = Label(element.CadLength is null && element.CadCount is null && element.CadArea is null ? "No ARTO CAD Kit row is linked."
            : string.Join(" ", new[] { element.CadLength, element.CadArea, element.CadCount }.OfType<CadRowEvidence>().Select(row => row.Describe())));
        page.Children.Add(SectionHeading("ARTO CAD Kit"));
        page.Children.Add(source);
        page.Children.Add(Actions(Action("Choose CAD takeoff CSV…", async () =>
        {
            var file = await PickOpen(".csv");
            if (file is null) return;
            var batch = await Working("Reading the takeoff…", () => CadTakeoffCsv.Read(file));
            string Label(CadTakeoffRow row, CadRowEvidence? linked)
            {
                var note = linked is not null && linked.Key == Evidence(batch, row, CadRowEvidence.LengthUnit).Key &&
                    !linked.GeometryHash.Equals(row.GeometryHash, StringComparison.OrdinalIgnoreCase) ? " · geometry changed since linked" : "";
                return $"{row.Mark} · {row.Floor} · {row.Work} · {row.Quantity} {row.Unit}{note}";
            }
            lengths.ItemsSource = batch.Rows.Where(row => row.Unit == CadRowEvidence.LengthUnit)
                .Select(row => new CadChoice(Evidence(batch, row, CadRowEvidence.LengthUnit), Label(row, element.CadLength))).ToArray();
            counts.ItemsSource = batch.Rows.Where(row => row.Unit == CadRowEvidence.CountUnit)
                .Select(row => new CadChoice(Evidence(batch, row, CadRowEvidence.CountUnit), Label(row, element.CadCount))).ToArray();
            areas.ItemsSource = batch.Rows.Where(row => row.Unit == CadRowEvidence.AreaUnit)
                .Select(row => new CadChoice(Evidence(batch, row, CadRowEvidence.AreaUnit), Label(row, element.CadArea))).ToArray();
            areas.IsEnabled = ((object[])areas.ItemsSource).Length > 0;
            lengths.IsEnabled = ((object[])lengths.ItemsSource).Length > 0;
            counts.IsEnabled = ((object[])counts.ItemsSource).Length > 0;
            ReportStatus($"{batch.Rows.Count} CAD rows read. Choose the row for this element.");
        })));
        page.Children.Add(lengths);
        page.Children.Add(Actions(Action("Link CAD length to element", () =>
        {
            if (lengths.SelectedItem is not CadChoice choice) throw new ArgumentException("Choose a CAD length row.");
            save(element with { Length = choice.Evidence.Quantity, CadLength = choice.Evidence, LengthEvidence = null });
            ReportStatus("CAD length linked.");
            return Task.CompletedTask;
        }, true)));
        if (areas.Visibility == Visibility.Visible)
        {
            page.Children.Add(areas);
            page.Children.Add(Actions(Action("Link CAD area to element", () =>
            {
                if (areas.SelectedItem is not CadChoice choice) throw new ArgumentException("Choose a CAD area row.");
                save(element with { CadArea = choice.Evidence });
                ReportStatus("CAD area linked. The area of each member comes from the CAD row; length and breadth are not used.");
                return Task.CompletedTask;
            })));
        }
        if (counts.Visibility == Visibility.Visible)
        {
            page.Children.Add(counts);
            page.Children.Add(Actions(Action("Link CAD count to element", () =>
            {
                if (counts.SelectedItem is not CadChoice choice) throw new ArgumentException("Choose a CAD count row.");
                save(element with { Count = (int)choice.Evidence.Quantity, CadCount = choice.Evidence, CountEvidence = null });
                ReportStatus("CAD count linked.");
                return Task.CompletedTask;
            })));
        }
        if (element.CadLength is not null)
            page.Children.Add(Action("Clear CAD length link", () =>
            {
                save(element with { CadLength = null });
                ReportStatus("CAD length link cleared. The saved length is retained.");
                return Task.CompletedTask;
            }));
        if (element.CadArea is not null)
            page.Children.Add(Action("Clear CAD area link", () =>
            {
                save(element with { CadArea = null });
                ReportStatus("CAD area link cleared. Length and breadth apply again.");
                return Task.CompletedTask;
            }));
        if (element.CadCount is not null)
            page.Children.Add(Action("Clear CAD count link", () =>
            {
                save(element with { CadCount = null });
                ReportStatus("CAD count link cleared. The saved count is retained.");
                return Task.CompletedTask;
            }));
    }

    private static CadRowEvidence Evidence(CadTakeoffBatch batch, CadTakeoffRow row, string unit) =>
        new(batch.DrawingId.ToString("D"), row.Mark, unit, row.Quantity, row.GeometryHash.ToLowerInvariant(),
            batch.ContentHash, row.Source);
}
