using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private string rateCategory = "Works";
    private ComboBox? rateVersions;
    private ComboBox? rateChapters;
    private ComboBox RateVersions => rateVersions ??= CreateRateFilter("Rate version", "Label");
    private ComboBox RateChapters => rateChapters ??= CreateRateFilter("Work category", "Value", "Key");
    private bool loadingRates;
    private RateVersion? loadedRateVersion;
    private IReadOnlyList<RateCardRow> loadedRateRows = [];
    private TextBox? rateSearch;
    private ListView? rateList;
    private TextBlock? rateHeading;
    private TextBlock? rateEmpty;
    private Button? rateWizard;
    private Button? rateExport;
    private Button? ratePin;
    private RateCardRow[] rateMatches = [];
    private ContentControl? rateTableHeader;
    private StackPanel? rateTable;
    private RateColumn[] rateColumns = [];
    private string? rateColumnCategory;
    private RateColumn? sortedRateColumn;
    private bool rateSortDescending;
    private int ratePage;
    private Button? previousRatePage;
    private Button? nextRatePage;

    private sealed record RateVersion(string Name, string Label, AgreementSchedule? Frozen = null);

    private void ShowRateCard(string? version = null)
    {
        var prior = RateVersions.SelectedItem as RateVersion;
        var list = rates.Versions().Select(value => new RateVersion(value, value)).ToList();
        if (projectPath is not null && project is not null)
            list.AddRange(workbook.ReadAgreements(projectPath, project.Id).SelectMany(item => item.FrozenVersions())
                .Select(item => new RateVersion(item.FrozenVersion!, $"{item.FrozenVersion} · {item.Contractor}", item)));
        var chapters = ReadRateChapters(out var catalogueError);
        if (chapters is null)
        {
            var unavailable = Show("rate-card-unavailable", "RateCard");
            unavailable.Children.Add(Label(catalogueError));
            ReportStatus(catalogueError);
            return;
        }
        loadingRates = true;
        var page = Show("rates", "RateCard");
        rateHeading = Label("");
        page.Children.Add(rateHeading);
        rateExport = Action("Export rates to CSV…", async () =>
        {
            if (RateVersions.SelectedItem is not RateVersion selected) return;
            var file = await PickSave(".csv", "Rate card CSV", $"ESTI-rates-{selected.Name}");
            if (file is null) return;
            rates.Export(selected.Name, file, selected.Frozen);
            Status.Text = "Rate card exported.";
        });
        rateWizard = Action("Rate creator wizard", () =>
        {
            if (RateVersions.SelectedItem is RateVersion { Frozen: null } selected) ShowRateCreator(selected.Name);
            return Task.CompletedTask;
        }, true);
        ratePin = Action("Pin work to project", () =>
        {
            if (readOnly || project is null || projectPath is null || rateList?.SelectedItem is not ListViewItem { Tag: RateCardRow entry }
                || RateVersions.SelectedItem is not RateVersion { Frozen: null } selected) return Task.CompletedTask;
            var definition = RateCard.EstimateWork(entry, selected.Name);
            workbook.PinResource(projectPath, project.Id, definition);
            Status.Text = $"Pinned {definition.Code} · {definition.Edition}";
            return Task.CompletedTask;
        });
        page.Children.Add(Actions(rateExport, rateWizard, ratePin));
        foreach (var filter in new[] { RateVersions, RateChapters })
            if (filter.Parent is Panel owner) owner.Children.Remove(filter);
        page.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Left,
            Children = { RateVersions, RateChapters }
        });
        rateSearch = AddText(page, "Search code or description", "");
        rateSearch.TextChanged += RefreshRates;
        rateList = new ListView { Height = 400 };
        ScrollViewer.SetHorizontalScrollMode(rateList, ScrollMode.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(rateList, ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(rateList, "RateCard results");
        rateList.SelectionChanged += (_, _) => UpdateRatePin();
        rateTableHeader = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Left };
        rateEmpty = Label("No records match this category, work category and search.");
        rateEmpty.Margin = new Thickness(8, 6, 8, 6);
        rateEmpty.Visibility = Visibility.Collapsed;
        rateTable = new StackPanel { Children = { rateTableHeader, rateEmpty, rateList } };
        rateColumnCategory = null;
        page.Children.Add(new ScrollViewer
        {
            Content = rateTable, HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        previousRatePage = Action("Previous page", () => { ratePage--; RenderRatePage(); return Task.CompletedTask; });
        nextRatePage = Action("Next page", () => { ratePage++; RenderRatePage(); return Task.CompletedTask; });
        page.Children.Add(Actions(previousRatePage, nextRatePage));
        RateVersions.ItemsSource = list;
        RateVersions.SelectedItem = list.FirstOrDefault(item => item.Name == (version ?? prior?.Name)) ?? list[0];
        RateChapters.ItemsSource = chapters;
        RateChapters.SelectedIndex = 0;
        loadingRates = false;
        RenderRates();
    }

    private KeyValuePair<string, string>[]? ReadRateChapters(out string error)
    {
        error = "";
        try
        {
            return rates.Chapters.OrderBy(pair => int.Parse(pair.Key, CultureInfo.InvariantCulture))
                .Prepend(new("", "All work categories")).ToArray();
        }
        catch (IOException failure) when (failure is FileNotFoundException or DirectoryNotFoundException)
        {
            error = "Rate catalogue files are missing. Add Materials.csv, Works1.csv, Works2.csv, Wages.csv and Machinery.csv "
                + "to the Esti_SOR_CSV folder next to ESTI, then restart the app.";
            return null;
        }
    }

    private void UpdateRatePin()
    {
        if (ratePin is not null)
            ratePin.IsEnabled = !readOnly && project is not null && RateVersions.SelectedItem is RateVersion { Frozen: null }
                && rateList?.SelectedItem is ListViewItem { Tag: RateCardRow selected } && selected.Category == "Works"
                && selected.DisplayWorkItem && selected.Get("unit").Length > 0;
    }

    private async void RefreshRates(object sender, RoutedEventArgs args)
    {
        if (loadingRates || activeSection != "rates") return;
        await Run(() => { RenderRates(); return Task.CompletedTask; });
    }

    private ComboBox CreateRateFilter(string header, string display, string? value = null)
    {
        var box = new ComboBox { Header = header, DisplayMemberPath = display, MinWidth = 240 };
        if (value is not null) box.SelectedValuePath = value;
        box.SelectionChanged += (sender, args) => RefreshRates(sender, args);
        return box;
    }

    private NavigationViewItem RateCategoryItem => rateCategory switch
    {
        "Materials" => MaterialsCategory, "Notes" => NotesCategory, "Labour" => LabourCategory,
        "Hire charges" => HireCategory, _ => WorksCategory
    };

    private Task ChooseRateCategory(string category)
    {
        rateCategory = category;
        if (activeSection == "rates") RenderRates();
        else ShowRateCard();
        return Task.CompletedTask;
    }

    private void RenderRates()
    {
        if (rateList is null || rateSearch is null || RateVersions.SelectedItem is not RateVersion version) return;
        if (loadedRateVersion != version)
        {
            rateList.ItemsSource = null;
            loadedRateRows = version.Frozen is { } frozen ? rates.Rows(frozen, allowMissingBase: true) : rates.Rows(version.Name);
            loadedRateVersion = version;
        }
        var category = rateCategory == "Notes" ? "Works" : rateCategory;
        var chapter = RateChapters.SelectedValue as string ?? "";
        var query = rateSearch.Text.Trim();
        var notes = rateCategory == "Notes";
        ConfigureRateColumns();
        MarkRateCategory();
        rateWizard!.IsEnabled = version.Frozen is null;
        rateExport!.IsEnabled = version.Frozen is null || rates.HasVersion(version.Frozen.BaseVersion);
        rateMatches = loadedRateRows.Where(row => row.Category == category &&
            (category != "Works" || ((chapter.Length == 0 || chapter == row.Chapter) && (notes ? row.Get("row_type") == "note" : row.DisplayWorkItem))) &&
            (query.Length == 0 || row.Code.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             row.Description.Contains(query, StringComparison.OrdinalIgnoreCase) || row.Parents.Any(parent => parent.Contains(query, StringComparison.OrdinalIgnoreCase))))
            .ToArray();
        rateHeading!.Text = $"{rateCategory} · {version.Label}";
        rateEmpty!.Visibility = rateMatches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ratePage = 0;
        RenderRatePage();
    }

    private void MarkRateCategory()
    {
        RateChapters.IsEnabled = rateCategory is "Works" or "Notes";
        // Defer until NavigationView finishes its own selection change, or it can override the category selection.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (activeSection != "rates") return;
            RatesLink.IsExpanded = true;
            Sidebar.SelectedItem = RateCategoryItem;
        });
    }

    private void RenderRatePage()
    {
        const int pageSize = 50;
        if (rateList is null) return;
        rateList.ItemsSource = DisplayedRateRows().Skip(ratePage * pageSize).Take(pageSize)
            .Select(CreateRateRow).ToArray();
        previousRatePage!.IsEnabled = ratePage > 0;
        nextRatePage!.IsEnabled = (ratePage + 1) * pageSize < rateMatches.Length;
        var pages = Math.Max(1, (rateMatches.Length + pageSize - 1) / pageSize);
        Status.Text = $"{rateMatches.Length:N0} records · page {ratePage + 1} of {pages}";
        UpdateRatePin();
    }

    private void ShowRateCreator(string basis)
    {
        var page = Show("rate-creator", "Rate creator wizard", [new("RateCard", () => ShowRateCard(basis))]);
        page.Children.Add(Label($"Base version · {basis}. Edit the rate columns and preserve all CSV records and headers."));
        var name = AddText(page, "New main version (e.g. 2026-Q2)", "");
        string? edited = null;
        RateCardReview? review = null;
        var fileLabel = Label("Choose an edited CSV.");
        var create = Action("Create version", () =>
        {
            if (review is null) return Task.CompletedTask;
            rates.Create(review);
            ShowRateCard(review.Name);
            Status.Text = $"Created rate version {review.Name}.";
            return Task.CompletedTask;
        }, true);
        create.IsEnabled = false;
        void Invalidate()
        {
            review = null;
            create.IsEnabled = false;
        }
        name.TextChanged += (_, _) => Invalidate();
        page.Children.Add(Actions(Action("Export base CSV…", async () =>
        {
            var path = await PickSave(".csv", "Rate card CSV", $"ESTI-rates-{basis}");
            if (path is null) return;
            rates.Export(basis, path);
            Status.Text = $"Base CSV exported · {path}";
        }), Action("Choose edited CSV…", async () =>
        {
            var path = await PickOpen(".csv");
            if (path is null) return;
            edited = path;
            fileLabel.Text = path;
            Invalidate();
        })));
        page.Children.Add(fileLabel);
        page.Children.Add(Actions(Action("Review changes", async () =>
        {
            if (edited is null) throw new ArgumentException("Choose an edited CSV.");
            Invalidate();
            var value = name.Text;
            var file = edited;
            review = await Task.Run(() => rates.Review(value, basis, file));
            create.IsEnabled = name.Text == value;
            Status.Text = $"{review.ChangedRows:N0} records changed.";
        }), create, Action("Back to RateCard", () => { ShowRateCard(basis); return Task.CompletedTask; })));
    }
}
