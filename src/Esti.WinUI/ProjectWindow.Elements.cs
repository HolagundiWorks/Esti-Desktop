using System.Collections.ObjectModel;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record FamilySpecification(string? SourceId, string Label);
    private sealed record MappingItem(ElementFamily Family, FamilySelection Selection, int MappedCount,
        bool HasUnavailableChoice, bool NeedsCompatibleChoice)
    {
        public bool NeedsMapping => MappedCount == 0 || HasUnavailableChoice || NeedsCompatibleChoice;
        public string Label => $"{Family.Name} · {(MappedCount == 0 ? "Unmapped" : $"{MappedCount} mapped")}" +
            (MappedCount > 0 && NeedsCompatibleChoice ? " · Compatible measurement specification needed" : "") +
            (HasUnavailableChoice ? " · Saved choice unavailable" : "");
    }

    private static ElementCatalogue ReadElementCatalogue(ElementSetup? setup)
    {
        var file = setup is { CatalogueId: "esti-elements", CatalogueVersion: 1 }
            ? "esti-elements-v1.json" : "esti-elements-v2.json";
        var catalogue = ElementCatalogueReader.Read(Path.Combine(AppContext.BaseDirectory, "Catalogues", file));
        return catalogue with { Families = catalogue.Families.Concat((setup?.CustomItems ?? [])
            .Select(item => new ElementFamily(item.Id, item.Name, CustomScopeItem.Group))).ToArray() };
    }

    private void ShowElements()
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var page = Show("elements", "Scope of work", ProjectBreadcrumbs());
        var profile = owner.Details.Profile;
        var existing = profile.ElementSetup;
        var catalogue = ReadElementCatalogue(existing);
        if (existing is not null && (existing.CatalogueId != catalogue.Id || existing.CatalogueVersion != catalogue.Version ||
            existing.Families.Any(selection => catalogue.Families.All(family => family.Id != selection.FamilyId))))
        {
            page.Children.Add(Label("This project requires a different element catalogue. Its saved configuration is retained."));
            return;
        }
        page.Children.Add(Label($"Building element catalogue · version {catalogue.Version}"));
        if (!readOnly && existing is { CatalogueVersion: 1 })
            page.Children.Add(Action("Upgrade to the building element catalogue", async () =>
            {
                if (!await CanLeave()) return;
                var upgraded = existing.Upgrade(ReadElementCatalogue(existing with { CustomItems = null }), ReadElementCatalogue(null));
                project = workbook.Save(path, owner with { Details = owner.Details with
                    { Profile = profile with { ElementSetup = upgraded } } });
                ShowElements();
                ReportStatus("Building element catalogue applied.");
            }));
        page.Children.Add(Label("Step 1 of 3 · Tick the items to include in the estimate."));
        if (!readOnly)
            page.Children.Add(Action("Add custom building element", async () =>
            {
                if (await CanLeave()) ShowCustomScopeItem();
            }));
        var previous = (existing?.Families ?? []).ToDictionary(family => family.FamilyId, StringComparer.Ordinal);
        var readFamilies = new List<Func<FamilySelection>>();
        var projectSpecifications = (profile.Specifications ?? []).ToList();
        var measured = (profile.MeasuredElements ?? []).CountBy(item => item.FamilyId).ToDictionary();
        var dirty = false;
        var groups = new List<(string Header, UIElement Content)>();
        foreach (var group in catalogue.Families.GroupBy(family => family.Group))
        {
            var sections = new List<FrameworkElement>();
            foreach (var family in group)
            {
                previous.TryGetValue(family.Id, out var saved);
                var enabled = new CheckBox { Content = family.Name, IsChecked = saved?.Enabled ?? false, IsEnabled = !readOnly };
                enabled.Checked += (_, _) => dirty = true;
                enabled.Unchecked += (_, _) => dirty = true;
                var body = WorkspaceSection(family.Name);
                enabled.Content = "Include in project";
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enabled, $"Include {family.Name} in project");
                body.Children.Add(enabled);
                sections.Add(body);
                var status = Label("");
                body.Children.Add(status);
                void Refresh()
                {
                    status.Text = enabled.IsChecked != true ? "Out of scope" :
                        $"{measured.GetValueOrDefault(family.Id)} measured · " +
                        (saved?.SpecificationSourceId is { } source && projectSpecifications.Any(item => item.SourceId == source)
                            ? "Default specification assigned" : "Review specification mapping");
                }
                enabled.Checked += (_, _) => Refresh();
                enabled.Unchecked += (_, _) => Refresh();
                Refresh();
                readFamilies.Add(() => (saved ?? new FamilySelection(family.Id, false, null)) with
                {
                    Enabled = enabled.IsChecked == true
                });
            }
            groups.Add((group.Key, Compose(WorkspaceComposition.Collection, [.. sections])));
        }
        page.Children.Add(WorkspaceTabs("Element family groups", [.. groups]));
        if (readOnly)
        {
            if (existing is not null)
                page.Children.Add(Action("View specification mappings", () =>
                {
                    ShowSpecificationTable();
                    return Task.CompletedTask;
                }));
            return;
        }
        hasPendingEdit = () => dirty;
        void SaveScope()
        {
            if (dirty || existing is null)
            {
                var setup = new ElementSetup(catalogue.Id, catalogue.Version, readFamilies.Select(read => read()).ToArray())
                    { SpecificationOverrides = existing?.SpecificationOverrides, CustomItems = existing?.CustomItems };
                project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with
                    { ElementSetup = setup } } });
            }
        }
        SaveEditor = () =>
        {
            SaveScope();
            ShowElements();
            ReportStatus("Scope of work saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Save scope of work", SaveEditor), Action("Save and select specifications", () =>
        {
            SaveScope();
            ShowSpecificationTable();
            return Task.CompletedTask;
        }, true));
        page.Children.Add(Action("Specification library", async () =>
        {
            if (await CanLeave()) ShowSpecifications();
        }));
        if (existing is not null &&
            UseViewMode(page, "Edit scope of work", () => { ShowElements(); return Task.CompletedTask; }) is { } edit)
            page.Children.Insert(Math.Min(1, page.Children.Count), edit);
    }

    private void ShowCustomScopeItem()
    {
        if (readOnly || project is not { } owner || projectPath is not { } path) return;
        var profile = owner.Details.Profile;
        var catalogue = ReadElementCatalogue(profile.ElementSetup);
        var setup = profile.ElementSetup ?? new ElementSetup(catalogue.Id, catalogue.Version, []);
        var page = Show("elements", "Add custom building element", [.. ProjectBreadcrumbs(), new("Scope of work", ShowElements)]);
        var name = AddText(page, "Item name", "");
        var basis = new ComboBox { Header = "Measurement basis", ItemsSource = new[] { "Rectangular area", "Rectangular volume" }, SelectedIndex = 0 };
        page.Children.Add(basis);
        hasPendingEdit = () => name.Text.Length > 0 || basis.SelectedIndex != 0;
        SaveEditor = () =>
        {
            if (!CheckRequiredName(name, "Enter an item name.")) return Task.CompletedTask;
            var value = name.Text.Trim();
            if (catalogue.Families.Any(item => string.Equals(item.Name, value, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("An item with that name already exists.");
            var item = new CustomScopeItem($"custom-item-{Guid.NewGuid():N}", value,
                basis.SelectedIndex == 0 ? MeasuredElementKind.AcpPanel : MeasuredElementKind.RectangularSlab);
            var updated = setup with { CustomItems = [.. setup.CustomItems ?? [], item],
                Families = [.. setup.Families, new(item.Id, true, null)] };
            project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with { ElementSetup = updated } } });
            ShowSpecificationTable();
            ReportStatus("Custom building element saved. Assign its specification.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Cancel", async () => { if (await CanLeave()) ShowElements(); }),
            Action("Save custom building element", SaveEditor, true));
    }

    private void ShowSpecificationMapping(ElementCatalogue catalogue, string? familyId = null)
    {
        if (project is not { } owner || projectPath is not { } path ||
            owner.Details.Profile.ElementSetup is not { } setup) return;
        var profile = owner.Details.Profile;
        var page = Show("elements", "Map specifications", [.. ProjectBreadcrumbs(), new("Select building elements", ShowElements)]);
        var selected = setup.Families.Where(item => item.Enabled).ToDictionary(item => item.FamilyId, StringComparer.Ordinal);
        var known = (profile.Specifications ?? []).Select(item => item.SourceId).ToHashSet(StringComparer.Ordinal);
        var items = catalogue.Families.Where(family => selected.ContainsKey(family.Id)).Select(family =>
        {
            var selection = selected[family.Id];
            var choices = (selection.AllowedSpecificationSourceIds ??
                (selection.SpecificationSourceId is { } sourceId ? [sourceId] : Array.Empty<string>()))
                .Concat((setup.SpecificationOverrides ?? []).Where(entry => entry.FamilyId == family.Id)
                    .Select(entry => entry.SourceId).OfType<string>()).Distinct(StringComparer.Ordinal).ToArray();
            var count = choices.Count(known.Contains);
            var kinds = MeasurementKinds(setup, family.Id);
            return new MappingItem(family, selection, count, count < choices.Length,
                kinds.Length > 0 && !kinds.Any(kind => MappedMeasurementSpecifications(profile, family.Id, kind).Length > 0));
        }).ToArray();
        page.Children.Add(Action("Back", async () => { if (await CanLeave()) ShowSpecificationTable(); }));
        if (items.Length == 0)
        {
            page.Children.Add(Label("Select at least one building element to start mapping specifications."));
            return;
        }
        var current = items.FirstOrDefault(item => item.Family.Id == familyId) ??
            items.FirstOrDefault(item => item.NeedsMapping) ?? items[0];
        var family = current.Family;
        var custom = setup.CustomItems?.FirstOrDefault(item => item.Id == family.Id);
        var saved = current.Selection;
        page.Children.Add(Label($"{items.Count(item => !item.NeedsMapping)} of {items.Length} selected building elements have complete mappings."));
        var itemPicker = new ComboBox { Header = "Selected building elements", ItemsSource = items, SelectedItem = current,
            DisplayMemberPath = nameof(MappingItem.Label) };
        page.Children.Add(itemPicker);
        var next = items.SkipWhile(item => item != current).Skip(1).Concat(items.TakeWhile(item => item != current))
            .FirstOrDefault(item => item.NeedsMapping);
        if (next is not null)
            page.Children.Add(Action("Next item needing mapping", async () =>
            {
                if (await CanLeave()) ShowSpecificationMapping(catalogue, next.Family.Id);
            }));
        itemPicker.SelectionChanged += async (_, _) =>
        {
            if (itemPicker.SelectedItem is not MappingItem next || next == current) return;
            await Run(async () =>
            {
                if (await CanLeave()) ShowSpecificationMapping(catalogue, next.Family.Id);
                else itemPicker.SelectedItem = current;
            });
        };
        var existing = (saved.AllowedSpecificationSourceIds ??
            (saved.SpecificationSourceId is { } id ? [id] : Array.Empty<string>())).ToHashSet(StringComparer.Ordinal);
        var projectSpecifications = (profile.Specifications ?? []).ToList();
        var choices = new ObservableCollection<FamilySpecification>(projectSpecifications
            .Where(item => existing.Contains(item.SourceId) || FamilySpecificationCatalogue.IsRelated(family.Id, item))
            .Select(Choice));
        foreach (var missing in existing.Where(id => projectSpecifications.All(item => item.SourceId != id)))
            choices.Add(new(missing, $"Saved specification unavailable · {missing}"));

        page.Children.Add(Label("Ctrl+click to select individual specifications or Shift+click to select a range. Set a default here or assign choices by building or level."));
        var list = new ListView { Header = $"{family.Name} specification choices", ItemsSource = choices,
            DisplayMemberPath = nameof(FamilySpecification.Label), SelectionMode = ListViewSelectionMode.Extended, MaxHeight = 350,
            IsEnabled = !readOnly };
        AsTable(list, Column<FamilySpecification>("Specification", 1, item => item.Label));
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
        if (!readOnly)
        {
            bool AddToFamily(ProjectSpecification specification)
            {
                if (!FamilySpecificationCatalogue.IsCompatible(family.Id, specification.Unit) ||
                    custom is not null && !MeasurementCalculator.Compatible(specification.Unit, MeasurementTemplate.Find(custom.Template))) return false;
                var item = choices.FirstOrDefault(choice => choice.SourceId == specification.SourceId);
                if (item is null)
                {
                    var savedDefinition = projectSpecifications.FirstOrDefault(entry => entry.SourceId == specification.SourceId);
                    if (savedDefinition is null)
                    {
                        if (profile.SpecificationsFrozenAt is not null) return false;
                        projectSpecifications.Add(specification);
                    }
                    item = Choice(savedDefinition ?? specification);
                    choices.Add(item);
                }
                if (list.SelectedItems.Contains(item)) return false;
                list.SelectedItems.Add(item);
                return true;
            }
            AddFamilyCataloguePicker(page, family, projectSpecifications, profile.SpecificationsFrozenAt is not null, AddToFamily, custom?.Template);
            string[] Selected() => list.SelectedItems.Cast<FamilySpecification>().Select(item => item.SourceId!).ToArray();
            string? Default() => (defaultPicker.SelectedItem as FamilySpecification)?.SourceId;
            hasPendingEdit = () => !existing.SetEquals(Selected()) || Default() != saved.SpecificationSourceId ||
                projectSpecifications.Count != (profile.Specifications?.Count ?? 0);
            SaveEditor = () =>
            {
                var updated = saved with { AllowedSpecificationSourceIds = Selected(), SpecificationSourceId = Default() };
                project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with
                    { Specifications = projectSpecifications.Count == 0 ? profile.Specifications : projectSpecifications.ToArray(),
                        ElementSetup = setup with { Families = setup.Families.Select(item => item == saved ? updated : item).ToArray() } } } });
                ShowSpecificationMapping(catalogue, family.Id);
                ReportStatus("Family specifications saved.");
                return Task.CompletedTask;
            };
            SetFormActions(Action("Save family specifications", SaveEditor, true));
        }
        if (profile.BuildingSetup?.Buildings.Count > 0)
            page.Children.Add(Action("Assign by building or level", async () =>
            {
                if (await CanLeave()) ShowSpecificationOverrides(catalogue, selectedFamilyId: family.Id);
            }));
        page.Children.Add(Action("Specification library", async () =>
        {
            if (await CanLeave()) ShowSpecifications();
        }));
        var blocker = MeasurementReadiness(profile, family.Id);
        if (blocker.Length > 0) page.Children.Add(Label(blocker));

        static FamilySpecification Choice(ProjectSpecification item) =>
            new(item.SourceId, $"{item.Code} · {item.Specification} · {item.Unit}");
    }
}
