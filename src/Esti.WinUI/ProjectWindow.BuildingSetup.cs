using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record LevelReference(string? Id, string Label);
    private sealed record DatumChoice(ProjectDatumReference? Reference, string Label);
    private sealed record LevelFields(BuildingLevel Level, FrameworkElement Content, TextBox? Name, TextBox Offset,
        ComboBox? Reference, TextBox Lintel);

    private static readonly DatumChoice[] NamedDatums =
    [
        new(ProjectDatumReference.NaturalGround, "Natural Ground Level"),
        new(ProjectDatumReference.Road, "Road Level"),
        new(ProjectDatumReference.Plinth, "Plinth Level")
    ];

    private void ShowBuildingSetup(bool editing = false, int selectedTab = 0)
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var savedSetup = owner.Details.Profile.BuildingSetup;
        var setup = savedSetup ?? new BuildingSetup(0, []);
        var page = Show("levels", "Building and levels", ProjectBreadcrumbs());
        var datumPanel = WorkspaceSection("Elevation reference");
        var buildings = WorkspaceTabs("Building and level sections", ("Project datum", SectionLayout(datumPanel)));
        page.Children.Add(buildings);
        if (readOnly || savedSetup is not null && !editing)
        {
            AddEditAction(datumPanel, "Edit project datum", 0);
            if (setup.DatumLevels is { } savedDatum)
                foreach (var choice in NamedDatums.OrderByDescending(choice => savedDatum.Elevation(choice.Reference!.Value)))
                {
                    var absolute = savedDatum.Elevation(choice.Reference!.Value);
                    datumPanel.Children.Add(LevelLine(choice.Label, absolute - setup.Datum, choice.Reference == savedDatum.Reference));
                }
            else
                datumPanel.Children.Add(LevelLine($"Project datum · {setup.Datum:0.00} m surveyed", 0, isDatum: true));
            if (setup.DefaultLintelHeight is { } defaultHeight)
                datumPanel.Children.Add(Label($"Default lintel · {defaultHeight:0.00} m above finished floor"));
            if (setup.DefaultSlabThickness is { } slabThickness) datumPanel.Children.Add(Label($"Default slab thickness · {slabThickness:0.00##} m"));
            if (setup.DefaultFootingDepth is { } footingDepth) datumPanel.Children.Add(Label($"Default footing depth · {footingDepth:0.00##} m"));
            foreach (var building in setup.Buildings)
            {
                var heights = building.Resolve(setup.Datum);
                var levelPanel = WorkspaceSection("Level section");
                AddEditAction(levelPanel, "Edit building levels", buildings.TabItems.Count);
                if (building.Levels.Count == 0) levelPanel.Children.Add(Label("No saved levels."));
                else levelPanel.Children.Add(Label("Offsets from the project datum. Diagram not to scale."));
                foreach (var level in building.Levels.OrderByDescending(level => heights[level.Id]))
                {
                    var offset = heights[level.Id] - setup.Datum;
                    var lintelHeight = level.IsDatumMarker ? null : level.LintelHeight ?? setup.DefaultLintelHeight;
                    levelPanel.Children.Add(LevelLine(level.Name, offset, level.LevelNumber == 0, lintelHeight));
                }
                buildings.TabItems.Add(new TabViewItem { Header = building.Name, Content = SectionLayout(levelPanel), IsClosable = false });
            }
            buildings.SelectedIndex = Math.Min(selectedTab, buildings.TabItems.Count - 1);
            return;
        }

        datumPanel.Children.Add(Label("Choose the zero datum. Enter the other two levels as signed offsets from it."));
        var dirty = false;
        var datumChoices = setup.DatumLevels is null && owner.Details.Profile.BuildingSetup is not null
            ? NamedDatums.Append(new DatumChoice(null, "Existing numeric datum")).ToArray() : NamedDatums;
        var datumChoice = new ComboBox { Header = "Datum reference for LVL 0", ItemsSource = datumChoices,
            DisplayMemberPath = nameof(DatumChoice.Label),
            SelectedItem = datumChoices.FirstOrDefault(choice => choice.Reference == setup.DatumLevels?.Reference) ?? NamedDatums[0] };
        var referenceFields = FormFields(datumPanel);
        datumChoice.HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch;
        referenceFields.Children.Add(datumChoice);
        var lintel = Field(referenceFields, "Default lintel height above finished floor (m)", Format(setup.DefaultLintelHeight));
        var slab = Field(referenceFields, "Default slab thickness for takeoff (m)", Format(setup.DefaultSlabThickness));
        var footing = Field(referenceFields, "Default footing depth for takeoff (m)", Format(setup.DefaultFootingDepth));
        var origin = setup.Datum;
        var priorReference = (datumChoice.SelectedItem as DatumChoice)?.Reference;
        var offsetFields = FormFields(datumPanel, WorkspaceComposition.Collection);
        var offsets = NamedDatums.ToDictionary(choice => choice.Reference!.Value, choice =>
            Field(offsetFields, $"{choice.Label} relative to datum (m)",
                setup.DatumLevels is { } saved ? Format(saved.Elevation(choice.Reference!.Value) - origin) : ""));
        var legacy = datumChoices.Any(choice => choice.Reference is null) ? Field(datumPanel, "Existing numeric datum (m)", Format(setup.Datum)) : null;
        void ArrangeDatum()
        {
            var reference = (datumChoice.SelectedItem as DatumChoice)?.Reference;
            if (legacy is not null)
                legacy.Visibility = reference is null ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
            foreach (var (kind, field) in offsets)
            {
                field.Visibility = reference is null ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
                field.IsReadOnly = kind == reference;
                if (field.IsReadOnly) field.Text = "0.00";
            }
        }
        datumChoice.SelectionChanged += (_, _) =>
        {
            var next = (datumChoice.SelectedItem as DatumChoice)?.Reference;
            if (next is { } selected && priorReference is not null && TryMetres(offsets[selected].Text, out var shift))
            {
                origin += shift;
                foreach (var field in offsets.Values)
                    if (TryMetres(field.Text, out var offset)) field.Text = Format(offset - shift);
            }
            else if (next is not null && priorReference is { } previous)
                offsets[previous].Text = "";
            priorReference = next;
            dirty = true;
            ArrangeDatum();
        };
        ArrangeDatum();
        var readBuildings = new List<Func<BuildingLevels>>();
        foreach (var building in setup.Buildings) AddBuilding(building);
        buildings.SelectedIndex = Math.Min(selectedTab, buildings.TabItems.Count - 1);
        dirty = false;
        page.Children.Add(Actions(Action("Add building", () =>
        {
            AddBuilding(new BuildingLevels(Guid.NewGuid().ToString("N"), "", []));
            buildings.SelectedIndex = buildings.TabItems.Count - 1;
            dirty = true;
            return Task.CompletedTask;
        })));
        hasPendingEdit = () => dirty;
        SaveEditor = () =>
        {
            if (datumChoice.SelectedItem is not DatumChoice choice)
                throw new ArgumentException("Select Natural Ground, Road or Plinth as the project datum.");
            var references = choice.Reference is { } reference
                ? new ProjectDatumLevels(reference, origin + Metres(offsets[ProjectDatumReference.NaturalGround].Text),
                    origin + Metres(offsets[ProjectDatumReference.Road].Text), origin + Metres(offsets[ProjectDatumReference.Plinth].Text)) : null;
            var value = new BuildingSetup(references?.Datum ?? Metres(legacy!.Text), readBuildings.Select(read => read()).ToArray())
                { DatumLevels = references, DefaultLintelHeight = OptionalMetres(lintel.Text),
                    DefaultSlabThickness = OptionalMetres(slab.Text), DefaultFootingDepth = OptionalMetres(footing.Text) };
            value.Validated();
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = owner.Details.Profile with { BuildingSetup = value } } });
            ShowBuildingSetup(selectedTab: buildings.SelectedIndex);
            ReportStatus("Building and levels saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Cancel", async () =>
        {
            if (!await CanLeave()) return;
            if (savedSetup is null) ShowDetails(owner.Details, editing: false);
            else ShowBuildingSetup(selectedTab: buildings.SelectedIndex);
        }), Action("Save building and levels", SaveEditor, true));

        void AddEditAction(StackPanel panel, string label, int tabIndex)
        {
            if (readOnly) return;
            panel.Children.Add(Actions(Action(label, async () =>
            {
                var warning = new ContentDialog
                {
                    XamlRoot = ShellRoot.XamlRoot,
                    Title = "Edit saved building levels?",
                    Content = "Changing the datum or levels can change measured quantities and estimate totals when an estimate is recalculated or rebuilt.",
                    PrimaryButtonText = "Edit levels", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                };
                if (await ShowDialogAsync(warning) == ContentDialogResult.Primary)
                    ShowBuildingSetup(editing: true, selectedTab: tabIndex);
            })));
        }

        TextBox Field(Panel panel, string label, string value)
        {
            var field = AddText(panel, label, value);
            field.TextChanged += (_, _) => dirty = true;
            return field;
        }

        void AddBuilding(BuildingLevels building)
        {
            var panel = WorkspaceSection("Floor setup");
            var rows = WorkspaceSection("Level details");
            var levelTabs = WorkspaceTabs("Floor setup and level details",
                ("Floor setup", SectionLayout(panel)), ("Level details", SectionLayout(rows)));
            var fallback = $"Building {buildings.TabItems.Count}";
            var tab = new TabViewItem { Header = string.IsNullOrWhiteSpace(building.Name) ? fallback : building.Name,
                Content = levelTabs, IsClosable = false };
            buildings.TabItems.Add(tab);
            var name = Field(panel, "Building name", building.Name);
            name.TextChanged += (_, _) => tab.Header = string.IsNullOrWhiteSpace(name.Text) ? fallback : name.Text.Trim();
            var savedPlinth = (setup.DatumLevels?.Plinth ?? setup.Datum) - setup.Datum;
            var counts = FormFields(panel);
            var above = Field(counts, "Floors above plinth", building.Levels.Count(level =>
                level.LevelNumber is not null && !level.IsDatumMarker && level.ElevationOrOffset > savedPlinth).ToString(CultureInfo.CurrentCulture));
            var below = Field(counts, "Floors below plinth", building.Levels.Count(level =>
                level.LevelNumber is not null && !level.IsDatumMarker && level.ElevationOrOffset < savedPlinth).ToString(CultureInfo.CurrentCulture));
            var appliedAbove = LevelCount(above.Text);
            var appliedBelow = LevelCount(below.Text);
            var levelOrigin = setup.Datum;
            var uniform = new CheckBox { Content = "All floors have the same heights", IsChecked = true };
            panel.Children.Add(uniform);
            var shared = FormFields(panel);
            var sharedHeight = Field(shared, "Finished floor to finished floor (m)", "");
            var sharedLintel = Field(shared, "Lintel height above finished floor (m)", Format(setup.DefaultLintelHeight));
            var individual = new StackPanel { Spacing = WorkspaceSpacing.Related, Visibility = Microsoft.UI.Xaml.Visibility.Collapsed };
            panel.Children.Add(individual);
            var steps = new List<(TextBox Height, TextBox Lintel)>();
            (int Above, int Below) preparedCounts = (-1, -1);
            var plinthLintel = Field(individual, "Plinth lintel height above finished floor (m)", Format(setup.DefaultLintelHeight));
            var perFloor = new StackPanel { Spacing = WorkspaceSpacing.Related };
            individual.Children.Add(Action("Set individual floor heights", () =>
            {
                var upper = LevelCount(above.Text);
                var lower = LevelCount(below.Text);
                var previous = steps.ToArray();
                perFloor.Children.Clear();
                steps.Clear();
                for (var index = 0; index < upper + lower; index++)
                {
                    var caption = index < upper ? $"Floor {index + 1} above plinth" : $"Floor {index - upper + 1} below plinth";
                    var priorIndex = index < upper
                        ? (index < preparedCounts.Above ? index : -1)
                        : preparedCounts.Above + index - upper;
                    var prior = priorIndex >= 0 && priorIndex < previous.Length ? previous[priorIndex] : default;
                    var pair = FormFields(perFloor);
                    steps.Add((Field(pair, $"{caption} · FFL to FFL (m)", prior.Height?.Text ?? sharedHeight.Text),
                        Field(pair, $"{caption} · Lintel height (m)", prior.Lintel?.Text ?? sharedLintel.Text)));
                }
                preparedCounts = (upper, lower);
                return Task.CompletedTask;
            }));
            individual.Children.Add(perFloor);
            uniform.Checked += (_, _) => ShowHeightMode();
            uniform.Unchecked += (_, _) => ShowHeightMode();
            void ShowHeightMode()
            {
                shared.Visibility = uniform.IsChecked == true ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
                individual.Visibility = uniform.IsChecked == true ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
            }
            var levelList = new StackPanel { Spacing = WorkspaceSpacing.Section };
            var fields = new List<LevelFields>();
            var savedLevels = building.Resolve(setup.Datum);
            foreach (var level in building.Levels) AddLevel(level);
            panel.Children.Add(Actions(Action("Generate levels", () =>
            {
                var upper = LevelCount(above.Text);
                var lower = LevelCount(below.Text);
                var same = uniform.IsChecked == true;
                if (!same && (upper, lower) != preparedCounts)
                    throw new ArgumentException("Select Set individual floor heights after changing the floor counts.");
                var offset = (datumChoice.SelectedItem as DatumChoice)?.Reference is not null
                    ? Metres(offsets[ProjectDatumReference.Plinth].Text) : 0;
                var commonLintel = same ? OptionalMetres(sharedLintel.Text) : OptionalMetres(plinthLintel.Text);
                var commonHeight = same && upper + lower > 0 ? Metres(sharedHeight.Text) : 0;
                var heights = same ? Enumerable.Repeat((commonHeight, commonLintel), upper + lower).ToArray() :
                    steps.Select(step => (Metres(step.Height.Text), OptionalMetres(step.Lintel.Text))).ToArray();
                var generated = BuildingLevels.GenerateFromPlinth(offset, commonLintel,
                    heights.Take(upper).ToArray(), heights.Skip(upper).ToArray());
                var old = fields.Where(field => field.Level.LevelNumber is not null).ToArray();
                var used = new HashSet<string>(StringComparer.Ordinal);
                var newOrigin = (datumChoice.SelectedItem as DatumChoice)?.Reference is not null ? origin : Metres(legacy!.Text);
                var matches = new Dictionary<int, LevelFields>();
                if (newOrigin != levelOrigin)
                    foreach (var next in generated)
                    {
                        var match = old.FirstOrDefault(field => !field.Level.IsDatumMarker &&
                            TryMetres(field.Offset.Text, out var prior) && levelOrigin + prior == newOrigin + next.Offset &&
                            used.Add(field.Level.Id));
                        if (match is not null) matches.Add(next.Number, match);
                    }
                var replacements = generated.Select(level =>
                {
                    var prior = matches.GetValueOrDefault(level.Number) ??
                        old.FirstOrDefault(field => field.Level.LevelNumber == level.Number && used.Add(field.Level.Id));
                    return new BuildingLevel(prior?.Level.Id ?? Guid.NewGuid().ToString("N"), $"LVL {level.Number}", level.Offset, null)
                        { LevelNumber = level.Number, LintelHeight = level.LintelHeight, IsDatumMarker = level.IsDatumMarker };
                }).ToArray();
                var protectedIds = ReferencedLevels(building.Id);
                protectedIds.UnionWith(fields.Select(field => (field.Reference?.SelectedItem as LevelReference)?.Id).OfType<string>());
                if (old.Any(field => !used.Contains(field.Level.Id) && protectedIds.Contains(field.Level.Id)))
                    throw new ArgumentException("A level outside the requested range is still used by existing project records.");
                fields.RemoveAll(field => field.Level.LevelNumber is not null);
                foreach (var level in replacements) AddLevel(level);
                appliedAbove = upper;
                appliedBelow = lower;
                levelOrigin = newOrigin;
                ArrangeLevels();
                levelTabs.SelectedIndex = 1;
                dirty = true;
                return Task.CompletedTask;
            })));
            rows.Children.Add(Action("Add custom level", () =>
            {
                AddLevel(new BuildingLevel(Guid.NewGuid().ToString("N"), "", 0, null));
                ArrangeLevels();
                dirty = true;
                return Task.CompletedTask;
            }));
            rows.Children.Add(levelList);
            ArrangeLevels();
            readBuildings.Add(() =>
            {
                if (appliedAbove != LevelCount(above.Text) || appliedBelow != LevelCount(below.Text))
                    throw new ArgumentException($"Generate numbered levels for {name.Text.Trim()} before saving changed counts.");
                return new BuildingLevels(building.Id, name.Text.Trim(), Ordered().Select(field => field.Level with
                {
                    Name = field.Name?.Text.Trim() ?? field.Level.Name,
                    ElevationOrOffset = Metres(field.Offset.Text),
                    ReferenceLevelId = (field.Reference?.SelectedItem as LevelReference)?.Id,
                    LintelHeight = OptionalMetres(field.Lintel.Text)
                }).ToArray());
            });

            IEnumerable<LevelFields> Ordered() => fields.OrderBy(field => field.Level.LevelNumber is null)
                .ThenBy(field => field.Level.LevelNumber);

            void ArrangeLevels()
            {
                levelList.Children.Clear();
                var options = new List<LevelReference> { new(null, "Project datum") };
                foreach (var field in Ordered())
                {
                    if (field.Reference is { } reference)
                    {
                        var prior = reference.ItemsSource is null ? field.Level.ReferenceLevelId : (reference.SelectedItem as LevelReference)?.Id;
                        reference.ItemsSource = options.ToArray();
                        reference.SelectedItem = options.FirstOrDefault(option => option.Id == prior);
                    }
                    var label = field.Name?.Text.Trim() ?? field.Level.Name;
                    options.Add(new(field.Level.Id, string.IsNullOrEmpty(label) ? "Unnamed custom level" : label));
                    levelList.Children.Add(field.Content);
                }
            }

            void AddLevel(BuildingLevel level)
            {
                var levelFields = WorkspaceSection(level.LevelNumber is not null ? level.Name : "Custom level");
                var levelName = level.LevelNumber is null ? Field(levelFields, "Level name", level.Name) : null;
                var pair = FormFields(levelFields);
                var elevation = Field(pair, level.LevelNumber is null ? "Elevation offset (m)" : $"{level.Name} offset from datum (m)",
                    Format(level.ElevationOrOffset));
                elevation.IsReadOnly = level.LevelNumber == 0;
                var lintelField = Field(pair, "Lintel height override above finished floor (m)", Format(level.LintelHeight));
                if (savedLevels.TryGetValue(level.Id, out var saved))
                    levelFields.Children.Add(Label($"Saved elevation · {ElevationText(saved, setup.Datum)}"));
                ComboBox? reference = null;
                if (level.LevelNumber is null)
                {
                    reference = new ComboBox { Header = "Reference elevation", DisplayMemberPath = nameof(LevelReference.Label) };
                    reference.SelectionChanged += (_, _) => dirty = true;
                    levelFields.Children.Add(reference);
                }
                fields.Add(new(level, levelFields, levelName, elevation, reference, lintelField));
            }
        }

        HashSet<string> ReferencedLevels(string buildingId)
        {
            var profile = owner.Details.Profile;
            return (profile.MeasuredElements ?? []).Where(item => item.BuildingId == buildingId)
                .SelectMany(item => new[] { item.BaseLevelId, item.TopLevelId }).OfType<string>()
                .Concat((profile.RoomFinishes ?? []).Where(item => item.BuildingId == buildingId).Select(item => item.LevelId))
                .Concat((profile.ElementSetup?.SpecificationOverrides ?? []).Where(item => item.BuildingId == buildingId)
                    .Select(item => item.LevelId).OfType<string>()).ToHashSet(StringComparer.Ordinal);
        }

        static int LevelCount(string value) => int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var count) && count <= 100
            ? count : throw new ArgumentException("Enter a whole number from 0 to 100 for each level count.");

        static bool TryMetres(string value, out decimal metres) => decimal.TryParse(value.Trim(),
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out metres);
        static decimal Metres(string value) => TryMetres(value, out var metres)
            ? metres : throw new ArgumentException("Enter a signed decimal elevation or offset in metres.");
        static decimal? OptionalMetres(string value) => string.IsNullOrWhiteSpace(value) ? null : Metres(value);
        static string Format(decimal? value) => value?.ToString(CultureInfo.CurrentCulture) ?? "";
        static string ElevationText(decimal elevation, decimal reference) =>
            $"{elevation:0.00} m surveyed · {elevation - reference:+0.00;-0.00;±0.00} m from datum";
    }

    private static Grid LevelLine(string name, decimal offset, bool isDatum, decimal? lintel = null)
    {
        var row = new Grid { ColumnSpacing = WorkspaceSpacing.Gutter };
        row.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var level = Label(isDatum ? $"{name} · Datum" : name);
        if (isDatum) level.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
        var details = new StackPanel { Spacing = WorkspaceSpacing.Micro, Children = { level } };
        if (lintel is { } height) details.Children.Add(Label($"Lintel +{height:0.00} m above floor"));
        var line = WorkspaceDivider();
        line.VerticalAlignment = VerticalAlignment.Center;
        if (isDatum) line.BorderThickness = new Thickness(0, 0, 0, 2);
        Grid.SetColumn(line, 1);
        var value = Label($"{offset:+0.00;-0.00;0.00} m");
        value.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(value, 2);
        row.Children.Add(details);
        row.Children.Add(line);
        row.Children.Add(value);
        return row;
    }
}
