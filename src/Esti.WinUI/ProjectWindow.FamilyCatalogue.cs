using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record FamilyWorkChoice(ProjectSpecification Item)
    {
        public string Label => BimSorCrosswalk.Find(Item) is { } link
            ? $"{Item.Code} · {link.Activity} · {Item.Specification} · {Item.Unit} · {Item.Source}"
            : $"{Item.Code} · {Item.Specification} · {Item.Unit} · {Item.Source}";
    }

    private void AddFamilyCataloguePicker(StackPanel page, ElementFamily family, IReadOnlyList<ProjectSpecification> saved,
        bool frozen, Func<ProjectSpecification, bool> assign, string? template = null)
    {
        var panel = new StackPanel { Spacing = 8 };
        page.Children.Add(new Expander { Header = "Find and add a specification", Content = panel });
        var version = frozen ? null : AddChoice(panel, "Catalogue version", RateCard.BundledVersion,
            rates.Versions().Where(RateCard.IsMainVersion));
        var filter = AddText(panel, "Search code or specification", "");
        var all = new CheckBox { Content = "Include other compatible work" };
        panel.Children.Add(all);
        var picker = new ComboBox { Header = "Work specifications", DisplayMemberPath = nameof(FamilyWorkChoice.Label), MaxWidth = 640 };
        panel.Children.Add(picker);
        var mapping = Label("");
        panel.Children.Add(mapping);
        picker.SelectionChanged += (_, _) =>
        {
            mapping.Text = picker.SelectedItem is FamilyWorkChoice item
                ? BimSorCrosswalk.Find(item.Item) is { } link
                    ? link.Review ?? $"Mapped activity · {link.Activity}"
                    : "Suggested work. Review the specification before assigning it."
                : "";
        };
        var empty = Label("");
        panel.Children.Add(empty);
        var add = Action("Add specification to family", () =>
        {
            if (picker.SelectedItem is FamilyWorkChoice entry)
                ReportStatus(assign(entry.Item) ? "Specification selected. Save family specifications to retain it."
                    : "This specification is already selected or its unit is incompatible.");
            return Task.CompletedTask;
        });
        panel.Children.Add(add);
        ProjectSpecification[] available = [];
        var local = frozen ? new List<ProjectSpecification>() : localCatalogue.List()
            .Where(work => work.Catalogue is CustomWorksCatalogue or BrandedWorksCatalogue).Select(ToSpecification).ToList();
        if (!frozen)
        {
            var custom = new StackPanel { Spacing = 8 };
            panel.Children.Add(new Expander { Header = "Publish and assign custom work", Content = custom });
            var description = AddText(custom, "Work specification", "");
            var unit = AddText(custom, "Billing unit", "");
            var source = AddText(custom, "Engineer or source reference", "");
            custom.Children.Add(Action("Publish and assign", () =>
            {
                if (!CheckRequiredName(description, "Enter a work specification.")) return Task.CompletedTask;
                if (!CheckRequiredName(source, "Enter the engineer or source reference.")) return Task.CompletedTask;
                if (!Compatible(unit.Text.Trim()))
                    throw new ArgumentException("Enter a billing unit compatible with this family.");
                var definition = localCatalogue.Publish(new WorkDefinition("", 0, description.Text, unit.Text.Trim(),
                    CustomWorksCatalogue, family.Name, source.Text, "User-entered", "") { Code = $"CUS-{Guid.NewGuid():N}"[..16] });
                var specification = ToSpecification(definition);
                local.Add(specification);
                if (assign(specification))
                {
                    description.Text = "";
                    ReportStatus("Custom work published and selected. Save your changes to retain the assignment.");
                    Filter();
                }
                return Task.CompletedTask;
            }));
        }
        if (version is not null)
            version.SelectionChanged += (_, _) => RefreshCatalogue();

        void RefreshCatalogue()
        {
            available = [];
            if (version?.SelectedItem is string edition && edition.Length > 0 && rates.HasVersion(edition))
            {
                try
                {
                    available = LoadWork(edition).Where(row => Compatible(row.Row.Get("unit")))
                        .Select(row => ToSpecification(row.Row, edition)).ToArray();
                }
                catch (IOException) { ReportStatus("The selected SOR version is unavailable."); }
            }
            Filter();
        }

        void Filter()
        {
            var query = filter.Text.Trim();
            var candidates = saved.Concat(local).Concat(available).DistinctBy(item => item.SourceId)
                .Where(item => Compatible(item.Unit) && (template is not null || all.IsChecked == true ||
                    FamilySpecificationCatalogue.IsRelated(family.Id, item)) &&
                    (query.Length == 0 || item.Code.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    item.Specification.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    item.ParentSpecifications.Any(text => text.Contains(query, StringComparison.OrdinalIgnoreCase))));
            var results = candidates.OrderByDescending(item => BimSorCrosswalk.Find(item)?.Families.Contains(family.Id) == true)
                .Take(100).Select(item => new FamilyWorkChoice(item)).ToArray();
            picker.ItemsSource = results;
            picker.SelectedIndex = results.Length == 0 ? -1 : 0;
            add.IsEnabled = results.Length > 0;
            empty.Text = results.Length == 0 ? "No matching work. Try another search or include other compatible work." : "";
        }

        bool Compatible(string unit) => FamilySpecificationCatalogue.IsCompatible(family.Id, unit) &&
            (template is null || MeasurementCalculator.Compatible(unit, MeasurementTemplate.Find(template)));

        filter.TextChanged += (_, _) => Filter();
        all.Checked += (_, _) => Filter();
        all.Unchecked += (_, _) => Filter();
        RefreshCatalogue();
    }
}
