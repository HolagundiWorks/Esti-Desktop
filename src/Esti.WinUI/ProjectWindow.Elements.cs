using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record FamilySpecification(string? SourceId, string Label);

    private static ElementCatalogue ReadElementCatalogue() =>
        ElementCatalogueReader.Read(Path.Combine(AppContext.BaseDirectory, "Catalogues", "esti-elements-v1.json"));

    private void ShowElements()
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var page = Show("elements", "Element families", ProjectBreadcrumbs());
        var catalogue = ReadElementCatalogue();
        var profile = owner.Details.Profile;
        var existing = profile.ElementSetup;
        if (existing is not null && (existing.CatalogueId != catalogue.Id || existing.CatalogueVersion != catalogue.Version ||
            existing.Families.Any(selection => catalogue.Families.All(family => family.Id != selection.FamilyId))))
        {
            page.Children.Add(Label("This project requires a different element catalogue. Its saved configuration is retained."));
            return;
        }
        page.Children.Add(Label($"Catalogue · {catalogue.Id} v{catalogue.Version}"));
        page.Children.Add(Label("Choose the building elements in scope and save the list. Then configure specifications for each enabled family."));
        var previous = (existing?.Families ?? []).ToDictionary(family => family.FamilyId, StringComparer.Ordinal);
        var measuredCounts = (profile.MeasuredElements ?? []).CountBy(element => element.FamilyId).ToDictionary();
        var readFamilies = new List<Func<FamilySelection>>();
        var dirty = false;
        var groups = new List<(string Header, UIElement Content)>();
        foreach (var group in catalogue.Families.GroupBy(family => family.Group))
        {
            var cards = new List<Border>();
            foreach (var family in group)
            {
                previous.TryGetValue(family.Id, out var saved);
                var enabled = new CheckBox { Content = family.Name, IsChecked = saved?.Enabled ?? false, IsEnabled = !readOnly };
                var status = Label("");
                var specifications = Action($"{family.Name} specifications", async () =>
                {
                    if (await CanLeave()) ShowFamilySpecifications(catalogue, family);
                });
                void Refresh()
                {
                    specifications.IsEnabled = saved?.Enabled == true && enabled.IsChecked == true;
                    status.Text = enabled.IsChecked != true ? "Not applicable"
                        : saved?.Enabled != true ? "Save element families to set specifications."
                        : $"{measuredCounts.GetValueOrDefault(family.Id)} measured · " +
                            (saved.AllowedSpecificationSourceIds is { Count: > 0 } allowed ? $"{allowed.Count} specification choices." : "Select specification choices.");
                }
                Refresh();
                enabled.Checked += (_, _) => { dirty = true; Refresh(); };
                enabled.Unchecked += (_, _) => { dirty = true; Refresh(); };
                var body = DetailCard(family.Name, out var card);
                enabled.Content = "Include in project";
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabled, $"Include {family.Name} in project");
                body.Children.Add(enabled);
                body.Children.Add(specifications);
                body.Children.Add(status);
                cards.Add(card);
                readFamilies.Add(() => (saved ?? new FamilySelection(family.Id, false, null) { AllowedSpecificationSourceIds = [] })
                    with { Enabled = enabled.IsChecked == true });
            }
            groups.Add((group.Key, CardLayout([.. cards])));
        }
        page.Children.Add(WorkspaceTabs("Element family groups", [.. groups]));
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

    private void ShowFamilySpecifications(ElementCatalogue catalogue, ElementFamily family)
    {
        if (project is not { } owner || projectPath is not { } path ||
            owner.Details.Profile.ElementSetup is not { } setup ||
            setup.Families.FirstOrDefault(item => item.FamilyId == family.Id && item.Enabled) is not { } saved) return;
        var profile = owner.Details.Profile;
        var page = Show("elements", $"{family.Name} · Specifications", ProjectBreadcrumbs());
        var existing = (saved.AllowedSpecificationSourceIds ??
            (saved.SpecificationSourceId is { } id ? [id] : Array.Empty<string>())).ToHashSet(StringComparer.Ordinal);
        var choices = (profile.Specifications ?? []).Select(item =>
            new FamilySpecification(item.SourceId, $"{item.Code} · {item.Specification}")).ToList();
        foreach (var missing in existing.Where(id => choices.All(item => item.SourceId != id)).ToArray())
            choices.Add(new(missing, $"Saved specification unavailable · {missing}"));

        page.Children.Add(Label("Select the specifications available for this family. Set the default here and assign different choices by building or level."));
        var list = new ListView { Header = "Available specifications for this family", ItemsSource = choices,
            DisplayMemberPath = nameof(FamilySpecification.Label), SelectionMode = ListViewSelectionMode.Multiple, MaxHeight = 350,
            IsEnabled = !readOnly };
        foreach (var choice in choices.Where(item => existing.Contains(item.SourceId!)))
            list.SelectedItems.Add(choice);
        var defaultPicker = new ComboBox { Header = "Default specification", DisplayMemberPath = nameof(FamilySpecification.Label),
            IsEnabled = !readOnly };
        var unassigned = new FamilySpecification(null, "No project default");
        void SetDefaults(string? sourceId)
        {
            var options = list.SelectedItems.Cast<FamilySpecification>().Prepend(unassigned).ToArray();
            defaultPicker.ItemsSource = options;
            defaultPicker.SelectedItem = options.FirstOrDefault(item => item.SourceId == sourceId) ?? unassigned;
        }
        SetDefaults(saved.SpecificationSourceId);
        list.SelectionChanged += (_, _) => SetDefaults((defaultPicker.SelectedItem as FamilySpecification)?.SourceId);
        page.Children.Add(list);
        page.Children.Add(defaultPicker);
        if (choices.Count == 0) page.Children.Add(Label("Add work items to Project specifications before assigning them to an element family."));
        if (!readOnly)
        {
            string[] Selected() => list.SelectedItems.Cast<FamilySpecification>().Select(item => item.SourceId!).ToArray();
            string? Default() => (defaultPicker.SelectedItem as FamilySpecification)?.SourceId;
            hasPendingEdit = () => !existing.SetEquals(Selected()) || Default() != saved.SpecificationSourceId;
            SaveEditor = () =>
            {
                var updated = saved with { AllowedSpecificationSourceIds = Selected(), SpecificationSourceId = Default() };
                project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with
                    { ElementSetup = setup with { Families = setup.Families.Select(item => item == saved ? updated : item).ToArray() } } } });
                ShowFamilySpecifications(catalogue, family);
                ReportStatus("Family specifications saved.");
                return Task.CompletedTask;
            };
            page.Children.Add(Action("Save family specifications", SaveEditor, true));
        }
        if (profile.BuildingSetup?.Buildings.Count > 0)
            page.Children.Add(Action("Assign by building or level", async () =>
            {
                if (await CanLeave()) ShowSpecificationOverrides(catalogue, selectedFamilyId: family.Id);
            }));
        page.Children.Add(Action("Back to element families", async () => { if (await CanLeave()) ShowElements(); }));
    }
}
