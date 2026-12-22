using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private void ShowSpecificationTable()
    {
        if (project is not { } owner || projectPath is not { } path || owner.Details.Profile.ElementSetup is not { } setup) return;
        var profile = owner.Details.Profile;
        var catalogue = ReadElementCatalogue(setup);
        var page = Show("elements", "Select specifications", ProjectBreadcrumbs());
        page.Children.Add(Label("Step 2 of 3 · Open an item’s specification list. Ctrl+click to select individual entries or Shift+click to select a range."));
        var saved = (profile.Specifications ?? []).ToDictionary(item => item.SourceId, StringComparer.Ordinal);
        var edition = RateCard.BundledVersion;
        ProjectSpecification[] suggested = [];
        if (!readOnly && profile.SpecificationsFrozenAt is null && rates.HasVersion(edition))
        {
            try { suggested = LoadWork(edition).Select(work => ToSpecification(work.Row, edition)).ToArray(); }
            catch (IOException) { page.Children.Add(Label("The bundled SOR could not be opened.")); }
        }
        var definitions = saved.Values.Concat(suggested).DistinctBy(spec => spec.SourceId)
            .ToDictionary(spec => spec.SourceId, StringComparer.Ordinal);
        var rows = new Dictionary<string, Func<FamilySelection>>();
        var sections = new List<FrameworkElement>();
        foreach (var family in catalogue.Families.Where(item =>
                     setup.Families.Any(selection => selection.FamilyId == item.Id && selection.Enabled)))
        {
            var selection = setup.Families.Single(item => item.FamilyId == family.Id);
            var kinds = MeasurementKinds(setup, family.Id);
            var prior = selection.AllowedSpecificationSourceIds ??
                (selection.SpecificationSourceId is { } defaultSource ? [defaultSource] : Array.Empty<string>());
            var selectedIds = prior.ToHashSet(StringComparer.Ordinal);
            var options = definitions.Values.Where(spec => prior.Contains(spec.SourceId) ||
                    FamilySpecificationCatalogue.IsRelated(family.Id, spec) &&
                    (kinds.Length == 0 || kinds.Any(kind => MeasurementCalculator.Compatible(spec.Unit,
                        MeasurementTemplate.Find(MeasurementSpecificationTemplate(kind))))))
                .Select(spec => new FamilySpecification(spec.SourceId, $"{spec.Code} · {spec.Specification} · {spec.Unit}"))
                .ToList();
            foreach (var missing in prior.Where(id => !definitions.ContainsKey(id)))
                options.Add(new(missing, $"Saved specification unavailable · {missing}"));
            var panel = new StackPanel { Spacing = WorkspaceSpacing.Related };
            var expander = new Expander { Content = panel, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var filter = AddText(panel, $"Search {family.Name} SOR specifications", "");
            var list = new ListView { Header = $"{family.Name} specifications", DisplayMemberPath = nameof(FamilySpecification.Label),
                SelectionMode = ListViewSelectionMode.Extended, MaxHeight = 220, IsEnabled = !readOnly };
            panel.Children.Add(AsTable(list, Column<FamilySpecification>("Specification", 1, item => item.Label)));
            var picker = new ComboBox { Header = $"Default specification for {family.Name}", DisplayMemberPath = nameof(FamilySpecification.Label),
                HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = !readOnly };
            panel.Children.Add(picker);
            var updating = false;
            var none = new FamilySpecification(null, "No default");
            void RefreshDefault(string? source)
            {
                var defaults = options.Where(item => selectedIds.Contains(item.SourceId!)).Prepend(none).ToArray();
                picker.ItemsSource = defaults;
                picker.SelectedItem = defaults.FirstOrDefault(item => item.SourceId == source) ?? none;
                expander.Header = $"{family.Name} · {selectedIds.Count} selected";
            }
            void Filter()
            {
                updating = true;
                var query = filter.Text.Trim();
                var visible = options.Where(item => item.Label.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
                list.ItemsSource = visible;
                foreach (var item in visible.Where(item => selectedIds.Contains(item.SourceId!))) list.SelectedItems.Add(item);
                updating = false;
            }
            list.SelectionChanged += (_, args) =>
            {
                if (updating) return;
                foreach (var item in args.RemovedItems.OfType<FamilySpecification>()) selectedIds.Remove(item.SourceId!);
                foreach (var item in args.AddedItems.OfType<FamilySpecification>()) selectedIds.Add(item.SourceId!);
                RefreshDefault(Source(picker));
            };
            filter.TextChanged += (_, _) => Filter();
            Filter();
            RefreshDefault(selection.SpecificationSourceId);
            if (options.Count == 0) panel.Children.Add(Label("No related SOR specifications found. Browse compatible work or add a custom specification."));
            var browse = Action("Browse specifications", async () =>
            {
                if (await CanLeave()) ShowSpecificationMapping(catalogue, family.Id);
            });
            AutomationProperties.SetName(browse, $"Browse specifications for {family.Name}");
            panel.Children.Add(browse);
            sections.Add(expander);
            rows.Add(family.Id, () => selectedIds.SetEquals(prior) && Source(picker) == selection.SpecificationSourceId ? selection :
                selection with { SpecificationSourceId = Source(picker),
                    AllowedSpecificationSourceIds = options.Where(item => selectedIds.Contains(item.SourceId!))
                        .Select(item => item.SourceId!).ToArray() });
        }
        if (rows.Count == 0) page.Children.Add(Label("Tick at least one item in Scope of work."));
        else page.Children.Add(Compose(WorkspaceComposition.Paired, [.. sections]));
        string? Source(ComboBox picker) => (picker.SelectedItem as FamilySpecification)?.SourceId;
        hasPendingEdit = () => setup.Families.Any(item => rows.TryGetValue(item.FamilyId, out var read) && read() != item);
        void SaveSelections()
        {
            if (!readOnly && hasPendingEdit?.Invoke() == true)
            {
                var updated = setup with { Families = setup.Families.Select(item =>
                    rows.TryGetValue(item.FamilyId, out var read) ? read() : item).ToArray() };
                var added = updated.Families.SelectMany(item => item.AllowedSpecificationSourceIds ?? [])
                    .Distinct(StringComparer.Ordinal).Where(id => !saved.ContainsKey(id) && definitions.ContainsKey(id))
                    .Select(id => definitions[id]).ToArray();
                project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with
                {
                    ElementSetup = updated,
                    Specifications = added.Length == 0 ? profile.Specifications : [.. profile.Specifications ?? [], .. added]
                } } });
            }
        }
        SaveEditor = () =>
        {
            SaveSelections();
            ShowSpecificationTable();
            ReportStatus("Specification selections saved.");
            return Task.CompletedTask;
        };
        var back = Action("Back", async () => { if (await CanLeave()) ShowElements(); });
        if (readOnly)
        {
            SetFormActions(back);
            return;
        }
        SetFormActions(back, Action("Save specifications", SaveEditor),
            Action("Save and enter measurements", () =>
            {
                SaveSelections();
                ShowMeasurementTable();
                return Task.CompletedTask;
            }, true));
    }

    private sealed record MeasurementTableItem(ElementFamily Family, MeasuredElementKind Kind, string Label);
    private sealed record AreaPlaneChoice(AreaPlane Plane, string Label);
    private static readonly AreaPlaneChoice[] AreaPlanes =
    [
        new(AreaPlane.LengthBreadth, "Length × breadth"),
        new(AreaPlane.LengthHeight, "Length × height"),
        new(AreaPlane.BreadthHeight, "Breadth × height")
    ];

    private void ShowMeasurementTable()
    {
        if (project is not { } owner || projectPath is not { } path || owner.Details.Profile.ElementSetup is not { } setup) return;
        var profile = owner.Details.Profile;
        var page = Show("measured-elements", "Enter measurements", ProjectBreadcrumbs());
        page.Children.Add(Label("Step 3 of 3 · Enter dimensions in metres. Volume uses all three dimensions. For area, choose the two dimensions of the measured face."));
        var families = ReadElementCatalogue(setup).Families.Where(item =>
            setup.Families.Any(selection => selection.Enabled && selection.FamilyId == item.Id)).ToArray();
        foreach (var family in families)
        {
            var blocker = MeasurementReadiness(profile, family.Id);
            if (blocker.Length > 0) page.Children.Add(Label($"{family.Name} · {blocker}"));
        }
        var choices = families.SelectMany(family => MeasurementKinds(setup, family.Id)
            .Where(kind => MappedMeasurementSpecifications(profile, family.Id, kind).Length > 0)
            .Select(kind => new MeasurementTableItem(family, kind, $"{family.Name} · {kind}"))).ToArray();
        var buildings = profile.BuildingSetup?.Buildings.Where(item => item.Levels.Count > 0).ToArray() ?? [];
        var back = Action("Back", async () => { if (await CanLeave()) ShowSpecificationTable(); });
        var review = Action("Review saved measurements", async () => { if (await CanLeave()) ShowMeasuredElements(); });
        if (readOnly || choices.Length == 0 || buildings.Length == 0)
        {
            SetFormActions(back, review);
            return;
        }
        var building = new ComboBox { Header = "Building for these rows", ItemsSource = buildings,
            DisplayMemberPath = nameof(BuildingLevels.Name), SelectedIndex = 0 };
        page.Children.Add(building);
        var picker = new ComboBox { Header = "Item to add", ItemsSource = choices,
            DisplayMemberPath = nameof(MeasurementTableItem.Label), SelectedIndex = 0 };
        page.Children.Add(picker);
        var columns = new[] { ("Item", 200), ("Description", 210), ("Base level", 135), ("Top level", 135),
            ("Specification", 190), ("Area orientation", 160), ("Length (m)", 100), ("Breadth (m)", 105), ("Height / depth (m)", 135),
            ("Count", 80), ("Openings (m²)", 115), ("Unit mass (kg/m)", 125), ("Source", 200), ("", 100) };
        var table = new StackPanel { Spacing = 4 };
        var scroll = new ScrollViewer { HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = table };
        var reads = new List<Func<MeasuredElement?>>();
        var dirty = false;
        hasPendingEdit = () => dirty;
        var header = NewRow();
        for (var i = 0; i < columns.Length; i++)
            header.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(columns[i].Item1, true), i,
                header: true, right: i is >= 6 and <= 11));
        table.Children.Add(header);
        page.Children.Add(Action("Add measurement row", () =>
        {
            if (picker.SelectedItem is MeasurementTableItem item) AddRow(item);
            return Task.CompletedTask;
        }));
        page.Children.Add(scroll);
        foreach (var group in choices.GroupBy(item => item.Family.Id)) AddRow(group.First());
        building.SelectionChanged += (_, _) => dirty = true;
        SaveEditor = () =>
        {
            var rows = reads.Select(read => read()).OfType<MeasuredElement>().ToArray();
            if (rows.Length == 0) throw new ArgumentException("Enter at least one measurement row.");
            project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with
                { MeasuredElements = [.. profile.MeasuredElements ?? [], .. rows] } } });
            ShowMeasuredElements();
            ReportStatus($"Saved {rows.Length} measurement rows.");
            return Task.CompletedTask;
        };
        SetFormActions(back, review, Action("Save measurement rows", SaveEditor, true));

        Grid NewRow()
        {
            var grid = new Grid { ColumnSpacing = 4 };
            foreach (var (_, width) in columns) grid.ColumnDefinitions.Add(new() { Width = new GridLength(width) });
            return grid;
        }

        static void Put(Grid grid, FrameworkElement cell, int column)
        {
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }

        void AddRow(MeasurementTableItem item)
        {
            var grid = NewRow();
            var kind = item.Kind;
            var wall = kind == MeasuredElementKind.MasonryWall;
            var mass = kind == MeasuredElementKind.FabricatedMember;
            var depth = MeasurementSpecificationTemplate(kind) == "volume" && !wall;
            var area = MeasuredElement.SupportsAreaPlane(kind);
            var explicitSpec = MeasuredElement.RequiresActivitySpecification(kind);
            var specs = MappedMeasurementSpecifications(profile, item.Family.Id, kind);
            var custom = setup.CustomItems?.FirstOrDefault(entry => entry.Id == item.Family.Id);
            Put(grid, Label(custom is null ? item.Label : item.Family.Name), 0);
            bool touched = false;
            void Changed() { touched = true; dirty = true; }
            TextBox Field(int column, bool active = true, string value = "")
            {
                var field = new TextBox { Text = value, IsEnabled = active, MinWidth = 0,
                    TextAlignment = column is >= 6 and <= 11 ? TextAlignment.Right : TextAlignment.Left };
                AutomationProperties.SetName(field, $"{item.Family.Name} {columns[column].Item1}");
                field.TextChanged += (_, _) => Changed();
                field.KeyDown += (_, args) =>
                {
                    if (args.Key != Windows.System.VirtualKey.Enter) return;
                    var next = table.Children.Skip(table.Children.IndexOf(grid) + 1).OfType<Grid>()
                        .SelectMany(row => row.Children.OfType<TextBox>())
                        .FirstOrDefault(cell => Grid.GetColumn(cell) == column && cell.IsEnabled);
                    args.Handled = next?.Focus(FocusState.Keyboard) == true;
                };
                Put(grid, field, column);
                return field;
            }
            ComboBox Level(int column, bool active)
            {
                var field = new ComboBox { IsEnabled = active, HorizontalAlignment = HorizontalAlignment.Stretch,
                    DisplayMemberPath = nameof(BuildingLevel.Name) };
                AutomationProperties.SetName(field, $"{item.Family.Name} {columns[column].Item1}");
                void Load()
                {
                    field.ItemsSource = ((BuildingLevels)building.SelectedItem).Levels;
                    field.SelectedIndex = -1;
                }
                Load();
                field.SelectionChanged += (_, _) => Changed();
                Put(grid, field, column);
                return field;
            }
            var name = Field(1);
            var lower = Level(2, true);
            var upper = Level(3, wall);
            void ChangeBuilding(object sender, SelectionChangedEventArgs args)
            {
                var levels = ((BuildingLevels)building.SelectedItem).Levels;
                lower.ItemsSource = upper.ItemsSource = levels;
                lower.SelectedIndex = upper.SelectedIndex = -1;
            }
            building.SelectionChanged += ChangeBuilding;
            var options = specs.Select(spec => new FamilySpecification(spec.SourceId, $"{spec.Code} · {spec.Specification} · {spec.Unit}"))
                .Prepend(new FamilySpecification(null, explicitSpec ? "Choose specification" : "Use location mapping")).ToArray();
            var spec = new ComboBox { ItemsSource = options, DisplayMemberPath = nameof(FamilySpecification.Label),
                SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(spec, $"{item.Family.Name} Specification");
            spec.SelectionChanged += (_, _) => Changed();
            Put(grid, spec, 4);
            var orientation = new ComboBox { ItemsSource = AreaPlanes, DisplayMemberPath = nameof(AreaPlaneChoice.Label),
                IsEnabled = area, SelectedIndex = area ? 0 : -1, HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(orientation, $"{item.Family.Name} area orientation");
            Put(grid, orientation, 5);
            var length = Field(6);
            var breadth = Field(7, !mass);
            var thickness = Field(8, depth);
            var count = Field(9, !wall, "1");
            var openings = Field(10, wall, "0");
            var unitMass = Field(11, mass);
            var source = Field(12);
            AreaPlane? Plane() => (orientation.SelectedItem as AreaPlaneChoice)?.Plane;
            orientation.SelectionChanged += (_, _) =>
            {
                length.IsEnabled = Plane() != AreaPlane.BreadthHeight;
                breadth.IsEnabled = Plane() != AreaPlane.LengthHeight;
                thickness.IsEnabled = Plane() is AreaPlane.LengthHeight or AreaPlane.BreadthHeight;
                Changed();
            };
            decimal Number(TextBox field, int column) => decimal.TryParse(field.Text, NumberStyles.Number,
                CultureInfo.CurrentCulture, out var value) ? value :
                throw new ArgumentException($"{item.Family.Name}: enter a value for {columns[column].Item1}.");
            MeasuredElement? Read()
            {
                if (!touched) return null;
                if (lower.SelectedItem is not BuildingLevel level)
                    throw new ArgumentException($"Choose a base level for {item.Family.Name}.");
                if (!int.TryParse(count.Text, out var number) || number < 1)
                    throw new ArgumentException($"Enter a positive whole count for {item.Family.Name}.");
                var selectedSource = (spec.SelectedItem as FamilySpecification)?.SourceId;
                var plane = Plane();
                var element = new MeasuredElement(Guid.NewGuid().ToString("N"), name.Text.Trim(), kind,
                    ((BuildingLevels)building.SelectedItem).Id, level.Id, (upper.SelectedItem as BuildingLevel)?.Id,
                    plane == AreaPlane.BreadthHeight ? Number(breadth, 7) : Number(length, 6),
                    mass ? 0 : plane is AreaPlane.LengthHeight or AreaPlane.BreadthHeight ? Number(thickness, 8) : Number(breadth, 7),
                    depth ? Number(thickness, 8) : null, number, wall ? Number(openings, 10) : 0, source.Text.Trim())
                {
                    CustomScopeItemId = custom?.Id, AreaPlane = plane, ApprovedUnitMass = mass ? Number(unitMass, 11) : null,
                    SpecificationOverride = selectedSource is null ? null : new(selectedSource)
                };
                var result = MeasuredElementQuantities.Calculate(element, profile.BuildingSetup, setup);
                if (!specs.Any(entry => entry.SourceId == result.Specification?.SourceId))
                    throw new ArgumentException($"Choose a compatible mapped specification for {item.Family.Name}.");
                return element;
            }
            reads.Add(Read);
            Put(grid, Action("Remove row", () =>
            {
                reads.Remove(Read);
                building.SelectionChanged -= ChangeBuilding;
                table.Children.Remove(grid);
                return Task.CompletedTask;
            }), 13);
            table.Children.Add(grid);
        }
    }
}
