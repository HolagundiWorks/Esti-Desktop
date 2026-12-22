using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private readonly SqliteResourceLibrary localCatalogue;
    private const string CustomWorksCatalogue = "Custom works";
    private const string BrandedWorksCatalogue = "Branded works";
    private sealed record SpecificationChoice(ProjectSpecification Item)
    {
        public string Label => $"{Item.Category} · {Item.Code} · {Item.Specification} · {Item.Unit}";
    }

    private void ShowSpecifications(bool startEstimate = false, IReadOnlyList<ProjectSpecification>? pending = null)
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var profile = owner.Details.Profile;
        var page = Show("specifications", "Project specifications", startEstimate ? EstimateBreadcrumbs() : ProjectBreadcrumbs());
        var selected = (pending ?? profile.Specifications ?? []).ToList();
        var list = SpecificationList();
        page.Children.Add(list);
        void Refresh() => list.ItemsSource = SpecificationChoices(selected);
        Refresh();
        if (profile.SpecificationsFrozenAt is { } frozen)
        {
            page.Children.Insert(1, Label($"Frozen {frozen.ToLocalTime():d} · {selected.Count} specifications"));
            if (!readOnly)
                page.Children.Add(Action("New estimate", () =>
                {
                    EditEstimate(null, EstimateStart.FrozenSpecifications);
                    return Task.CompletedTask;
                }));
            return;
        }
        if (readOnly) return;
        page.Children.Insert(1, Label(startEstimate
            ? "Select the work items for a legacy specification-based estimate."
            : "Save catalogue items here, then assign them to building-item families and levels."));
        var version = AddChoice(page, "Catalogue version", RateCard.BundledVersion, rates.Versions());
        var filter = AddText(page, "Filter by category, code or specification", "");
        var picker = new ComboBox { Header = "Work catalogue", DisplayMemberPath = "Label", MaxWidth = 640 };
        page.Children.Add(picker);
        var local = localCatalogue.List().Where(item => (item.Catalogue is CustomWorksCatalogue or BrandedWorksCatalogue)
            && MeasurementTemplate.ForRateUnit(item.Unit).Count > 0).Select(ToSpecification).ToList();
        ProjectSpecification[] standard = [];
        void LoadStandard()
        {
            standard = version.SelectedItem is string edition && edition.Length > 0 && rates.HasVersion(edition)
                ? LoadWork(edition).Where(item => MeasurementTemplate.ForRateUnit(item.Row.Get("unit")).Count > 0)
                    .Select(item => ToSpecification(item.Row, edition)).ToArray() : [];
        }
        void Filter()
        {
            var query = filter.Text.Trim();
            var included = selected.Select(item => item.SourceId).ToHashSet();
            picker.ItemsSource = local.Concat(standard).Where(item => !included.Contains(item.SourceId) &&
                (item.Category.Contains(query, StringComparison.OrdinalIgnoreCase) || item.Code.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                 item.Specification.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .Take(100).Select(item => new SpecificationChoice(item)).ToArray();
            picker.SelectedIndex = picker.Items.Count == 0 ? -1 : 0;
        }
        // Keep the local custom catalogue usable without the optional source CSVs.
        try { LoadStandard(); }
        catch (IOException) { ReportStatus("The bundled SOR files are unavailable. Custom works are available."); }
        Filter();
        version.SelectionChanged += async (_, _) => await Run(() => { LoadStandard(); Filter(); return Task.CompletedTask; });
        filter.TextChanged += (_, _) => Filter();
        bool Add(ProjectSpecification item)
        {
            if (selected.Any(entry => entry.SourceId == item.SourceId)) return false;
            selected.Add(item);
            Refresh();
            Filter();
            return true;
        }
        page.Children.Add(Actions(Action("Add selected specification", () =>
        {
            if (picker.SelectedItem is SpecificationChoice item) Add(item.Item);
            return Task.CompletedTask;
        }), Action("Remove", () =>
        {
            if (list.SelectedItem is SpecificationChoice item) selected.Remove(item.Item);
            Refresh(); Filter();
            return Task.CompletedTask;
        })));
        var form = new StackPanel { Spacing = 8 };
        page.Children.Add(new Expander { Header = "Publish additional work", Content = form });
        var specification = AddText(form, "Work specification", "");
        var unit = AddText(form, "Billing unit", "");
        var category = AddText(form, "Work category", "Additional works");
        var source = AddText(form, "Engineer or source reference", "");
        form.Children.Add(Action("Publish and add to project", () =>
        {
            if (string.IsNullOrWhiteSpace(category.Text)) throw new ArgumentException("Enter the work category.");
            if (MeasurementTemplate.ForRateUnit(unit.Text).Count == 0)
                throw new ArgumentException("Enter a supported measurement unit, such as m, m², m³, kg or each.");
            var item = localCatalogue.Publish(new WorkDefinition("", 0, specification.Text, unit.Text, CustomWorksCatalogue,
                category.Text, source.Text, "User-entered", "") { Code = $"CUS-{Guid.NewGuid():N}"[..16] });
            var entry = ToSpecification(item);
            local.Add(entry);
            selected.Add(entry);
            specification.Text = "";
            Refresh(); Filter();
            ReportStatus("Published to the local catalogue. Save the specification list to retain this project's selection.");
            return Task.CompletedTask;
        }));
        hasPendingEdit = () => !selected.SequenceEqual(owner.Details.Profile.Specifications ?? []);
        SaveEditor = () =>
        {
            project = workbook.Save(path, owner with { Details = owner.Details with
                { Profile = profile with { Specifications = selected.Count == 0 ? null : selected.ToArray() } } });
            ShowSpecifications(startEstimate);
            ReportStatus("Project specifications saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Review for freezing", () =>
        {
            _ = (profile with { Specifications = selected.ToArray() }).EstimatableSpecifications();
            ReviewSpecifications(owner, path, selected.ToArray(), startEstimate);
            return Task.CompletedTask;
        }), Action("Save project specifications", SaveEditor, true));
        if (startEstimate)
            page.Children.Add(Action("Cancel estimate setup", async () =>
            {
                if (await CanLeave()) ShowEstimates();
            }));
    }

    private void ReviewSpecifications(Project owner, string path, IReadOnlyList<ProjectSpecification> selected, bool startEstimate)
    {
        var profile = owner.Details.Profile;
        var parents = startEstimate ? EstimateBreadcrumbs() : ProjectBreadcrumbs();
        var page = Show("specifications", "Project specifications", parents);
        page.Children.Add(SectionHeading("Step 2 of 2 · Review and freeze"));
        page.Children.Add(Label($"{selected.Count} selected specifications. Freezing locks this list for the specification-based estimate route."));
        var list = SpecificationList();
        list.ItemsSource = SpecificationChoices(selected);
        page.Children.Add(list);
        hasPendingEdit = () => !selected.SequenceEqual(profile.Specifications ?? []);
        var freeze = Action("Freeze specifications", async () =>
        {
            var confirmation = new ContentDialog
            {
                XamlRoot = ShellRoot.XamlRoot,
                Title = "Freeze the selected specifications?",
                Content = "Confirm that the list and units are ready for specification-based estimates.",
                PrimaryButtonText = "Freeze", CloseButtonText = "Keep reviewing", DefaultButton = ContentDialogButton.Close
            };
            if (await ShowDialogAsync(confirmation) != ContentDialogResult.Primary) return;
            project = workbook.Save(path, owner with { Details = owner.Details with { Profile = profile with
                { Specifications = selected, SpecificationsFrozenAt = DateTimeOffset.UtcNow } } });
            if (startEstimate) EditEstimate(null, EstimateStart.FrozenSpecifications);
            else ShowSpecifications();
            ReportStatus("Project specifications frozen.");
        }, true);
        SetFormActions(Action("Back", () =>
        {
            ShowSpecifications(startEstimate, selected);
            return Task.CompletedTask;
        }), freeze);
        FocusWhenLoaded(freeze);
    }

    private ListView SpecificationList()
    {
        var list = new ListView { DisplayMemberPath = "Label", MaxHeight = 300, Header = "Selected specifications" };
        AutomationProperties.SetName(list, "Selected specifications");
        return AsTable(list, Column<object>("Specification", 1, item => item.GetType().GetProperty("Label")?.GetValue(item) as string ?? $"{item}"));
    }

    private static SpecificationChoice[] SpecificationChoices(IEnumerable<ProjectSpecification> selected) =>
        selected.OrderBy(item => item.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Code, StringComparer.OrdinalIgnoreCase).Select(item => new SpecificationChoice(item)).ToArray();

    private static ProjectSpecification ToSpecification(WorkDefinition work) =>
        new($"custom:{work.Id}:{work.Version}", work.Code, work.Name, work.Unit, work.Source, work.Edition, [])
            { CatalogueWork = work };

    private ProjectSpecification ToSpecification(RateCardRow row, string edition) =>
        new(row.Id, row.Code, row.Description, row.Get("unit"), row.SourceReference,
            rates.Chapters.GetValueOrDefault(row.Chapter, "SOR"), row.Parents)
        { CatalogueWork = RateCard.EstimateWork(row, edition) };

    private sealed record BrandSource(string Code, string Description, string Unit, string Reference, string? ItemName = null)
    {
        public string Label
        {
            get
            {
                var name = ItemName ?? Description;
                return Code.Length == 0 ? name : $"{Code} · {name[..Math.Min(115, name.Length)]} · {Unit}";
            }
        }
    }

    private void ShowBrandedCatalogue(bool work)
    {
        var itemType = work ? "work" : "material";
        var catalogue = work ? BrandedWorksCatalogue : "Materials";
        var page = Show(work ? "branded-works" : "materials", work ? "Branded works" : "Branded materials");
        var definitions = localCatalogue.List();
        var rows = definitions.Where(item => item.Catalogue == catalogue).ToArray();
        var list = new ListView { DisplayMemberPath = "Label", MaxHeight = 300, Header = $"Branded {itemType} catalogue" };
        AsTable(list, Column<WorkDefinition>("Brand and specification", 1, item => item.Label));
        var filter = AddText(page, $"Filter by brand or {itemType}", "");
        void Filter() => list.ItemsSource = rows.Where(item => item.Name.Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase) ||
            item.Edition.Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        filter.TextChanged += (_, _) => Filter();
        Filter();
        page.Children.Add(list);
        if (project is not null && projectPath is not null && !readOnly)
            page.Children.Add(Action($"Pin selected {itemType} to project", () =>
            {
                if (list.SelectedItem is not WorkDefinition item) throw new ArgumentException($"Select a branded {itemType}.");
                workbook.PinResource(projectPath, project.Id, item);
                ReportStatus(work ? "Branded work pinned for estimates." : "Material pinned for rate analysis.");
                return Task.CompletedTask;
            }));
        var form = new StackPanel { Spacing = 8 };
        page.Children.Add(new Expander { Header = $"Add branded {itemType} rate", Content = form });
        var sourceFilter = AddText(form, work ? "Find work by code or description (e.g. uPVC window, fire door, fabrication)" :
            "Find material by code or description", "");
        var picker = new ComboBox { Header = $"Existing {itemType}", DisplayMemberPath = "Label",
            MaxWidth = 680, HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch };
        form.Children.Add(picker);
        var brand = AddText(form, "Brand", "");
        var description = AddText(form, work ? "Work specification" : "Material and grade", "");
        description.AcceptsReturn = work;
        description.TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap;
        var unit = AddText(form, "Billing unit", "");
        var rate = AddText(form, "Rate (₹)", "");
        var source = AddText(form, "Supplier or source reference", "");
        var manual = new BrandSource("", "Manual entry", "", "");
        var candidates = definitions.Where(item => work && item.Catalogue == CustomWorksCatalogue)
            .Select(item => new BrandSource(item.Code, item.Name, item.Unit, $"{item.Source} · {item.Id}")).ToList();
        try
        {
            candidates.AddRange(rates.Rows(RateCard.BundledVersion)
                .Where(row => row.Category == (work ? "Works" : "Materials") && row.Get("unit").Length > 0
                    && (!work || row.DisplayWorkItem))
                .Select(row => new BrandSource(row.Code, string.Join(Environment.NewLine, row.Parents.Append(row.Description)),
                    RateCard.BillingUnit(row.Get("unit")), $"{RateCard.BundledVersion} · {row.SourceReference} · {row.Id}", row.Description)));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or Microsoft.VisualBasic.FileIO.MalformedLineException)
        {
            ReportStatus("The SOR item list is unavailable. Manual entries remain available.");
        }
        var updating = false;
        void RefreshSources()
        {
            var previous = picker.SelectedItem as BrandSource ?? manual;
            var terms = sourceFilter.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var matches = candidates.Where(item => terms.All(term => item.Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                item.Description.Contains(term, StringComparison.OrdinalIgnoreCase))).Take(100);
            updating = true;
            picker.ItemsSource = matches.Prepend(previous).Prepend(manual).Distinct().ToArray();
            picker.SelectedItem = previous;
            updating = false;
        }
        RefreshSources();
        sourceFilter.TextChanged += (_, _) => RefreshSources();
        picker.SelectionChanged += (_, _) =>
        {
            if (updating || picker.SelectedItem is not BrandSource selected) return;
            description.Text = selected == manual ? "" : selected.Description;
            unit.Text = selected.Unit;
        };
        form.Children.Add(Action($"Publish {itemType} rate", () =>
        {
            if (string.IsNullOrWhiteSpace(brand.Text) || string.IsNullOrWhiteSpace(source.Text)
                || !decimal.TryParse(rate.Text.Trim(), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value) || value < 0)
                throw new ArgumentException("Enter a brand, supplier or source reference, and a nonnegative decimal rate.");
            var provenance = picker.SelectedItem is BrandSource { Reference.Length: > 0 } selected
                ? $"{source.Text.Trim()} · {selected.Reference}" : source.Text;
            var prefix = work ? "BWK" : "MAT";
            localCatalogue.Publish(new WorkDefinition("", 0, description.Text, unit.Text, catalogue, brand.Text,
                provenance, "User-entered", "") { Code = $"{prefix}-{Guid.NewGuid():N}"[..16], Currency = Rupee.Code,
                Rate = value.ToString(CultureInfo.InvariantCulture), OriginalRate = rate.Text.Trim(), OriginalUnit = unit.Text.Trim() });
            ShowBrandedCatalogue(work);
            ReportStatus($"Branded {itemType} rate published.");
            return Task.CompletedTask;
        }, true));
    }
}
