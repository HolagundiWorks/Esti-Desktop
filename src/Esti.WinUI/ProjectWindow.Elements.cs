using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record FamilySpecification(string? SourceId, string Label);

    private void ShowElements()
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var page = Show("elements", "Element families", ProjectBreadcrumbs());
        var catalogue = ElementCatalogueReader.Read(Path.Combine(AppContext.BaseDirectory, "Catalogues", "esti-elements-v1.json"));
        var profile = owner.Details.Profile;
        var existing = profile.ElementSetup;
        if (existing is not null && (existing.CatalogueId != catalogue.Id || existing.CatalogueVersion != catalogue.Version ||
            existing.Families.Any(selection => catalogue.Families.All(family => family.Id != selection.FamilyId))))
        {
            page.Children.Add(Label("This project requires a different element catalogue. Its saved configuration is retained."));
            return;
        }
        page.Children.Add(Label($"Catalogue · {catalogue.Id} v{catalogue.Version}"));
        page.Children.Add(Label("Choose applicable families and assign project specifications. Enabled families still need measurements."));
        if (existing?.Families.Any(family => family.FamilyId == "finishes" && family.Enabled) == true ||
            profile.RoomFinishes is { Count: > 0 })
            page.Children.Add(Action("Room finish schedule", async () =>
            {
                if (await CanLeave()) ShowRoomFinishes();
            }));
        if (existing is not null && profile.BuildingSetup?.Buildings.Count > 0)
            page.Children.Add(Action("Measured elements", async () =>
            {
                if (await CanLeave()) ShowMeasuredElements();
            }));
        if (existing is not null && profile.BuildingSetup?.Buildings.Count > 0)
            page.Children.Add(Action("Building and level specifications", async () =>
            {
                if (await CanLeave()) ShowSpecificationOverrides(catalogue);
            }));
        var specifications = (profile.Specifications ?? []).Select(specification =>
            new FamilySpecification(specification.SourceId, $"{specification.Code} · {specification.Specification}")).ToArray();
        var previous = (existing?.Families ?? []).ToDictionary(family => family.FamilyId, StringComparer.Ordinal);
        var measuredCounts = (profile.MeasuredElements ?? []).CountBy(element => element.FamilyId).ToDictionary();
        var readFamilies = new List<Func<FamilySelection>>();
        var dirty = false;
        foreach (var group in catalogue.Families.GroupBy(family => family.Group))
        {
            page.Children.Add(SectionHeading(group.Key));
            foreach (var family in group)
            {
                previous.TryGetValue(family.Id, out var saved);
                var enabled = new CheckBox { Content = family.Name, IsChecked = saved?.Enabled ?? false, IsEnabled = !readOnly };
                var unassigned = new FamilySpecification(null, "Unassigned");
                var choices = specifications.Prepend(unassigned).ToList();
                var selected = choices.FirstOrDefault(choice => choice.SourceId == saved?.SpecificationSourceId);
                if (selected is null)
                {
                    selected = new FamilySpecification(saved?.SpecificationSourceId, "Saved specification unavailable");
                    choices.Add(selected);
                }
                var specification = new ComboBox { Header = $"{family.Name} specification", ItemsSource = choices,
                    DisplayMemberPath = "Label", SelectedItem = selected };
                var status = Label("");
                void Refresh()
                {
                    specification.IsEnabled = !readOnly && enabled.IsChecked == true;
                    status.Text = enabled.IsChecked != true ? "Not applicable"
                        : specification.SelectedItem is FamilySpecification { SourceId: { } id } &&
                            specifications.Any(choice => choice.SourceId == id)
                            ? measuredCounts.TryGetValue(family.Id, out var count)
                                ? $"{count} measured · Review quantities."
                                : "Not started · Enter measurements when available."
                            : "Incomplete · Select a project specification.";
                }
                Refresh();
                enabled.Checked += (_, _) => { dirty = true; Refresh(); };
                enabled.Unchecked += (_, _) => { dirty = true; Refresh(); };
                specification.SelectionChanged += (_, _) => { dirty = true; Refresh(); };
                page.Children.Add(new StackPanel { Spacing = 4, Children = { enabled, specification, status } });
                readFamilies.Add(() => new FamilySelection(family.Id, enabled.IsChecked == true,
                    (specification.SelectedItem as FamilySpecification)?.SourceId));
            }
        }
        if (readOnly) return;
        hasPendingEdit = () => dirty;
        SaveEditor = () =>
        {
            var setup = new ElementSetup(catalogue.Id, catalogue.Version, readFamilies.Select(read => read()).ToArray())
                { SpecificationOverrides = existing?.SpecificationOverrides };
            project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with { ElementSetup = setup } } });
            ShowElements();
            ReportStatus("Element families saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Action("Save element families", SaveEditor, true));
    }
}
