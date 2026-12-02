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
    private bool loadingRates;
    private RateVersion? loadedRateVersion;
    private IReadOnlyList<RateCardRow> loadedRateRows = [];
    private TextBox? rateSearch;
    private ListView? rateList;
    private TextBlock? rateHeading;
    private Button? rateWizard;
    private Button? rateExport;
    private Button? ratePin;
    private DisplayRate[] rateMatches = [];
    private int ratePage;
    private Button? previousRatePage;
    private Button? nextRatePage;

    private sealed record RateVersion(string Name, string Label, AgreementSchedule? Frozen = null);
    private sealed record DisplayRate(RateCardRow Row, string Title, string Parents, string Specification, string Metadata)
    {
        public Visibility ParentVisible => Parents.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        public Visibility ParentHidden => Parents.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowRateCard(string? version = null)
    {
        var prior = RateVersions.SelectedItem as RateVersion;
        var list = rates.Versions().Select(value => new RateVersion(value, value)).ToList();
        if (projectPath is not null && project is not null)
            list.AddRange(workbook.ReadAgreements(projectPath, project.Id).Where(item => item.IsFrozen)
                .Select(item => new RateVersion(item.FrozenVersion!, $"{item.FrozenVersion} · {item.Contractor}", item)));
        var chapters = rates.Chapters.OrderBy(pair => int.Parse(pair.Key, CultureInfo.InvariantCulture))
            .Prepend(new("", "All work categories")).ToArray();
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
            if (readOnly || project is null || projectPath is null || rateList?.SelectedItem is not DisplayRate entry
                || RateVersions.SelectedItem is not RateVersion { Frozen: null } selected) return Task.CompletedTask;
            var definition = RateCard.EstimateWork(entry.Row, selected.Name);
            workbook.PinResource(projectPath, project.Id, definition);
            Status.Text = $"Pinned {definition.Code} · {definition.Edition}";
            return Task.CompletedTask;
        });
        page.Children.Add(Actions(rateExport, rateWizard, ratePin));
        rateSearch = AddText(page, "Search code or description", "");
        rateSearch.TextChanged += RefreshRates;
        rateList = new ListView { Height = 400, ItemTemplate = (DataTemplate)Microsoft.UI.Xaml.Application.Current.Resources["RateRowTemplate"] };
        AutomationProperties.SetName(rateList, "RateCard results");
        rateList.SelectionChanged += (_, _) => UpdateRatePin();
        page.Children.Add(rateList);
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

    private void UpdateRatePin()
    {
        if (ratePin is not null)
            ratePin.IsEnabled = !readOnly && project is not null && RateVersions.SelectedItem is RateVersion { Frozen: null }
                && rateList?.SelectedItem is DisplayRate selected && selected.Row.Category == "Works"
                && selected.Row.DisplayWorkItem && selected.Row.Get("unit").Length > 0;
    }

    private async void RefreshRates(object sender, RoutedEventArgs args)
    {
        if (loadingRates || activeSection != "rates") return;
        await Run(() => { RenderRates(); return Task.CompletedTask; });
    }

    private async void ChooseRateCategory(object sender, RoutedEventArgs args)
    {
        if (sender is not Button { Tag: string category }) return;
        await Run(() => { rateCategory = category; RenderRates(); return Task.CompletedTask; });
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
        rateHeading!.Text = $"{rateCategory} · {version.Label}";
        rateWizard!.IsEnabled = version.Frozen is null;
        rateExport!.IsEnabled = version.Frozen is null || rates.HasVersion(version.Frozen.BaseVersion);
        rateMatches = loadedRateRows.Where(row => row.Category == category &&
            (category != "Works" || ((chapter.Length == 0 || chapter == row.Chapter) && (notes ? row.Get("row_type") == "note" : row.DisplayWorkItem))) &&
            (query.Length == 0 || row.Code.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             row.Description.Contains(query, StringComparison.OrdinalIgnoreCase) || row.Parents.Any(parent => parent.Contains(query, StringComparison.OrdinalIgnoreCase))))
            .Select(row => new DisplayRate(row, notes ? rates.Chapters.GetValueOrDefault(row.Chapter, "") : row.Code,
                string.Join(Environment.NewLine, row.Parents), row.Description, RateMetadata(row, notes))).ToArray();
        ratePage = 0;
        RenderRatePage();
    }

    private void RenderRatePage()
    {
        const int pageSize = 50;
        if (rateList is null) return;
        rateList.ItemsSource = rateMatches.Skip(ratePage * pageSize).Take(pageSize).ToArray();
        previousRatePage!.IsEnabled = ratePage > 0;
        nextRatePage!.IsEnabled = (ratePage + 1) * pageSize < rateMatches.Length;
        Status.Text = $"{rateMatches.Length:N0} records";
        UpdateRatePin();
    }

    private static string RateMetadata(RateCardRow row, bool notes)
    {
        var source = row.File + (row.Get("source_page").Length > 0 ? $" · p. {row.Get("source_page")}" : "");
        if (notes) return source;
        var fields = RateCard.RateFields[row.Category].Select(key => (key, value: row.Get(key)))
            .Where(item => item.value.Length > 0)
            .Select(item => $"{item.key.Replace('_', ' ')} {item.value}");
        var materialDetails = row.Category == "Materials" ? new[] { $"HSN {row.Get("hsn_code")}", $"GST {row.Get("gst")}" } : [];
        return string.Join(" · ", new[] { row.Get("unit"), row.Get("category"), row.Get("employment_class") }.Concat(materialDetails)
            .Concat(fields).Append(source).Where(value => value.Length > 0));
    }

    private void ShowRateCreator(string basis)
    {
        var page = Show("rate-creator", "Rate creator wizard");
        page.Children.Add(Label($"Base version · {basis}. Edit the rate columns and preserve all CSV records and headers."));
        var name = AddText(page, "New main version (e.g. 2027-28-Q1)", "");
        string? edited = null;
        RateCardReview? review = null;
        var fileLabel = Label("Choose an edited CSV.");
        var create = Action("Create version", () =>
        {
            if (review is null) return Task.CompletedTask;
            rates.Create(review);
            ShowRateCard(review.Name);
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
            if (path is not null) rates.Export(basis, path);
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
