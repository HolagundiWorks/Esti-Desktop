using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record LevelReference(string? Id, string Label);
    private sealed record DatumChoice(ProjectDatumReference? Reference, string Label);
    private sealed record LevelFields(BuildingLevel Level, Border Card, TextBox? Name, TextBox Offset,
        ComboBox? Reference, TextBox Lintel);

    private static readonly DatumChoice[] NamedDatums =
    [
        new(ProjectDatumReference.NaturalGround, "Natural Ground Level"),
        new(ProjectDatumReference.Road, "Road Level"),
        new(ProjectDatumReference.Plinth, "Plinth Level")
    ];

    private void ShowBuildingSetup()
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var setup = owner.Details.Profile.BuildingSetup ?? new BuildingSetup(0, []);
        var page = Show("levels", "Building and levels", ProjectBreadcrumbs());
        var datumPanel = DetailCard("Elevation reference", out var datumCard);
        var buildings = WorkspaceTabs("Building and level sections", ("Project datum", CardLayout(datumCard)));
        page.Children.Add(buildings);
        if (readOnly)
        {
            datumPanel.Children.Add(SummaryRow("LVL 0 · ±0.00", setup.DatumLevels is { } datumLevels
                ? NamedDatums.Single(choice => choice.Reference == datumLevels.Reference).Label : $"{setup.Datum} m survey elevation"));
            if (setup.DatumLevels is { } savedDatum)
                foreach (var choice in NamedDatums)
                {
                    var absolute = savedDatum.Elevation(choice.Reference!.Value);
                    datumPanel.Children.Add(SummaryRow(choice.Label, ElevationText(absolute, setup.Datum)));
                }
            if (setup.DefaultLintelHeight is { } defaultHeight)
                datumPanel.Children.Add(SummaryRow("Default lintel height", $"{defaultHeight} m above finished floor"));
            foreach (var building in setup.Buildings)
            {
                var heights = building.Resolve(setup.Datum);
                var levelPanel = DetailCard("Levels", out var levelsCard);
                foreach (var level in building.Levels)
                {
                    var height = heights[level.Id];
                    var lintelText = (level.LintelHeight ?? setup.DefaultLintelHeight) is { } above
                        ? $" · Lintel {above} m above floor ({height + above} m surveyed)" : "";
                    levelPanel.Children.Add(SummaryRow(level.Name, ElevationText(height, setup.Datum) + lintelText));
                }
                buildings.TabItems.Add(new TabViewItem { Header = building.Name, Content = CardLayout(levelsCard), IsClosable = false });
            }
            return;
        }

        datumPanel.Children.Add(Label("Enter all three survey elevations in metres using the same benchmark. The selected reference is LVL 0 (±0.00)."));
        var dirty = false;
        var datumChoices = setup.DatumLevels is null && owner.Details.Profile.BuildingSetup is not null
            ? NamedDatums.Append(new DatumChoice(null, "Existing numeric datum")).ToArray() : NamedDatums;
        var datumChoice = new ComboBox { Header = "Datum reference for LVL 0", ItemsSource = datumChoices,
            DisplayMemberPath = nameof(DatumChoice.Label),
            SelectedItem = datumChoices.FirstOrDefault(choice => choice.Reference == setup.DatumLevels?.Reference) };
        datumPanel.Children.Add(datumChoice);
        var natural = Field(datumPanel, "Natural Ground Level (m surveyed)", Format(setup.DatumLevels?.NaturalGround));
        var road = Field(datumPanel, "Road Level (m surveyed)", Format(setup.DatumLevels?.Road));
        var plinth = Field(datumPanel, "Plinth Level (m surveyed)", Format(setup.DatumLevels?.Plinth));
        var legacy = datumChoices.Any(choice => choice.Reference is null) ? Field(datumPanel, "Existing numeric datum (m)", Format(setup.Datum)) : null;
        var lintel = Field(datumPanel, "Default lintel height above finished floor (m)", Format(setup.DefaultLintelHeight));
        datumPanel.Children.Add(Label("Numbered levels use signed offsets from LVL 0. Changing the datum moves their survey elevations by the same amount."));
        var preview = Label("");
        datumPanel.Children.Add(preview);
        void PreviewDatum()
        {
            var reference = (datumChoice.SelectedItem as DatumChoice)?.Reference;
            if (legacy is not null)
                legacy.Visibility = reference is null ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
            if (reference is not { } selected || !TryMetres(natural.Text, out var ngl) ||
                !TryMetres(road.Text, out var roadHeight) || !TryMetres(plinth.Text, out var plinthHeight))
            {
                preview.Text = "";
                return;
            }
            var references = new ProjectDatumLevels(selected, ngl, roadHeight, plinthHeight);
            preview.Text = string.Join(Environment.NewLine, NamedDatums.Select(choice =>
                $"{choice.Label} · {ElevationText(references.Elevation(choice.Reference!.Value), references.Datum)}"));
        }
        datumChoice.SelectionChanged += (_, _) => { dirty = true; PreviewDatum(); };
        foreach (var box in new[] { natural, road, plinth }) box.TextChanged += (_, _) => PreviewDatum();
        PreviewDatum();
        var readBuildings = new List<Func<BuildingLevels>>();
        foreach (var building in setup.Buildings) AddBuilding(building);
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
                ? new ProjectDatumLevels(reference, Metres(natural.Text), Metres(road.Text), Metres(plinth.Text)) : null;
            var value = new BuildingSetup(references?.Datum ?? Metres(legacy!.Text), readBuildings.Select(read => read()).ToArray())
                { DatumLevels = references, DefaultLintelHeight = OptionalMetres(lintel.Text) };
            value.Validated();
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = owner.Details.Profile with { BuildingSetup = value } } });
            ShowBuildingSetup();
            ReportStatus("Building and levels saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Save building and levels", SaveEditor, true));

        TextBox Field(StackPanel panel, string label, string value)
        {
            var field = AddText(panel, label, value);
            field.TextChanged += (_, _) => dirty = true;
            return field;
        }

        void AddBuilding(BuildingLevels building)
        {
            var panel = DetailCard("Building and levels", out var card);
            var fallback = $"Building {buildings.TabItems.Count}";
            var tab = new TabViewItem { Header = string.IsNullOrWhiteSpace(building.Name) ? fallback : building.Name,
                Content = CardLayout(card), IsClosable = false };
            buildings.TabItems.Add(tab);
            var name = Field(panel, "Building name", building.Name);
            name.TextChanged += (_, _) => tab.Header = string.IsNullOrWhiteSpace(name.Text) ? fallback : name.Text.Trim();
            var above = Field(panel, "Number of levels above LVL 0", building.Levels.Count(level => level.LevelNumber is > 0).ToString(CultureInfo.CurrentCulture));
            var below = Field(panel, "Number of levels below LVL 0", building.Levels.Count(level => level.LevelNumber is < 0).ToString(CultureInfo.CurrentCulture));
            var rows = new StackPanel { Spacing = 8 };
            var fields = new List<LevelFields>();
            var savedLevels = building.Resolve(setup.Datum);
            foreach (var level in building.Levels) AddLevel(level);
            panel.Children.Add(Actions(Action("Generate numbered levels", () =>
            {
                var highest = LevelCount(above.Text);
                var lowest = -LevelCount(below.Text);
                var removed = fields.Where(field => field.Level.LevelNumber is { } index && (index < lowest || index > highest)).ToArray();
                var protectedIds = ReferencedLevels(building.Id);
                protectedIds.UnionWith(fields.Select(field => (field.Reference?.SelectedItem as LevelReference)?.Id).OfType<string>());
                if (removed.Any(field => protectedIds.Contains(field.Level.Id)))
                    throw new ArgumentException("A level outside the requested range is still used by existing project records.");
                foreach (var field in removed) fields.Remove(field);
                var existing = fields.Where(field => field.Level.LevelNumber.HasValue)
                    .Select(field => field.Level.LevelNumber!.Value).ToHashSet();
                foreach (var number in Enumerable.Range(lowest, highest - lowest + 1).Where(number => !existing.Contains(number)))
                    AddLevel(new BuildingLevel(Guid.NewGuid().ToString("N"), $"LVL {number}", 0, null)
                        { LevelNumber = number }, blankOffset: number != 0);
                ArrangeLevels();
                dirty = true;
                return Task.CompletedTask;
            }), Action("Add custom level", () =>
            {
                AddLevel(new BuildingLevel(Guid.NewGuid().ToString("N"), "", 0, null));
                ArrangeLevels();
                dirty = true;
                return Task.CompletedTask;
            })));
            panel.Children.Add(rows);
            ArrangeLevels();
            readBuildings.Add(() =>
            {
                if (fields.Count(field => field.Level.LevelNumber is > 0) != LevelCount(above.Text) ||
                    fields.Count(field => field.Level.LevelNumber is < 0) != LevelCount(below.Text))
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
                rows.Children.Clear();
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
                    rows.Children.Add(field.Card);
                }
            }

            void AddLevel(BuildingLevel level, bool blankOffset = false)
            {
                var levelFields = DetailCard(level.LevelNumber is not null ? level.Name : "Custom level", out var levelCard);
                var levelName = level.LevelNumber is null ? Field(levelFields, "Level name", level.Name) : null;
                var elevation = Field(levelFields, level.LevelNumber is null ? "Elevation offset (m)" : $"{level.Name} offset from datum (m)",
                    blankOffset ? "" : Format(level.ElevationOrOffset));
                elevation.IsReadOnly = level.LevelNumber == 0;
                if (savedLevels.TryGetValue(level.Id, out var saved))
                    levelFields.Children.Add(Label($"Saved elevation · {ElevationText(saved, setup.Datum)}"));
                ComboBox? reference = null;
                if (level.LevelNumber is null)
                {
                    reference = new ComboBox { Header = "Reference elevation", DisplayMemberPath = nameof(LevelReference.Label) };
                    reference.SelectionChanged += (_, _) => dirty = true;
                    levelFields.Children.Add(reference);
                }
                var lintelField = Field(levelFields, "Lintel height override above finished floor (m)", Format(level.LintelHeight));
                fields.Add(new(level, levelCard, levelName, elevation, reference, lintelField));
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
}
