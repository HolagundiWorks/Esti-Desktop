using System.Globalization;
using Esti.Domain;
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
        page.Children.Add(Label("Step 2 of 3 · Select a default specification for each checked item."));
        var rows = new Dictionary<string, (FamilySelection Selection, ComboBox Picker)>();
        foreach (var family in catalogue.Families.Where(item =>
                     setup.Families.Any(selection => selection.FamilyId == item.Id && selection.Enabled)))
        {
            var selection = setup.Families.Single(item => item.FamilyId == family.Id);
            var kinds = MeasurementKinds(setup, family.Id);
            var options = (profile.Specifications ?? []).Where(spec =>
                    (selection.AllowedSpecificationSourceIds?.Contains(spec.SourceId) == true ||
                     selection.SpecificationSourceId == spec.SourceId || FamilySpecificationCatalogue.IsRelated(family.Id, spec)) &&
                    (kinds.Length == 0 || kinds.Any(kind => MeasurementCalculator.Compatible(spec.Unit,
                        MeasurementTemplate.Find(MeasurementSpecificationTemplate(kind))))))
                .Select(spec => new FamilySpecification(spec.SourceId, $"{spec.Code} · {spec.Specification} · {spec.Unit}"))
                .Prepend(new FamilySpecification(null, "Select specification")).ToList();
            if (selection.SpecificationSourceId is { } existing && options.All(item => item.SourceId != existing))
                options.Add(new(existing, "Saved specification needs review"));
            var picker = new ComboBox { Header = family.Name, ItemsSource = options, DisplayMemberPath = nameof(FamilySpecification.Label),
                SelectedItem = options.FirstOrDefault(item => item.SourceId == selection.SpecificationSourceId) ?? options[0],
                HorizontalAlignment = HorizontalAlignment.Stretch, IsEnabled = !readOnly };
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var browse = Action("Browse specifications", async () =>
            {
                if (await CanLeave()) ShowSpecificationMapping(catalogue, family.Id);
            });
            browse.VerticalAlignment = VerticalAlignment.Bottom;
            AutomationProperties.SetName(browse, $"Browse specifications for {family.Name}");
            Grid.SetColumn(browse, 1);
            row.Children.Add(picker);
            row.Children.Add(browse);
            page.Children.Add(row);
            rows.Add(family.Id, (selection, picker));
        }
        if (rows.Count == 0) page.Children.Add(Label("Tick at least one item in Scope of work."));
        string? Source(ComboBox picker) => (picker.SelectedItem as FamilySpecification)?.SourceId;
        hasPendingEdit = () => rows.Values.Any(row => Source(row.Picker) != row.Selection.SpecificationSourceId);
        void SaveSelections()
        {
            if (!readOnly && hasPendingEdit?.Invoke() == true)
            {
                var updated = setup with { Families = setup.Families.Select(item =>
                {
                    if (!rows.TryGetValue(item.FamilyId, out var row) || Source(row.Picker) == item.SpecificationSourceId) return item;
                    var source = Source(row.Picker);
                    return item with { SpecificationSourceId = source, AllowedSpecificationSourceIds =
                        source is null ? item.AllowedSpecificationSourceIds :
                        (item.AllowedSpecificationSourceIds ?? (item.SpecificationSourceId is { } prior ? [prior] : []))
                            .Append(source).Distinct(StringComparer.Ordinal).ToArray() };
                }).ToArray() };
                project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with { ElementSetup = updated } } });
            }
        }
        SaveEditor = () =>
        {
            SaveSelections();
            ShowSpecificationTable();
            return Task.CompletedTask;
        };
        var back = Action("Back to item selection", async () => { if (await CanLeave()) ShowElements(); });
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

    private void ShowMeasurementTable()
    {
        if (project is not { } owner || projectPath is not { } path || owner.Details.Profile.ElementSetup is not { } setup) return;
        var profile = owner.Details.Profile;
        var page = Show("measured-elements", "Enter measurements", ProjectBreadcrumbs());
        page.Children.Add(Label("Step 3 of 3 · Enter a description and dimensions for each measurement row."));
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
        var back = Action("Back to specification table", async () => { if (await CanLeave()) ShowSpecificationTable(); });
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
            ("Specification", 180), ("Length (m)", 100), ("Breadth (m)", 105), ("Depth (m)", 95),
            ("Count", 80), ("Openings (m²)", 115), ("Unit mass (kg/m)", 125), ("Source", 200), ("", 100) };
        var table = new StackPanel { Spacing = 4 };
        var scroll = new ScrollViewer { HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = table };
        var reads = new List<Func<MeasuredElement?>>();
        var dirty = false;
        hasPendingEdit = () => dirty;
        var header = NewRow();
        for (var i = 0; i < columns.Length; i++) Put(header, Label(columns[i].Item1), i);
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
            var explicitSpec = kind is MeasuredElementKind.FoundationExcavation or MeasuredElementKind.FoundationBlinding;
            var specs = MappedMeasurementSpecifications(profile, item.Family.Id, kind);
            var custom = setup.CustomItems?.FirstOrDefault(entry => entry.Id == item.Family.Id);
            Put(grid, Label(custom is null ? item.Label : item.Family.Name), 0);
            bool touched = false;
            void Changed() { touched = true; dirty = true; }
            TextBox Field(int column, bool active = true, string value = "")
            {
                var field = new TextBox { Text = value, IsEnabled = active, MinWidth = 0,
                    TextAlignment = column is >= 5 and <= 10 ? TextAlignment.Right : TextAlignment.Left };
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
            var options = specs.Select(spec => new FamilySpecification(spec.SourceId, $"{spec.Code} · {spec.Specification}"))
                .Prepend(new FamilySpecification(null, explicitSpec ? "Choose specification" : "Use location mapping")).ToArray();
            var spec = new ComboBox { ItemsSource = options, DisplayMemberPath = nameof(FamilySpecification.Label),
                SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(spec, $"{item.Family.Name} Specification");
            spec.SelectionChanged += (_, _) => Changed();
            Put(grid, spec, 4);
            var length = Field(5);
            var breadth = Field(6, !mass);
            var thickness = Field(7, depth);
            var count = Field(8, !wall, "1");
            var openings = Field(9, wall, "0");
            var unitMass = Field(10, mass);
            var source = Field(11);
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
                var element = new MeasuredElement(Guid.NewGuid().ToString("N"), name.Text.Trim(), kind,
                    ((BuildingLevels)building.SelectedItem).Id, level.Id, (upper.SelectedItem as BuildingLevel)?.Id,
                    Number(length, 5), mass ? 0 : Number(breadth, 6), depth ? Number(thickness, 7) : null,
                    number, wall ? Number(openings, 9) : 0, source.Text.Trim())
                {
                    CustomScopeItemId = custom?.Id, ApprovedUnitMass = mass ? Number(unitMass, 10) : null,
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
            }), 12);
            table.Children.Add(grid);
        }
    }
}
