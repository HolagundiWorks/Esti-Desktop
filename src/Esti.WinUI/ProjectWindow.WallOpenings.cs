using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record OpeningRow(WallOpening Opening)
    {
        public string Label => $"{Opening.Mark} · {Opening.RoughWidthMetres} × {Opening.RoughHeightMetres} m · " +
            $"Offset {Opening.OffsetMetres} m · Sill {Opening.SillMetres} m · {Opening.MeasurementSource}";
    }
    private sealed record OpeningTypeChoice(WallOpeningType? Type, string Label);

    private void ShowWallOpenings(MeasuredElement wall)
    {
        if (project is not { } owner || projectPath is not { } path || wall.Kind != MeasuredElementKind.MasonryWall) return;
        var page = Show("measured-elements", $"{wall.Name} · Wall opening schedule", MeasuredElementBreadcrumbs());
        var items = wall.WallOpenings ?? [];
        page.Children.Add(Label(wall.WallOpenings is null
            ? $"Current aggregate opening area: {wall.OpeningArea} m². Adding positioned openings replaces that area."
            : "Positions are measured from the wall start and base level."));
        try
        {
            var result = MeasuredElementQuantities.Calculate(wall, owner.Details.Profile.BuildingSetup, owner.Details.Profile.ElementSetup);
            page.Children.Add(Label($"Opening deduction: {result.Deductions} m³ · Net wall: {result.Net} m³"));
        }
        catch (Exception error) when (error is ArgumentException or ArithmeticException)
        {
            page.Children.Add(Label(error.Message));
        }
        var list = new ListView { Header = "Positioned openings", DisplayMemberPath = nameof(OpeningRow.Label),
            ItemsSource = items.Select(item => new OpeningRow(item)).ToArray(), MaxHeight = 300 };
        AsTable(list, Column<OpeningRow>("Mark", 1, item => item.Opening.Mark), Column<OpeningRow>("Width (m)", 1, item => $"{item.Opening.RoughWidthMetres}", true), Column<OpeningRow>("Height (m)", 1, item => $"{item.Opening.RoughHeightMetres}", true), Column<OpeningRow>("Offset (m)", 1, item => $"{item.Opening.OffsetMetres}", true), Column<OpeningRow>("Sill (m)", 1, item => $"{item.Opening.SillMetres}", true), Column<OpeningRow>("Source", 2, item => $"{item.Opening.MeasurementSource}"));
        page.Children.Add(list);
        if (!readOnly)
        {
            var edit = Action("Edit", () =>
            {
                if (list.SelectedItem is OpeningRow row) EditWallOpening(wall, row.Opening);
                return Task.CompletedTask;
            });
            var remove = Action("Remove", async () =>
            {
                if (list.SelectedItem is not OpeningRow row) return;
                var confirmation = new ContentDialog { Title = "Remove opening?", XamlRoot = ShellRoot.XamlRoot,
                    PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirmation) != ContentDialogResult.Primary) return;
                var updated = wall with { WallOpenings = items.Where(item => item.Id != row.Opening.Id).ToArray() };
                SaveWallOpenings(owner, path, updated);
                ShowWallOpenings(updated);
                ReportStatus("Opening removed.");
            });
            edit.IsEnabled = remove.IsEnabled = false;
            list.SelectionChanged += (_, _) => edit.IsEnabled = remove.IsEnabled = list.SelectedItem is OpeningRow;
            page.Children.Add(Actions(Action("Add wall opening", () => { EditWallOpening(wall, null); return Task.CompletedTask; }),
                edit, remove));
            if (wall.WallOpenings is { Count: 0 })
                page.Children.Add(Action("Use aggregate opening area", () =>
                {
                    SaveWallOpenings(owner, path, wall with { WallOpenings = null });
                    ShowMeasuredElements();
                    ReportStatus("Aggregate opening area is available in the wall editor.");
                    return Task.CompletedTask;
                }));
        }
        page.Children.Add(Action("Back", () => { ShowMeasuredElements(); return Task.CompletedTask; }));
    }

    private void EditWallOpening(MeasuredElement wall, WallOpening? existing)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var page = Show("measured-elements", existing is null ? "Add wall opening" : "Edit wall opening", MeasuredElementBreadcrumbs());
        page.Children.Add(Label("Enter the rough opening dimensions in metres. Use the same wall start reference for each opening."));
        var identity = WorkspaceSection("Opening details");
        var geometry = WorkspaceSection("Position and dimensions");
        page.Children.Add(SectionLayout(identity, geometry));
        var dimensions = FormFields(geometry);
        var mark = AddText(identity, "Opening mark", existing?.Mark ?? "");
        var savedTypes = owner.Details.Profile.WallOpeningTypes ?? [];
        var choices = savedTypes.Select(item => new OpeningTypeChoice(item, item.Name))
            .Prepend(new OpeningTypeChoice(null, "Manual rough dimensions")).ToArray();
        var typePicker = new ComboBox { Header = "Opening type", ItemsSource = choices,
            DisplayMemberPath = nameof(OpeningTypeChoice.Label),
            SelectedItem = choices.FirstOrDefault(item => item.Type?.Id == existing?.TypeId) ?? choices[0] };
        identity.Children.Add(typePicker);
        var offset = AddText(dimensions, "Offset from wall start (m)", Format(existing?.OffsetMetres));
        var sill = AddText(dimensions, "Sill above wall base (m)", Format(existing?.SillMetres));
        var width = AddText(dimensions, "Rough width (m)", Format(existing?.RoughWidthMetres));
        var height = AddText(dimensions, "Rough height (m)", Format(existing?.RoughHeightMetres));
        var source = AddText(identity, "Opening measurement source", existing?.MeasurementSource ?? "");
        var newType = AddText(geometry, "Save dimensions as opening type (optional name)", "");
        var dirty = false;
        void ApplyType()
        {
            var choice = (typePicker.SelectedItem as OpeningTypeChoice)?.Type;
            width.IsReadOnly = height.IsReadOnly = choice is not null;
            newType.IsEnabled = choice is null;
            if (choice is null) return;
            width.Text = Format(choice.RoughWidthMetres);
            height.Text = Format(choice.RoughHeightMetres);
        }
        ApplyType();
        typePicker.SelectionChanged += (_, _) => { dirty = true; ApplyType(); };
        foreach (var field in new[] { mark, offset, sill, width, height, source, newType })
            field.TextChanged += (_, _) => dirty = true;
        hasPendingEdit = () => dirty;
        SaveEditor = async () =>
        {
            var type = (typePicker.SelectedItem as OpeningTypeChoice)?.Type;
            var roughWidth = Number(width);
            var roughHeight = Number(height);
            IReadOnlyList<WallOpeningType>? updatedTypes = null;
            if (type is null && !string.IsNullOrWhiteSpace(newType.Text))
            {
                var name = newType.Text.Trim();
                if (savedTypes.Any(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Choose a unique opening type name.");
                type = new WallOpeningType(Guid.NewGuid().ToString("N"), name, roughWidth, roughHeight).Validated();
                updatedTypes = savedTypes.Append(type).ToArray();
            }
            var opening = new WallOpening(existing?.Id ?? Guid.NewGuid().ToString("N"), mark.Text.Trim(), Number(offset),
                Number(sill), roughWidth, roughHeight, source.Text.Trim()) { TypeId = type?.Id };
            var previous = wall.WallOpenings ?? [];
            var items = existing is null ? previous.Append(opening).ToArray()
                : previous.Select(item => item.Id == opening.Id ? opening : item).ToArray();
            var updated = wall with { OpeningArea = 0, WallOpenings = items };
            _ = MeasuredElementQuantities.Calculate(updated, owner.Details.Profile.BuildingSetup, owner.Details.Profile.ElementSetup);
            if (wall.OpeningArea > 0)
            {
                var confirm = new ContentDialog { Title = "Replace the aggregate opening area?", XamlRoot = ShellRoot.XamlRoot,
                    Content = $"The schedule will replace the saved aggregate deduction of {wall.OpeningArea} m².",
                    PrimaryButtonText = "Replace area", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
            }
            SaveWallOpenings(owner, path, updated, updatedTypes);
            ShowWallOpenings(updated);
            ReportStatus("Wall opening saved.");
        };
        SetFormActions(Action("Back", async () =>
        {
            if (await CanLeave()) ShowWallOpenings(wall);
        }), Action("Save wall opening", SaveEditor, true));

        static string Format(decimal? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";
        static decimal Number(TextBox field) => decimal.TryParse(field.Text.Trim(),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var value)
            ? value : throw new ArgumentException($"Enter a decimal value for {field.Header}.");
    }

    private void SaveWallOpenings(Project owner, string path, MeasuredElement updated, IReadOnlyList<WallOpeningType>? types = null)
    {
        var profile = owner.Details.Profile;
        project = workbook.Save(path, owner with { Details = owner.Details with
            { Profile = profile with { WallOpeningTypes = types ?? profile.WallOpeningTypes, MeasuredElements = profile.MeasuredElements!.Select(item =>
                item.Id == updated.Id ? updated : item).ToArray() } } });
    }
}
