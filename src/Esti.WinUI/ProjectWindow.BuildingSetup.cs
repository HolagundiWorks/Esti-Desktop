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
        page.Children.Add(Action("Open element families", async () =>
        {
            if (await CanLeave()) ShowElements();
        }));
        if (readOnly)
        {
            page.Children.Add(Label($"Project datum · {setup.Datum} m"));
            foreach (var building in setup.Buildings)
            {
                page.Children.Add(SectionHeading(building.Name));
                var heights = building.Resolve(setup.Datum);
                foreach (var level in building.Levels) page.Children.Add(Label($"{level.Name} · {heights[level.Id]} m"));
            }
            return;
        }

        page.Children.Add(Label("Enter signed elevations in metres. Offsets can refer to the project datum or an earlier level in the building."));
        var dirty = false;
        var datum = Field(page, "Project datum (m)", setup.Datum.ToString(CultureInfo.CurrentCulture));
        var buildings = new StackPanel { Spacing = 12 };
        page.Children.Add(buildings);
        var readBuildings = new List<Func<BuildingLevels>>();
        foreach (var building in setup.Buildings) AddBuilding(building);
        page.Children.Add(Actions(Action("Add building", () =>
        {
            AddBuilding(new BuildingLevels(Guid.NewGuid().ToString("N"), "", []));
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
            var panel = new StackPanel { Spacing = 8 };
            buildings.Children.Add(panel);
            var name = Field(panel, "Building name", building.Name);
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
                var levelName = Field(rows, $"Level {number} name", level.Name);
                var elevation = Field(rows, "Elevation or offset (m)", level.ElevationOrOffset.ToString(CultureInfo.CurrentCulture));
                if (savedLevels.TryGetValue(level.Id, out var saved))
                    rows.Children.Add(Label($"Saved elevation · {saved} m"));
                var reference = new ComboBox { Header = "Reference elevation", ItemsSource = references.ToArray(),
                    DisplayMemberPath = "Label", SelectedItem = references.FirstOrDefault(option => option.Id == level.ReferenceLevelId) };
                rows.Children.Add(reference);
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
