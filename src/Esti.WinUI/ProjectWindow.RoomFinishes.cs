using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record RoomLocation(string Building, string Level, string Label);
    private sealed record RoomFinishRow(RoomFinish Item, string Label);
    private sealed record RoomLayerRow(RoomFinishLayer Layer, string Label);

    private void ShowRoomFinishes()
    {
        if (project is not { } owner) return;
        var profile = owner.Details.Profile;
        var page = Show("room-finishes", "Room finish schedule", ProjectBreadcrumbs());
        if (profile.ElementSetup?.Families.Any(family => family.FamilyId == "finishes" && family.Enabled) != true &&
            profile.RoomFinishes is not { Count: > 0 })
        {
            page.Children.Add(Label("Enable Finishes under Element families to start a room finish schedule."));
            return;
        }
        var list = new ListView { Header = "Floor and ceiling finishes", DisplayMemberPath = nameof(RoomFinishRow.Label), MaxHeight = 330,
            ItemsSource = (profile.RoomFinishes ?? []).Select(item => new RoomFinishRow(item,
                $"{item.Room} · {item.Surface} · Gross {item.GrossArea:N2} · Excluded {item.ExcludedArea:N2} · Net {item.NetArea:N2} m²" +
                (item.Layers is { Count: > 0 } added ? $" · also {string.Join(", ", added.Select(layer => layer.Name))}" : ""))).ToArray() };
        AsTable(list, Column<RoomFinishRow>("Room", 3, item => item.Item.Room), Column<RoomFinishRow>("Surface", 2, item => item.Item.Surface.ToString()), Column<RoomFinishRow>("Gross (m²)", 1, item => $"{item.Item.GrossArea:N2}", true), Column<RoomFinishRow>("Excluded (m²)", 1, item => $"{item.Item.ExcludedArea:N2}", true), Column<RoomFinishRow>("Net (m²)", 1, item => $"{item.Item.NetArea:N2}", true), Column<RoomFinishRow>("Added layers", 3, item => string.Join(", ", item.Item.Layers?.Select(layer => layer.Name) ?? [])));
        page.Children.Add(list);
        if (!readOnly)
        {
            page.Children.Add(Actions(Action("Add room finish", () => { EditRoomFinish(null); return Task.CompletedTask; }),
                Action("Edit", () =>
                {
                    if (list.SelectedItem is RoomFinishRow row) EditRoomFinish(row.Item);
                    return Task.CompletedTask;
                })));
        }
        page.Children.Add(Action("Back", () => { ShowElements(); return Task.CompletedTask; }));
    }

    private void EditRoomFinish(RoomFinish? current)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var profile = owner.Details.Profile;
        var page = Show("room-finishes", current is null ? "Add room finish" : "Edit room finish",
            [.. ProjectBreadcrumbs(), new("Room finishes", ShowRoomFinishes)]);
        var locations = (profile.BuildingSetup?.Buildings ?? []).SelectMany(building =>
            building.Levels.Select(level => new RoomLocation(building.Id, level.Id, $"{building.Name} · {level.Name}"))).ToArray();
        var specifications = (profile.Specifications ?? []).Where(item =>
            MeasurementCalculator.Compatible(item.Unit, MeasurementTemplate.Find("area"))).Select(item =>
            new FinishSource(item.SourceId, $"{item.Code} · {item.Specification}")).ToArray();
        var location = new ComboBox { Header = "Room location", ItemsSource = locations, DisplayMemberPath = nameof(RoomLocation.Label),
            SelectedItem = locations.FirstOrDefault(item => item.Building == current?.BuildingId && item.Level == current.LevelId) };
        var surface = new ComboBox { Header = "Room surface", ItemsSource = Enum.GetValues<RoomFinishSurface>(), SelectedItem = current?.Surface };
        var specification = new ComboBox { Header = "Area-based specification", ItemsSource = specifications,
            DisplayMemberPath = nameof(FinishSource.Label), SelectedItem = specifications.FirstOrDefault(item => item.Id == current?.SpecificationSourceId) };
        var details = WorkspaceSection("Room and specification");
        var measures = WorkspaceSection("Measured area");
        page.Children.Add(SectionLayout(details, measures));
        details.Children.Add(location);
        details.Children.Add(surface);
        details.Children.Add(specification);
        var room = AddText(details, "Room name", current?.Room ?? "");
        var areas = FormFields(measures);
        var gross = AddText(areas, "Gross measured area (m²)", current?.GrossArea.ToString(CultureInfo.CurrentCulture) ?? "");
        var excluded = AddText(areas, "Measured exclusions (m²)", current?.ExcludedArea.ToString(CultureInfo.CurrentCulture) ?? "0");
        var source = AddText(measures, "Room measurement source", current?.Source ?? "");
        var layering = WorkspaceSection("Further layers over the same area");
        page.Children.Add(layering);
        var layers = (current?.Layers ?? []).ToList();
        var layerList = new ListView { Header = "Added layers", DisplayMemberPath = nameof(RoomLayerRow.Label), MaxHeight = 160 };
        AsTable(layerList, Column<RoomLayerRow>("Layer", 1, row => row.Label));
        var layerFields = FormFields(layering);
        var layerName = AddText(layerFields, "Layer name", "");
        var layerSpec = new ComboBox { Header = "Layer specification", ItemsSource = specifications, DisplayMemberPath = nameof(FinishSource.Label), MinWidth = 260 };
        layerFields.Children.Add(layerSpec);
        layering.Children.Add(layerList);
        var dirty = false;
        void ShowLayers() => layerList.ItemsSource = layers.Select(layer => new RoomLayerRow(layer,
            $"{layer.Name} · {specifications.FirstOrDefault(item => item.Id == layer.SpecificationSourceId)?.Label ?? "Saved specification unavailable"}")).ToArray();
        ShowLayers();
        layering.Children.Add(Actions(
            Action("Add layer", () =>
            {
                if (string.IsNullOrWhiteSpace(layerName.Text) || layerSpec.SelectedItem is not FinishSource chosen)
                    throw new ArgumentException("Enter a layer name and choose its specification.");
                if (layers.Any(layer => layer.Name.Equals(layerName.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("This room finish already has a layer with that name.");
                if (layers.Count >= RoomFinish.MaximumLayers)
                    throw new ArgumentException($"A room finish may have up to {RoomFinish.MaximumLayers} further layers.");
                layers.Add(new(Guid.NewGuid().ToString("N"), layerName.Text.Trim(), chosen.Id));
                layerName.Text = "";
                dirty = true;
                ShowLayers();
                return Task.CompletedTask;
            }),
            Action("Remove", () =>
            {
                if (layerList.SelectedItem is not RoomLayerRow row) throw new ArgumentException("Select a layer to remove.");
                layers.Remove(row.Layer);
                dirty = true;
                ShowLayers();
                return Task.CompletedTask;
            })));
        foreach (var field in new[] { room, gross, excluded, source }) field.TextChanged += (_, _) => dirty = true;
        foreach (var picker in new[] { location, surface, specification }) picker.SelectionChanged += (_, _) => dirty = true;
        hasPendingEdit = () => dirty;
        SaveEditor = () =>
        {
            if (location.SelectedItem is not RoomLocation place || surface.SelectedItem is not RoomFinishSurface kind ||
                specification.SelectedItem is not FinishSource spec)
                throw new ArgumentException("Select a location, surface and area-based specification.");
            var finish = new RoomFinish(current?.Id ?? Guid.NewGuid().ToString("N"), room.Text.Trim(), place.Building,
                place.Level, kind, Number(gross), Number(excluded), spec.Id, source.Text.Trim())
                { Layers = layers.Count == 0 ? null : layers.ToArray() };
            if (!string.IsNullOrWhiteSpace(layerName.Text)) throw new ArgumentException("Choose Add layer to keep the typed layer, or clear its name.");
            var updated = (profile.RoomFinishes ?? []).Where(item => item.Id != finish.Id).Append(finish).ToArray();
            project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with { RoomFinishes = updated } } });
            ShowRoomFinishes();
            ReportStatus("Room finish saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Back", async () =>
        {
            if (await CanLeave()) ShowRoomFinishes();
        }), Action("Save room finish", SaveEditor, true));

        static decimal Number(TextBox field) => decimal.TryParse(field.Text.Trim(), NumberStyles.AllowDecimalPoint,
            CultureInfo.CurrentCulture, out var value) ? value : throw new ArgumentException($"Enter an area for {field.Header}.");
    }
}
