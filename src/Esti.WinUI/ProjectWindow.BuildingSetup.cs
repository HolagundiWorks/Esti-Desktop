using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record LevelReference(string? Id, string Label);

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
            datumPanel.Children.Add(SummaryRow("Project datum", $"{setup.Datum} m"));
            foreach (var building in setup.Buildings)
            {
                var heights = building.Resolve(setup.Datum);
                var levelPanel = DetailCard("Levels", out var levelsCard);
                foreach (var level in building.Levels) levelPanel.Children.Add(SummaryRow(level.Name, $"{heights[level.Id]} m"));
                buildings.TabItems.Add(new TabViewItem { Header = building.Name, Content = CardLayout(levelsCard), IsClosable = false });
            }
            return;
        }

        datumPanel.Children.Add(Label("Enter signed elevations in metres. Offsets can refer to the project datum or an earlier level in the building."));
        var dirty = false;
        var datum = Field(datumPanel, "Project datum (m)", setup.Datum.ToString(CultureInfo.CurrentCulture));
        var readBuildings = new List<Func<BuildingLevels>>();
        foreach (var building in setup.Buildings) AddBuilding(building);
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
            var value = new BuildingSetup(Metres(datum.Text), readBuildings.Select(read => read()).ToArray()).Validated();
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = owner.Details.Profile with { BuildingSetup = value } } });
            ShowBuildingSetup();
            ReportStatus("Building and levels saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Action("Save building and levels", SaveEditor, true));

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
            var rows = new StackPanel { Spacing = 8 };
            panel.Children.Add(rows);
            var references = new List<LevelReference> { new(null, "Project datum") };
            var readLevels = new List<Func<BuildingLevel>>();
            var savedLevels = building.Resolve(setup.Datum);
            foreach (var level in building.Levels) AddLevel(level);
            panel.Children.Add(Actions(Action("Add level", () =>
            {
                AddLevel(new BuildingLevel(Guid.NewGuid().ToString("N"), "", 0, null));
                dirty = true;
                return Task.CompletedTask;
            })));
            readBuildings.Add(() => new BuildingLevels(building.Id, name.Text.Trim(), readLevels.Select(read => read()).ToArray()));

            void AddLevel(BuildingLevel level)
            {
                var number = references.Count;
                var levelFields = DetailCard($"Level {number}", out var levelCard);
                rows.Children.Add(levelCard);
                var levelName = Field(levelFields, $"Level {number} name", level.Name);
                var elevation = Field(levelFields, "Elevation or offset (m)", level.ElevationOrOffset.ToString(CultureInfo.CurrentCulture));
                if (savedLevels.TryGetValue(level.Id, out var saved))
                    levelFields.Children.Add(Label($"Saved elevation · {saved} m"));
                var reference = new ComboBox { Header = "Reference elevation", ItemsSource = references.ToArray(),
                    DisplayMemberPath = "Label", SelectedItem = references.FirstOrDefault(option => option.Id == level.ReferenceLevelId) };
                levelFields.Children.Add(reference);
                reference.SelectionChanged += (_, _) => dirty = true;
                references.Add(new LevelReference(level.Id, string.IsNullOrEmpty(level.Name) ? $"Level {number}" : level.Name));
                readLevels.Add(() => new BuildingLevel(level.Id, levelName.Text.Trim(), Metres(elevation.Text),
                    (reference.SelectedItem as LevelReference)?.Id));
            }
        }

        static decimal Metres(string value) =>
            decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.CurrentCulture, out var metres)
                ? metres : throw new ArgumentException("Enter a signed decimal elevation or offset in metres.");
    }
}
