using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record QuantityRow(MeasuredElement Element, string Label);
    private sealed record TypeChoice(MeasuredElementType? Type, string Label);
    private string? measuredFamilyId;

    private void ShowMeasuredElements()
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var profile = owner.Details.Profile;
        var page = Show("measured-elements", "Measured elements", ProjectBreadcrumbs());
        page.Children.Add(Label("Geometric quantities from saved measurements"));
        var elements = profile.MeasuredElements ?? [];
        var catalogue = ElementCatalogueReader.Read(Path.Combine(AppContext.BaseDirectory, "Catalogues", "esti-elements-v1.json"));
        var enabled = (profile.ElementSetup?.Families ?? []).Where(family => family.Enabled).Select(family => family.FamilyId)
            .Concat(elements.Select(element => element.FamilyId)).ToHashSet(StringComparer.Ordinal);
        var families = catalogue.Families.Where(family => enabled.Contains(family.Id)).ToArray();
        var familyPicker = new ComboBox { Header = "Element family", ItemsSource = families,
            DisplayMemberPath = nameof(ElementFamily.Name),
            SelectedItem = families.FirstOrDefault(family => family.Id == measuredFamilyId) ?? families.FirstOrDefault() };
        page.Children.Add(familyPicker);
        var list = new ListView { Header = "Element quantities", DisplayMemberPath = nameof(QuantityRow.Label), MaxHeight = 280,
            SelectionMode = ListViewSelectionMode.Single };
        var addButtons = new List<(Button Button, string Family)>();
        void RefreshFamily()
        {
            var familyId = (familyPicker.SelectedItem as ElementFamily)?.Id;
            measuredFamilyId = familyId;
            list.ItemsSource = elements.Where(element => element.FamilyId == familyId)
                .Select(element => new QuantityRow(element, Describe(element))).ToArray();
            foreach (var (button, family) in addButtons)
                button.Visibility = family == familyId ? Visibility.Visible : Visibility.Collapsed;
        }
        page.Children.Add(list);
        var details = Label("");
        page.Children.Add(details);
        var reinforcement = Action("Reinforcement schedule", () =>
        {
            if (list.SelectedItem is QuantityRow row && ReinforcementTakeoff.Supports(row.Element.Kind))
                ShowReinforcement(row.Element);
            return Task.CompletedTask;
        });
        reinforcement.IsEnabled = false;
        page.Children.Add(reinforcement);
        list.SelectionChanged += (_, _) => reinforcement.IsEnabled = list.SelectedItem is QuantityRow selected
            && ReinforcementTakeoff.Supports(selected.Element.Kind);
        var openings = Action("Wall opening schedule", () =>
        {
            if (list.SelectedItem is QuantityRow row && row.Element.Kind == MeasuredElementKind.MasonryWall)
                ShowWallOpenings(row.Element);
            return Task.CompletedTask;
        });
        openings.IsEnabled = false;
        page.Children.Add(openings);
        list.SelectionChanged += (_, _) => openings.IsEnabled = list.SelectedItem is QuantityRow selected
            && selected.Element.Kind == MeasuredElementKind.MasonryWall;
        var finishes = Action("Wall finish surfaces", () =>
        {
            if (list.SelectedItem is QuantityRow row && row.Element.Kind == MeasuredElementKind.MasonryWall)
                ShowWallFinishes(row.Element);
            return Task.CompletedTask;
        });
        finishes.IsEnabled = false;
        page.Children.Add(finishes);
        list.SelectionChanged += (_, _) => finishes.IsEnabled = list.SelectedItem is QuantityRow selected
            && selected.Element.Kind == MeasuredElementKind.MasonryWall;
        list.SelectionChanged += (_, _) => details.Text = list.SelectedItem is QuantityRow row ? Describe(row.Element, true) : "";
        if (!readOnly)
        {
            page.Children.Add(Actions(Add("Add rectangular footing", MeasuredElementKind.RectangularFooting, "foundations"),
                Add("Add masonry wall", MeasuredElementKind.MasonryWall, "masonry"),
                Add("Add rectangular column", MeasuredElementKind.RectangularColumn, "rcc-vertical"),
                Add("Add rectangular beam", MeasuredElementKind.RectangularBeam, "rcc-horizontal"),
                Add("Add RCC slab", MeasuredElementKind.RectangularSlab, "slabs")));
            page.Children.Add(Actions(Add("Add stair waist", MeasuredElementKind.StairWaist, "stairs"),
                Add("Add fabricated member", MeasuredElementKind.FabricatedMember, "fabrication"),
                Add("Add glazing panel", MeasuredElementKind.GlazingPanel, "commercial-envelope"),
                Add("Add ACP panel", MeasuredElementKind.AcpPanel, "commercial-envelope")));
            page.Children.Add(Actions(Add("Add stair landing", MeasuredElementKind.StairLanding, "stairs"),
                Add("Add stair treads", MeasuredElementKind.StairTreads, "stairs"),
                Add("Add stair risers", MeasuredElementKind.StairRisers, "stairs")));
            page.Children.Add(Actions(
                Action("Edit selected element", () =>
                {
                    if (list.SelectedItem is QuantityRow row) EditMeasuredElement(row.Element.Kind, row.Element);
                    return Task.CompletedTask;
                }),
                Action("Link saved drawing length", () =>
                {
                    if (list.SelectedItem is QuantityRow row) ShowElementDrawingLink(row.Element);
                    return Task.CompletedTask;
                }),
                Action("Element specification", () =>
                {
                    if (list.SelectedItem is QuantityRow row) ShowElementSpecification(row.Element);
                    return Task.CompletedTask;
                }),
                Action("Remove selected element", async () =>
                {
                    if (list.SelectedItem is not QuantityRow row) return;
                    var confirmation = new ContentDialog { Title = "Remove measured element?", XamlRoot = ShellRoot.XamlRoot,
                        PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                    if (await confirmation.ShowAsync() != ContentDialogResult.Primary) return;
                    project = workbook.Save(path, owner with { Details = owner.Details with
                        { Profile = profile with { MeasuredElements = elements.Where(item => item.Id != row.Element.Id).ToArray() } } });
                    ShowMeasuredElements();
                    ReportStatus("Measured element removed.");
                })));
        }
        page.Children.Add(Action("Back to element families", () => { ShowElements(); return Task.CompletedTask; }));
        familyPicker.SelectionChanged += (_, _) => RefreshFamily();
        RefreshFamily();

        Button Add(string label, MeasuredElementKind kind, string family)
        {
            var button = Action(label, () => { EditMeasuredElement(kind, null); return Task.CompletedTask; });
            button.IsEnabled = Enabled(family) && profile.BuildingSetup?.Buildings.Any(building => building.Levels.Count > 0) == true;
            addButtons.Add((button, family));
            return button;
        }

        bool Enabled(string family) => profile.ElementSetup?.Families.Any(item => item.FamilyId == family && item.Enabled) == true;

        string Describe(MeasuredElement element, bool trace = false)
        {
            if (!Enabled(element.FamilyId)) return $"{element.Name} · Not applicable";
            try
            {
                var value = MeasuredElementQuantities.Calculate(element, profile.BuildingSetup, profile.ElementSetup, profile.MeasuredElementTypes);
                if (!trace) return $"{element.Name} · Net {value.Net} {value.Unit}";
                var source = value.Specification?.SourceId is { } id
                    ? profile.Specifications?.FirstOrDefault(item => item.SourceId == id)?.Code ?? "Saved specification unavailable"
                    : "Unassigned";
                var type = profile.MeasuredElementTypes?.FirstOrDefault(item => item.Id == element.TypeId)?.Name ?? "Manual dimensions";
                return $"Gross {value.Gross} · Deductions {value.Deductions} · Net {value.Net} {value.Unit}\n" +
                    $"{value.Formula} · Formula v{value.FormulaVersion}\n" +
                    $"{string.Join(" · ", value.Steps.Select(step => $"{step.Name}: {step.Value} {step.Unit}"))}\n" +
                    $"Specification: {source} · {value.Specification?.Scope}\n" +
                    $"Element type: {type}\nMeasurement source: {value.MeasurementSource}\nActivity: {value.ActivityId}";
            }
            catch (Exception error) when (error is ArgumentException or ArithmeticException)
            {
                return $"{element.Name} · {error.Message}";
            }
        }
    }

    private void EditMeasuredElement(MeasuredElementKind kind, MeasuredElement? existing)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var profile = owner.Details.Profile;
        var choices = profile.BuildingSetup?.Buildings.Where(building => building.Levels.Count > 0).ToArray() ?? [];
        if (choices.Length == 0) { ReportStatus("Save a building with levels before editing measurements."); return; }
        var wall = kind == MeasuredElementKind.MasonryWall;
        var footing = kind == MeasuredElementKind.RectangularFooting;
        var slab = kind == MeasuredElementKind.RectangularSlab;
        var fabricated = kind == MeasuredElementKind.FabricatedMember;
        var panel = kind is MeasuredElementKind.GlazingPanel or MeasuredElementKind.AcpPanel
            or MeasuredElementKind.StairTreads or MeasuredElementKind.StairRisers;
        var title = kind switch
        {
            MeasuredElementKind.MasonryWall => "Masonry wall",
            MeasuredElementKind.RectangularColumn => "Rectangular column",
            MeasuredElementKind.RectangularBeam => "Rectangular beam",
            MeasuredElementKind.RectangularSlab => "Rectangular RCC slab",
            MeasuredElementKind.StairWaist => "Stair waist slab",
            MeasuredElementKind.StairLanding => "Stair landing concrete",
            MeasuredElementKind.StairTreads => "Stair tread finish",
            MeasuredElementKind.StairRisers => "Stair riser finish",
            MeasuredElementKind.FabricatedMember => "Fabricated member",
            MeasuredElementKind.GlazingPanel => "Glazing panel",
            MeasuredElementKind.AcpPanel => "ACP panel",
            _ => "Rectangular footing"
        };
        var page = Show("measured-elements", title, MeasuredElementBreadcrumbs());
        var name = AddText(page, "Element name", existing?.Name ?? "");
        var types = profile.MeasuredElementTypes ?? [];
        var available = types.Where(type => type.Kind == kind).OrderBy(type => type.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(type => new TypeChoice(type, type.Name))
            .Prepend(new TypeChoice(null, "Manual dimensions")).ToArray();
        var typePicker = new ComboBox { Header = $"{title} type", ItemsSource = available, DisplayMemberPath = nameof(TypeChoice.Label),
            SelectedItem = available.FirstOrDefault(choice => choice.Type?.Id == existing?.TypeId) ?? available[0] };
        if (!fabricated) page.Children.Add(typePicker);
        var building = new ComboBox { Header = "Building", ItemsSource = choices, DisplayMemberPath = nameof(BuildingLevels.Name),
            SelectedItem = choices.FirstOrDefault(choice => choice.Id == existing?.BuildingId) ?? choices[0] };
        var bottom = new ComboBox { Header = footing ? "Footing base level" : "Base level", DisplayMemberPath = nameof(BuildingLevel.Name) };
        var top = wall ? new ComboBox { Header = "Top level", DisplayMemberPath = nameof(BuildingLevel.Name) } : null;
        page.Children.Add(building);
        page.Children.Add(bottom);
        if (top is not null) page.Children.Add(top);
        void SetLevels(string? lower, string? upper)
        {
            var levels = ((BuildingLevels)building.SelectedItem).Levels;
            bottom.ItemsSource = levels;
            bottom.SelectedItem = levels.FirstOrDefault(level => level.Id == lower);
            if (top is null) return;
            top.ItemsSource = levels;
            top.SelectedItem = levels.FirstOrDefault(level => level.Id == upper);
        }
        SetLevels(existing?.BaseLevelId, existing?.TopLevelId);
        var length = AddText(page, kind == MeasuredElementKind.StairWaist ? "Inclined waist length (m)"
            : slab ? "Clear plan length (m)" : wall || footing || panel ? "Length (m)" : "Approved clear length (m)", Text(existing?.Length));
        if (existing?.LengthEvidence is not null) page.Children.Add(Label("Length follows its saved drawing link."));
        var breadth = fabricated ? null : AddText(page, wall ? "Wall thickness (m)" : slab ? "Plan breadth (m)" : footing || panel ? "Breadth (m)" : "Section breadth (m)", Text(existing?.BreadthOrThickness));
        var thickness = wall || panel || fabricated ? null : AddText(page, footing ? "Footing thickness (m)" : slab ? "Slab thickness (m)" : "Section depth (m)", Text(existing?.FootingThickness));
        var mass = fabricated ? AddText(page, "Approved unit mass (kg/m)", Text(existing?.ApprovedUnitMass)) : null;
        var count = wall ? null : AddText(page, footing ? "Identical footings" : "Identical members",
            existing?.Count.ToString(CultureInfo.CurrentCulture) ?? "1");
        var openings = wall && existing?.WallOpenings is null
            ? AddText(page, "Verified total opening area (m²)", Text(existing?.OpeningArea)) : null;
        var source = AddText(page, "Measurement source or drawing reference", existing?.MeasurementSource ?? "");
        var newType = fabricated ? null : AddText(page, "Save dimensions as new type (optional name)", "");
        if (openings is not null) page.Children.Add(Label("Enter zero for a solid wall or the total non-overlapping opening area for this wall."));
        else if (wall) page.Children.Add(Label("Opening deductions use the saved wall opening schedule."));
        else if (!footing && !panel && !fabricated) page.Children.Add(Label("Use the approved clear member length so shared concrete is counted once."));
        var dirty = false;
        void ApplyType()
        {
            var type = (typePicker.SelectedItem as TypeChoice)?.Type;
            length.IsReadOnly = existing?.LengthEvidence is not null || footing && type is not null;
            if (breadth is not null) breadth.IsReadOnly = type is not null;
            if (thickness is not null) thickness.IsReadOnly = type is not null;
            if (newType is not null) newType.IsEnabled = type is null;
            if (type is null) return;
            if (footing) length.Text = Text(type.FootingLength);
            if (breadth is not null) breadth.Text = Text(type.Breadth);
            if (thickness is not null) thickness.Text = Text(type.Depth);
        }
        ApplyType();
        typePicker.SelectionChanged += (_, _) => { dirty = true; ApplyType(); };
        building.SelectionChanged += (_, _) => { dirty = true; SetLevels(null, null); };
        bottom.SelectionChanged += (_, _) => dirty = true;
        if (top is not null) top.SelectionChanged += (_, _) => dirty = true;
        foreach (var field in new[] { name, length, breadth, thickness, count, openings, source, newType, mass })
            if (field is not null) field.TextChanged += (_, _) => dirty = true;
        hasPendingEdit = () => dirty;
        SaveEditor = () =>
        {
            if (bottom.SelectedItem is not BuildingLevel baseLevel) throw new ArgumentException("Choose a base level.");
            var number = 1;
            if (count is not null && !int.TryParse(count.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out number))
                throw new ArgumentException("Enter a whole number of footings.");
            var type = (typePicker.SelectedItem as TypeChoice)?.Type;
            var item = new MeasuredElement(existing?.Id ?? Guid.NewGuid().ToString("N"), name.Text.Trim(), kind,
                ((BuildingLevels)building.SelectedItem).Id, baseLevel.Id, (top?.SelectedItem as BuildingLevel)?.Id,
                Number(length), breadth is null ? 0 : Number(breadth), thickness is null ? null : Number(thickness), number,
                openings is null ? 0 : Number(openings), source.Text.Trim())
                { TypeId = type?.Id, Reinforcement = existing?.Reinforcement, WallOpenings = existing?.WallOpenings,
                    Finishes = existing?.Finishes, ApprovedUnitMass = mass is null ? null : Number(mass),
                    SteelAllowance = existing?.SteelAllowance, LengthEvidence = existing?.LengthEvidence,
                    SpecificationOverride = existing?.SpecificationOverride };
            _ = MeasuredElementQuantities.Calculate(item, profile.BuildingSetup, profile.ElementSetup);
            var savedTypes = types;
            if (type is null && newType is not null && !string.IsNullOrWhiteSpace(newType.Text))
            {
                var typeName = newType.Text.Trim();
                if (types.Any(candidate => candidate.Kind == kind && candidate.Name.Equals(typeName, StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Choose a unique name for this element type.");
                type = new MeasuredElementType(Guid.NewGuid().ToString("N"), typeName, kind, item.BreadthOrThickness,
                    item.FootingThickness, footing ? item.Length : null).Validated();
                savedTypes = types.Append(type).ToArray();
                item = item with { TypeId = type.Id };
            }
            var saved = (profile.MeasuredElements ?? []).Where(element => element.Id != item.Id).Append(item).ToArray();
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = profile with { MeasuredElements = saved, MeasuredElementTypes = savedTypes.Count == 0 ? null : savedTypes } } });
            ShowMeasuredElements();
            ReportStatus("Measured element saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Actions(Action("Save measured element", SaveEditor, true), Action("Back to measured elements", async () =>
        {
            if (await CanLeave()) ShowMeasuredElements();
        })));

        static string Text(decimal? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";
        static decimal Number(TextBox field) =>
            decimal.TryParse(field.Text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.CurrentCulture, out var value) ? value : throw new ArgumentException($"Enter a decimal value for {field.Header}.");
    }
}
