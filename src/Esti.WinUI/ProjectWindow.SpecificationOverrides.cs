using Esti.Domain;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record SpecificationLocation(string BuildingId, string? LevelId, string Label);
    private sealed record OverrideChoice(bool Inherit, string? SourceId, string Label);

    private void ShowSpecificationOverrides(ElementCatalogue catalogue,
        SpecificationLocation? selectedLocation = null, string? selectedFamilyId = null)
    {
        if (project is not { } owner || projectPath is not { } path ||
            owner.Details.Profile is not { BuildingSetup: { } buildings, ElementSetup: { } setup } profile)
            return;
        var page = Show("elements", "Building and level specifications", ProjectBreadcrumbs());
        var locations = buildings.Buildings.SelectMany(building =>
            building.Levels.Select(level => new SpecificationLocation(building.Id, level.Id, $"{building.Name} · {level.Name}"))
                .Prepend(new SpecificationLocation(building.Id, null, building.Name))).ToArray();
        var families = catalogue.Families.Where(family => setup.Families.Any(selection => selection.FamilyId == family.Id)).ToArray();
        if (locations.Length == 0 || families.Length == 0)
        {
            page.Children.Add(Label("Save at least one building and the element family configuration first."));
            return;
        }
        page.Children.Add(Label("Choose a building or level and an element family. Inherit uses its parent selection. Clear leaves the selected scope unassigned."));
        var locationPicker = new ComboBox { Header = "Building or level", ItemsSource = locations,
            DisplayMemberPath = nameof(SpecificationLocation.Label),
            SelectedItem = locations.FirstOrDefault(location => location == selectedLocation) ?? locations[0] };
        var familyPicker = new ComboBox { Header = "Element family", ItemsSource = families,
            DisplayMemberPath = nameof(ElementFamily.Name),
            SelectedItem = families.FirstOrDefault(family => family.Id == selectedFamilyId) ?? families[0] };
        var specificationPicker = new ComboBox { Header = "Specification override",
            DisplayMemberPath = nameof(OverrideChoice.Label), IsEnabled = !readOnly };
        var effectiveLabel = Label("");
        var applicability = Label("");
        page.Children.Add(locationPicker);
        page.Children.Add(familyPicker);
        page.Children.Add(specificationPicker);
        page.Children.Add(effectiveLabel);
        page.Children.Add(applicability);
        AutomationProperties.SetLiveSetting(effectiveLabel, AutomationLiveSetting.Polite);
        var original = (setup.SpecificationOverrides ?? []).ToDictionary(entry => (entry.FamilyId, entry.BuildingId, entry.LevelId));
        var draft = new Dictionary<(string FamilyId, string BuildingId, string? LevelId), FamilySpecificationOverride>(original);
        var inherit = new OverrideChoice(true, null, "Inherit from parent");
        var clear = new OverrideChoice(false, null, "Clear specification");
        var choices = (profile.Specifications ?? []).Select(item => new OverrideChoice(false, item.SourceId,
            $"{item.Code} · {item.Specification}")).Prepend(clear).Prepend(inherit).ToArray();
        var refreshing = false;

        (string FamilyId, string BuildingId, string? LevelId) Selection()
        {
            var location = (SpecificationLocation)locationPicker.SelectedItem;
            return (((ElementFamily)familyPicker.SelectedItem).Id, location.BuildingId, location.LevelId);
        }

        void ShowEffective()
        {
            var key = Selection();
            var effective = (setup with { SpecificationOverrides = draft.Values.ToArray() })
                .ResolveSpecification(key.FamilyId, key.BuildingId, key.LevelId);
            var text = effective.SourceId is null ? "Unassigned"
                : choices.FirstOrDefault(choice => choice.SourceId == effective.SourceId)?.Label ?? "Saved specification unavailable";
            effectiveLabel.Text = $"Effective specification · {text} · Source: {effective.Scope}";
            FrameworkElementAutomationPeer.CreatePeerForElement(effectiveLabel)
                ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            applicability.Text = setup.Families.Any(family => family.FamilyId == key.FamilyId && family.Enabled)
                ? "" : "This family is disabled. Its specification selection is retained.";
        }

        void Refresh()
        {
            refreshing = true;
            var key = Selection();
            var selected = !draft.TryGetValue(key, out var entry) ? inherit
                : choices.FirstOrDefault(choice => !choice.Inherit && choice.SourceId == entry.SourceId)
                    ?? new OverrideChoice(false, entry.SourceId, "Saved specification unavailable");
            specificationPicker.ItemsSource = choices.Contains(selected) ? choices : choices.Append(selected).ToArray();
            specificationPicker.SelectedItem = selected;
            refreshing = false;
            ShowEffective();
        }

        locationPicker.SelectionChanged += (_, _) => Refresh();
        familyPicker.SelectionChanged += (_, _) => Refresh();
        specificationPicker.SelectionChanged += (_, _) =>
        {
            if (refreshing || specificationPicker.SelectedItem is not OverrideChoice choice) return;
            var key = Selection();
            if (choice.Inherit) draft.Remove(key);
            else draft[key] = new FamilySpecificationOverride(key.FamilyId, key.BuildingId, key.LevelId, choice.SourceId);
            ShowEffective();
        };
        Refresh();
        page.Children.Add(Action("Back to element families", async () =>
        {
            if (await CanLeave()) ShowElements();
        }));
        if (readOnly) return;
        hasPendingEdit = () => draft.Count != original.Count ||
            draft.Any(pair => !original.TryGetValue(pair.Key, out var saved) || saved != pair.Value);
        SaveEditor = () =>
        {
            var location = (SpecificationLocation)locationPicker.SelectedItem;
            var family = (ElementFamily)familyPicker.SelectedItem;
            var result = setup with { SpecificationOverrides = draft.Count == 0 ? null : draft.Values.ToArray() };
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = profile with { ElementSetup = result } } });
            ShowSpecificationOverrides(catalogue, location, family.Id);
            ReportStatus("Specification overrides saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Action("Save specification overrides", SaveEditor, true));
    }
}
