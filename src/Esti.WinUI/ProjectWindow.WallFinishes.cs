using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record FinishSource(string Id, string Label);
    private sealed record FinishRow(WallFinish Finish, string Label);
    private sealed record FinishBasisChoice(FinishAreaBasis Value, string Label);

    private void ShowWallFinishes(MeasuredElement wall)
    {
        if (project is not { } owner || projectPath is not { } path || wall.Kind != MeasuredElementKind.MasonryWall) return;
        var page = Show("measured-elements", $"{wall.Name} · Wall finish surfaces", MeasuredElementBreadcrumbs());
        var profile = owner.Details.Profile;
        var current = wall.Finishes ?? [];
        var sources = (profile.Specifications ?? []).Where(item => MeasurementCalculator.Compatible(item.Unit, MeasurementTemplate.Find("area")))
            .Select(item => new FinishSource(item.SourceId, $"{item.Code} · {item.Specification}")).ToArray();
        var results = new Dictionary<WallFinish, WallFinishQuantity>();
        try
        {
            results = WallFinishQuantities.Calculate(wall, MeasuredElementQuantities.Calculate(wall, profile.BuildingSetup, profile.ElementSetup))
                .ToDictionary(item => item.Finish);
        }
        catch (Exception error) when (error is ArgumentException or ArithmeticException)
        {
            page.Children.Add(Label(error.Message));
        }
        var list = new ListView { Header = "Assigned finishes", DisplayMemberPath = nameof(FinishRow.Label), MaxHeight = 280,
            ItemsSource = current.Select(item =>
            {
                var specification = sources.FirstOrDefault(source => source.Id == item.SpecificationSourceId)?.Label
                    ?? "Saved specification unavailable";
                var quantity = results.TryGetValue(item, out var value)
                    ? $"Gross {value.Gross} · Deduction {value.Deductions} · Net {value.Net} m²" : "Quantity unavailable";
                return new FinishRow(item, $"Face {item.Face} · {item.Layer} · {specification} · {quantity} · {item.MeasurementSource}");
            }).ToArray() };
        page.Children.Add(list);
        if (!readOnly)
        {
            var face = new ComboBox { Header = "Wall face", ItemsSource = Enum.GetValues<WallFace>() };
            var layer = new ComboBox { Header = "Finish layer", ItemsSource = Enum.GetValues<FinishLayer>() };
            var basis = new ComboBox { Header = "Opening deduction basis", DisplayMemberPath = nameof(FinishBasisChoice.Label),
                ItemsSource = new[] { new FinishBasisChoice(FinishAreaBasis.GrossFace, "Measure the whole face"),
                    new FinishBasisChoice(FinishAreaBasis.DeductAllMeasuredOpenings, "Deduct all measured openings") } };
            var spec = new ComboBox { Header = "Area-based project specification", ItemsSource = sources, DisplayMemberPath = nameof(FinishSource.Label) };
            var finish = WorkspaceSection("Face and finish");
            var measurement = WorkspaceSection("Measurement basis and source");
            page.Children.Add(SectionLayout(finish, measurement));
            var faceFields = FormFields(finish);
            faceFields.Children.Add(face);
            faceFields.Children.Add(layer);
            finish.Children.Add(spec);
            measurement.Children.Add(basis);
            var reference = AddText(measurement, "Finish measurement source", "");
            var dirty = false;
            foreach (var field in new[] { face, layer, basis, spec }) field.SelectionChanged += (_, _) => dirty = true;
            reference.TextChanged += (_, _) => dirty = true;
            hasPendingEdit = () => dirty;
            SaveEditor = async () =>
            {
                if (face.SelectedItem is not WallFace side || layer.SelectedItem is not FinishLayer finishLayer ||
                    basis.SelectedItem is not FinishBasisChoice rule || spec.SelectedItem is not FinishSource specification)
                    throw new ArgumentException("Select a face, layer, deduction basis and area-based specification.");
                var previous = current.FirstOrDefault(item => item.Face == side && item.Layer == finishLayer);
                if (previous is not null)
                {
                    var confirm = new ContentDialog { Title = "Replace finish for this face and layer?", XamlRoot = ShellRoot.XamlRoot,
                        PrimaryButtonText = "Replace finish", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                    if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
                }
                Save(current.Where(item => item != previous).Append(
                    new WallFinish(side, finishLayer, rule.Value, specification.Id, reference.Text.Trim())).ToArray());
            };
            var remove = Action("Remove selected finish", async () =>
            {
                if (list.SelectedItem is not FinishRow row || !await CanLeave()) return;
                var confirm = new ContentDialog { Title = "Remove selected finish?", XamlRoot = ShellRoot.XamlRoot,
                    PrimaryButtonText = "Remove finish", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirm) == ContentDialogResult.Primary)
                    Save(current.Where(item => item != row.Finish).ToArray());
            });
            remove.IsEnabled = list.SelectedItem is FinishRow;
            list.SelectionChanged += (_, _) => remove.IsEnabled = list.SelectedItem is FinishRow;
            page.Children.Insert(page.Children.IndexOf(list) + 1, Actions(remove));
            SetFormActions(Action("Save finish", SaveEditor, true));
        }
        page.Children.Add(Action("Back to measured elements", async () =>
        {
            if (await CanLeave()) ShowMeasuredElements();
        }));

        void Save(IReadOnlyList<WallFinish> finishes)
        {
            var updated = wall with { Finishes = finishes };
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = profile with { MeasuredElements = profile.MeasuredElements!.Select(item =>
                    item.Id == wall.Id ? updated : item).ToArray() } } });
            ShowWallFinishes(updated);
            ReportStatus("Wall finishes saved.");
        }
    }
}
