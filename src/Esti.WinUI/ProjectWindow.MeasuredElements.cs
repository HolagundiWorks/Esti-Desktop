using System.Globalization;
using Esti.Domain;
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
        if (!readOnly && profile.ElementSetup is not null)
            page.Children.Add(Action("Enter measurements in table", () =>
            {
                ShowMeasurementTable();
                return Task.CompletedTask;
            }));
        if (!readOnly && profile.BuildingSetup is not null)
            page.Children.Add(Actions(Action("Import worksheet CSV", ImportElementWorksheet), Action("Save blank worksheet", SaveWorksheetTemplate)));
        if (!readOnly && ElementEstimateDraft.HasMeasuredScope(profile))
            page.Children.Add(Action("New building-item estimate", () => { EditEstimate(null); return Task.CompletedTask; }, true));
        var elements = profile.MeasuredElements ?? [];
        var catalogue = ReadElementCatalogue(profile.ElementSetup);
        var enabled = (profile.ElementSetup?.Families ?? []).Where(family => family.Enabled).Select(family => family.FamilyId)
            .Concat(elements.Select(element => element.FamilyId)).ToHashSet(StringComparer.Ordinal);
        var families = catalogue.Families.Where(family => enabled.Contains(family.Id)).ToArray();
        var familyPicker = new ComboBox { Header = "Element family", MinWidth = 220, ItemsSource = families,
            DisplayMemberPath = nameof(ElementFamily.Name),
            SelectedItem = families.FirstOrDefault(family => family.Id == measuredFamilyId) ?? families.FirstOrDefault() };
        page.Children.Add(familyPicker);
        var readiness = Label("");
        page.Children.Add(readiness);
        if (!readOnly && profile.ElementSetup is not null)
            page.Children.Add(Action("Select specifications", () =>
            {
                ShowSpecificationTable();
                return Task.CompletedTask;
            }));
        var list = new ListView { DisplayMemberPath = nameof(QuantityRow.Label), MaxHeight = 280,
            SelectionMode = ListViewSelectionMode.Single };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(list, "Element quantities");
        var register = WorkspaceSection("Element quantities");
        var empty = Label("No saved measurements for this family.");
        var addButtons = new List<(Button Button, string Family)>();
        void RefreshFamily()
        {
            var familyId = (familyPicker.SelectedItem as ElementFamily)?.Id;
            measuredFamilyId = familyId;
            var rows = elements.Where(element => element.FamilyId == familyId)
                .Select(element => new QuantityRow(element, Describe(element))).ToArray();
            list.ItemsSource = rows;
            empty.Visibility = rows.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var (button, family) in addButtons)
                button.Visibility = family == familyId ? Visibility.Visible : Visibility.Collapsed;
            readiness.Text = familyId is null ? "Select and save a BIM item in Scope of work." :
                MeasurementReadiness(profile, familyId);
            readiness.Visibility = readiness.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        var details = Label("Select an element to see its measurements and actions.");
        var reinforcement = Action("Reinforcement schedule", () =>
        {
            if (list.SelectedItem is QuantityRow row && ReinforcementTakeoff.Supports(row.Element.Kind))
                ShowReinforcement(row.Element);
            return Task.CompletedTask;
        });
        reinforcement.IsEnabled = false;
        list.SelectionChanged += (_, _) => reinforcement.IsEnabled = list.SelectedItem is QuantityRow selected
            && ReinforcementTakeoff.Supports(selected.Element.Kind);
        var openings = Action("Wall opening schedule", () =>
        {
            if (list.SelectedItem is QuantityRow row && row.Element.Kind == MeasuredElementKind.MasonryWall)
                ShowWallOpenings(row.Element);
            return Task.CompletedTask;
        });
        openings.IsEnabled = false;
        list.SelectionChanged += (_, _) => openings.IsEnabled = list.SelectedItem is QuantityRow selected
            && selected.Element.Kind == MeasuredElementKind.MasonryWall;
        var finishes = Action("Wall finish surfaces", () =>
        {
            if (list.SelectedItem is QuantityRow row && row.Element.Kind == MeasuredElementKind.MasonryWall)
                ShowWallFinishes(row.Element);
            return Task.CompletedTask;
        });
        finishes.IsEnabled = false;
        list.SelectionChanged += (_, _) => finishes.IsEnabled = list.SelectedItem is QuantityRow selected
            && selected.Element.Kind == MeasuredElementKind.MasonryWall;
        list.SelectionChanged += (_, _) => details.Text = list.SelectedItem is QuantityRow row
            ? Describe(row.Element, true) : "Select an element to see its measurements and actions.";
        if (!readOnly)
        {
            var create = Actions(Add("Add rectangular footing", MeasuredElementKind.RectangularFooting, "foundations"),
                Add("Add earthwork excavation", MeasuredElementKind.EarthworkExcavation, "earthworks"),
                Add("Add foundation excavation", MeasuredElementKind.FoundationExcavation, "foundations"),
                Add("Add foundation blinding", MeasuredElementKind.FoundationBlinding, "foundations"),
                Add("Add foundation formwork", MeasuredElementKind.FoundationFormwork, "foundations"),
                Add("Add foundation backfill", MeasuredElementKind.FoundationBackfill, "foundations"),
                Add("Add foundation disposal", MeasuredElementKind.FoundationDisposal, "foundations"),
                Add("Add masonry wall", MeasuredElementKind.MasonryWall, "masonry"),
                Add("Add area-based wall", MeasuredElementKind.AreaWall, "masonry"),
                Add("Add rectangular column", MeasuredElementKind.RectangularColumn, "rcc-vertical"),
                Add("Add rectangular beam", MeasuredElementKind.RectangularBeam, "rcc-horizontal"),
                Add("Add RCC slab", MeasuredElementKind.RectangularSlab, "slabs"),
                Add("Add stair waist", MeasuredElementKind.StairWaist, "stairs"),
                Add("Add fabricated member", MeasuredElementKind.FabricatedMember, "fabrication"),
                Add("Add glazing panel", MeasuredElementKind.GlazingPanel, "commercial-envelope"),
                Add("Add ACP panel", MeasuredElementKind.AcpPanel, "commercial-envelope"),
                Add("Add stair landing", MeasuredElementKind.StairLanding, "stairs"),
                Add("Add stair treads", MeasuredElementKind.StairTreads, "stairs"),
                Add("Add stair risers", MeasuredElementKind.StairRisers, "stairs"));
            foreach (var item in profile.ElementSetup?.CustomItems ?? [])
                create.Children.Add(Add("Add measurement", item.Geometry, item.Id, item));
            register.Children.Add(create);
        }
        register.Children.Add(empty);
        register.Children.Add(list);
        var inspector = WorkspaceSection("Selected element");
        inspector.Children.Add(details);
        var selectedCommands = new StackPanel { Spacing = WorkspaceSpacing.Related };
        inspector.Children.Add(selectedCommands);
        if (!readOnly)
        {
            var edit = Actions(
                Action("Edit selected element", () =>
                {
                    if (list.SelectedItem is QuantityRow row) EditMeasuredElement(row.Element.Kind, row.Element);
                    return Task.CompletedTask;
                }),
                Action("Link saved drawing length or count", () =>
                {
                    if (list.SelectedItem is QuantityRow row) ShowElementDrawingLink(row.Element);
                    return Task.CompletedTask;
                }),
                Action("Element specification", () =>
                {
                    if (list.SelectedItem is QuantityRow row) ShowElementSpecification(row.Element);
                    return Task.CompletedTask;
                }));
            selectedCommands.Children.Add(edit);
        }
        selectedCommands.Children.Add(Actions(reinforcement, openings, finishes));
        if (!readOnly)
            selectedCommands.Children.Add(Action("Remove selected element", async () =>
                {
                    if (list.SelectedItem is not QuantityRow row) return;
                    var confirmation = new ContentDialog { Title = "Remove measured element?", XamlRoot = ShellRoot.XamlRoot,
                        PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                    if (await ShowDialogAsync(confirmation) != ContentDialogResult.Primary) return;
                    project = workbook.Save(path, owner with { Details = owner.Details with
                        { Profile = profile with { MeasuredElements = elements.Where(item => item.Id != row.Element.Id).ToArray() } } });
                    ShowMeasuredElements();
                    ReportStatus("Measured element removed.");
                }));
        selectedCommands.Visibility = Visibility.Collapsed;
        list.SelectionChanged += (_, _) =>
            selectedCommands.Visibility = list.SelectedItem is null ? Visibility.Collapsed : Visibility.Visible;
        page.Children.Add(Compose(WorkspaceComposition.ListDetail, register, inspector));
        page.Children.Add(Action("Back to element families", () => { ShowElements(); return Task.CompletedTask; }));
        familyPicker.SelectionChanged += (_, _) => RefreshFamily();
        RefreshFamily();

        Button Add(string label, MeasuredElementKind kind, string family, CustomScopeItem? custom = null)
        {
            var button = Action(label, () => { EditMeasuredElement(kind, null, custom); return Task.CompletedTask; });
            button.IsEnabled = Enabled(family) && profile.BuildingSetup?.Buildings.Any(building => building.Levels.Count > 0) == true &&
                MappedMeasurementSpecifications(profile, family, kind).Length > 0;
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

    private static string MeasurementSpecificationTemplate(MeasuredElementKind kind) => kind switch
    {
        MeasuredElementKind.FabricatedMember => "weight",
        MeasuredElementKind.GlazingPanel or MeasuredElementKind.AcpPanel or MeasuredElementKind.StairTreads
            or MeasuredElementKind.StairRisers or MeasuredElementKind.FoundationFormwork or MeasuredElementKind.AreaWall => "area",
        _ => "volume"
    };

    private static string MeasurementReadiness(ProjectProfile profile, string familyId)
    {
        if (profile.ElementSetup?.Families.Any(item => item.FamilyId == familyId && item.Enabled) != true)
            return "Include this item in Scope of work before adding measurements.";
        var kinds = MeasurementKinds(profile.ElementSetup, familyId);
        if (kinds.Length == 0) return "This item has no measured-element editor.";
        if (!kinds.Any(kind => MappedMeasurementSpecifications(profile, familyId, kind).Length > 0))
            return "Save a compatible specification mapping for this item.";
        if (profile.BuildingSetup?.Buildings.Any(building => building.Levels.Count > 0) != true)
            return "Save a building with a level before adding measurements.";
        return "";
    }

    private static MeasuredElementKind[] MeasurementKinds(ElementSetup setup, string familyId) =>
        setup.CustomItems?.FirstOrDefault(item => item.Id == familyId) is { } custom ? [custom.Geometry] :
            Enum.GetValues<MeasuredElementKind>().Where(kind => MeasuredElement.StandardFamily(kind) == familyId).ToArray();

    private static ProjectSpecification[] MappedMeasurementSpecifications(ProjectProfile profile, string familyId, MeasuredElementKind kind)
    {
        var setup = profile.ElementSetup;
        var family = setup?.Families.FirstOrDefault(item => item.FamilyId == familyId && item.Enabled);
        if (family is null) return [];
        var ids = new HashSet<string>(family.AllowedSpecificationSourceIds ?? [], StringComparer.Ordinal);
        if (family.SpecificationSourceId is { } source) ids.Add(source);
        foreach (var entry in setup!.SpecificationOverrides ?? [])
            if (entry.FamilyId == familyId && entry.SourceId is { } scoped) ids.Add(scoped);
        var template = MeasurementTemplate.Find(MeasurementSpecificationTemplate(kind));
        return (profile.Specifications ?? []).Where(item => ids.Contains(item.SourceId) &&
            MeasurementCalculator.Compatible(item.Unit, template)).ToArray();
    }

    private void EditMeasuredElement(MeasuredElementKind kind, MeasuredElement? existing, CustomScopeItem? custom = null)
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var profile = owner.Details.Profile;
        custom ??= profile.ElementSetup?.CustomItems?.FirstOrDefault(item => item.Id == existing?.CustomScopeItemId);
        var choices = profile.BuildingSetup?.Buildings.Where(building => building.Levels.Count > 0).ToArray() ?? [];
        if (choices.Length == 0) { ReportStatus("Save a building with levels before editing measurements."); return; }
        var wall = kind == MeasuredElementKind.MasonryWall;
        var footing = kind == MeasuredElementKind.RectangularFooting;
        var needsActivitySpecification = MeasuredElement.RequiresActivitySpecification(kind);
        var foundationVolume = needsActivitySpecification && MeasurementSpecificationTemplate(kind) == "volume";
        var slab = kind == MeasuredElementKind.RectangularSlab;
        var fabricated = kind == MeasuredElementKind.FabricatedMember;
        var panel = MeasuredElement.SupportsAreaPlane(kind);
        var title = kind switch
        {
            MeasuredElementKind.FoundationExcavation => "Foundation excavation",
            MeasuredElementKind.FoundationBlinding => "Foundation blinding (PCC)",
            MeasuredElementKind.EarthworkExcavation => "Earthwork excavation",
            MeasuredElementKind.FoundationFormwork => "Foundation formwork",
            MeasuredElementKind.FoundationBackfill => "Foundation backfill",
            MeasuredElementKind.FoundationDisposal => "Foundation disposal",
            MeasuredElementKind.MasonryWall => "Masonry wall",
            MeasuredElementKind.AreaWall => "Area-based wall",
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
        var page = Show("measured-elements", custom?.Name ?? title, MeasuredElementBreadcrumbs());
        var familyId = custom?.Id ?? MeasuredElement.StandardFamily(kind);
        var specifications = MappedMeasurementSpecifications(profile, familyId, kind);
        var identity = WorkspaceSection("Item and specification");
        var location = WorkspaceSection("Building and level");
        page.Children.Add(SectionLayout(identity, location));
        var name = AddText(identity, "Element name", existing?.Name ?? "");
        ComboBox? specificationPicker = null;
        if (existing is null)
        {
            if (specifications.Length == 0) throw new ArgumentException("Save a compatible specification mapping before entering measurements.");
            var options = specifications.Select(item => new ElementSpecChoice(new(item.SourceId), $"{item.Code} · {item.Specification} · {item.Unit} · {item.Source}"))
                .Prepend(new ElementSpecChoice(null, needsActivitySpecification ? "Choose an activity specification" : "Use the mapped level, building or project specification")).ToArray();
            specificationPicker = new ComboBox { Header = "Measurement specification", ItemsSource = options,
                DisplayMemberPath = nameof(ElementSpecChoice.Label), SelectedIndex = 0 };
            identity.Children.Add(specificationPicker);
        }
        var types = profile.MeasuredElementTypes ?? [];
        var available = types.Where(type => type.Kind == kind).OrderBy(type => type.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(type => new TypeChoice(type, type.Name))
            .Prepend(new TypeChoice(null, "Manual dimensions")).ToArray();
        var typePicker = new ComboBox { Header = $"{title} type", ItemsSource = available, DisplayMemberPath = nameof(TypeChoice.Label),
            SelectedItem = available.FirstOrDefault(choice => choice.Type?.Id == existing?.TypeId) ?? available[0] };
        if (!fabricated) identity.Children.Add(typePicker);
        var building = new ComboBox { Header = "Building", ItemsSource = choices, DisplayMemberPath = nameof(BuildingLevels.Name),
            SelectedItem = choices.FirstOrDefault(choice => choice.Id == existing?.BuildingId) ?? choices[0] };
        var bottom = new ComboBox { Header = footing ? "Footing base level" : "Base level", DisplayMemberPath = nameof(BuildingLevel.Name) };
        var top = wall ? new ComboBox { Header = "Top level", DisplayMemberPath = nameof(BuildingLevel.Name) } : null;
        location.Children.Add(building);
        location.Children.Add(bottom);
        if (top is not null) location.Children.Add(top);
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
        var dimensions = WorkspaceSection("Dimensions and quantities");
        var evidence = WorkspaceSection("Measurement evidence");
        page.Children.Add(Compose(WorkspaceComposition.EditorInspector, dimensions, evidence));
        var orientation = panel ? new ComboBox { Header = "Area orientation", ItemsSource = AreaPlanes,
            DisplayMemberPath = nameof(AreaPlaneChoice.Label), SelectedItem = AreaPlanes.Single(choice =>
                choice.Plane == (existing?.AreaPlane ?? AreaPlane.LengthBreadth)),
            IsEnabled = existing?.LengthEvidence is null } : null;
        if (orientation is not null) dimensions.Children.Add(orientation);
        var fields = FormFields(dimensions, WorkspaceComposition.Collection);
        var length = AddText(fields, kind == MeasuredElementKind.StairWaist ? "Inclined waist length (m)"
            : slab ? "Clear plan length (m)" : wall || footing || foundationVolume || panel ? "Length (m)" : "Approved clear length (m)", Text(existing?.Length));
        if (existing?.LengthEvidence is not null) evidence.Children.Add(Label("Length follows its saved drawing link."));
        var breadth = fabricated ? null : AddText(fields, wall ? "Wall thickness (m)" : slab ? "Plan breadth (m)" : footing || foundationVolume || panel ? "Breadth (m)" : "Section breadth (m)", Text(existing?.BreadthOrThickness));
        var thickness = wall || panel || fabricated ? null : AddText(fields, footing ? "Footing thickness (m)" : slab ? "Slab thickness (m)" : foundationVolume ? "Measured depth (m)" : "Section depth (m)", Text(existing?.FootingThickness));
        var mass = fabricated ? AddText(fields, "Approved unit mass (kg/m)", Text(existing?.ApprovedUnitMass)) : null;
        if (existing?.CountEvidence is not null) evidence.Children.Add(Label("Count follows its saved drawing link."));
        var count = wall ? null : AddText(fields, footing ? "Identical footings" : foundationVolume ? "Identical occurrences" : "Identical members",
            existing?.Count.ToString(CultureInfo.CurrentCulture) ?? "1");
        if (count is not null && existing?.CountEvidence is not null) count.IsReadOnly = true;
        var openings = wall && existing?.WallOpenings is null
            ? AddText(fields, "Verified total opening area (m²)", Text(existing?.OpeningArea)) : null;
        var source = AddText(evidence, "Measurement source or drawing reference", existing?.MeasurementSource ?? "");
        var newType = fabricated ? null : AddText(evidence, "Save dimensions as new type (optional name)", "");
        if (openings is not null) dimensions.Children.Add(Label("Enter zero for a solid wall or the total non-overlapping opening area for this wall."));
        else if (wall) dimensions.Children.Add(Label("Opening deductions use the saved wall opening schedule."));
        else if (needsActivitySpecification) dimensions.Children.Add(Label("Enter independently measured, non-overlapping dimensions and choose the applicable work specification."));
        else if (!footing && !panel && !fabricated) dimensions.Children.Add(Label("Use the approved clear member length so shared concrete is counted once."));
        var dirty = false;
        AreaPlane? Plane() => (orientation?.SelectedItem as AreaPlaneChoice)?.Plane;
        void LabelAreaDimensions()
        {
            length.Header = Plane() == AreaPlane.BreadthHeight ? "Breadth (m)" : "Length (m)";
            breadth!.Header = Plane() == AreaPlane.LengthBreadth ? "Breadth (m)" : "Height (m)";
        }
        if (orientation is not null)
        {
            LabelAreaDimensions();
            orientation.SelectionChanged += (_, _) => { dirty = true; LabelAreaDimensions(); };
        }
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
        if (specificationPicker is not null) specificationPicker.SelectionChanged += (_, _) => dirty = true;
        foreach (var field in new[] { name, length, breadth, thickness, count, openings, source, newType, mass })
            if (field is not null) field.TextChanged += (_, _) => dirty = true;
        hasPendingEdit = () => dirty;
        SaveEditor = () =>
        {
            if (bottom.SelectedItem is not BuildingLevel baseLevel) throw new ArgumentException("Choose a base level.");
            var number = 1;
            if (count is not null && !int.TryParse(count.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out number))
                throw new ArgumentException("Enter a positive whole number for the count.");
            var type = (typePicker.SelectedItem as TypeChoice)?.Type;
            var item = new MeasuredElement(existing?.Id ?? Guid.NewGuid().ToString("N"), name.Text.Trim(), kind,
                ((BuildingLevels)building.SelectedItem).Id, baseLevel.Id, (top?.SelectedItem as BuildingLevel)?.Id,
                Number(length), breadth is null ? 0 : Number(breadth), thickness is null ? null : Number(thickness), number,
                openings is null ? 0 : Number(openings), source.Text.Trim())
                { TypeId = type?.Id, CustomScopeItemId = custom?.Id, AreaPlane = Plane(), Reinforcement = existing?.Reinforcement, WallOpenings = existing?.WallOpenings,
                    Finishes = existing?.Finishes, ApprovedUnitMass = mass is null ? null : Number(mass),
                    SteelAllowance = existing?.SteelAllowance, LengthEvidence = existing?.LengthEvidence, CountEvidence = existing?.CountEvidence,
                    SpecificationOverride = existing?.SpecificationOverride ?? (specificationPicker?.SelectedItem as ElementSpecChoice)?.Selection };
            var quantity = MeasuredElementQuantities.Calculate(item, profile.BuildingSetup, profile.ElementSetup, types);
            if (existing is null && !specifications.Any(specification => specification.SourceId == quantity.Specification?.SourceId))
                throw new ArgumentException("Choose a mapped specification for this measurement or assign a compatible specification to its level.");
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
        SetFormActions(Action("Back to measured elements", async () =>
        {
            if (await CanLeave()) ShowMeasuredElements();
        }), Action("Save measured element", SaveEditor, true));

        static string Text(decimal? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";
        static decimal Number(TextBox field) =>
            decimal.TryParse(field.Text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.CurrentCulture, out var value) ? value : throw new ArgumentException($"Enter a decimal value for {field.Header}.");
    }
}
