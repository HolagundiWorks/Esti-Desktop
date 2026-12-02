using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace Esti.Desktop;

public partial class RateCardWorkspace : WorkspaceView
{
    private readonly RateCard card;
    private readonly Action openLibrary;
    private readonly IReadOnlyList<AgreementSchedule> agreements;
    private readonly Action<WorkDefinition>? pinWork;
    private readonly DispatcherTimer searchDelay = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private string category = "Works";
    private bool initialized;
    private string? displayedCategory;
    private VersionChoice? loadedVersion;
    private GridRow[] catalogue = [];
    private bool missingAgreementBase;
    private bool searchPending;

    public RateCardWorkspace(RateCard card, Action openLibrary, IReadOnlyList<AgreementSchedule>? agreements = null,
        Action<WorkDefinition>? pinWork = null)
    {
        this.card = card;
        this.openLibrary = openLibrary;
        this.agreements = agreements ?? [];
        this.pinWork = pinWork;
        InitializeComponent();
        searchDelay.Tick += (_, _) => RefreshSearch();
        Loaded += (_, _) => { if (searchPending) RefreshSearch(); };
        Unloaded += (_, _) => searchDelay.Stop();
        Pin.Visibility = pinWork is null ? Visibility.Collapsed : Visibility.Visible;
        LoadVersions(RateCard.BundledVersion);
        Run(() =>
        {
            Chapters.ItemsSource = card.Chapters.OrderBy(pair => int.Parse(pair.Key))
                .Prepend(new("", "All work categories")).ToArray();
            Chapters.SelectedIndex = 0;
        });
        initialized = true;
        Render();
    }

    private VersionChoice? Selection => Versions.SelectedItem as VersionChoice;
    private string Version => Selection?.Name ?? RateCard.BundledVersion;

    private void LoadVersions(string selected)
    {
        Versions.ItemsSource = card.Versions().Select(name => new VersionChoice(name, name))
            .Concat(agreements.Where(item => item.IsFrozen).Select(item => new VersionChoice(item.FrozenVersion!,
                $"{item.FrozenVersion} · {item.Contractor}", item))).ToArray();
        Versions.SelectedValue = selected;
    }

    private void SelectCategory(object sender, RoutedEventArgs e)
    {
        category = (string)((Button)sender).Tag;
        if (category is "Works" or "Notes") Works.IsExpanded = true;
        RefreshSearch();
    }

    private void ExpandWorks(object sender, RoutedEventArgs e)
    {
        if (!initialized || category is "Works" or "Notes") return;
        category = "Works";
        RefreshSearch();
    }

    private void Refresh(object sender, RoutedEventArgs e)
    {
        if (initialized) RefreshSearch();
    }

    private void QueueSearch(object sender, TextChangedEventArgs e)
    {
        if (!initialized) return;
        searchPending = true;
        searchDelay.Stop();
        searchDelay.Start();
    }

    private void RefreshSearch()
    {
        searchDelay.Stop();
        searchPending = false;
        Render();
    }

    private void Render() => Run(() =>
    {
        var selectedChapter = Chapters.SelectedValue as string ?? "";
        var query = Search.Text.Trim();
        var source = category == "Notes" ? "Works" : category;
        var selection = Selection ?? new VersionChoice(RateCard.BundledVersion, RateCard.BundledVersion);
        var agreement = selection.Agreement;
        Wizard.IsEnabled = agreement is null;
        Heading.Text = $"{category} · {selection.Label}";
        if (loadedVersion != selection)
        {
            Rows.ItemsSource = null;
            ExportButton.IsEnabled = false;
            missingAgreementBase = agreement is not null && !card.HasVersion(agreement.BaseVersion);
            var rows = agreement is null ? card.Rows(selection.Name) : card.Rows(agreement, allowMissingBase: true);
            catalogue = rows.Select(row => new GridRow(row, card.Chapters.GetValueOrDefault(row.Chapter, ""))).ToArray();
            loadedVersion = selection;
        }
        ExportButton.IsEnabled = !missingAgreementBase;
        if (displayedCategory != category)
        {
            ConfigureColumns();
            displayedCategory = category;
        }

        var selectedId = (Rows.SelectedItem as GridRow)?.Row.Id;
        var matches = catalogue.Where(item => item.Row.Category == source &&
            (source != "Works" ||
             ((selectedChapter.Length == 0 || item.Row.Chapter == selectedChapter) &&
              (category == "Notes" ? item.IsNote : item.IsWork))) &&
            item.Matches(query)).ToArray();
        Rows.ItemsSource = matches;
        if (selectedId is not null) Rows.SelectedItem = matches.FirstOrDefault(item => item.Row.Id == selectedId);
        UpdatePinButton();
        Status.Text = missingAgreementBase
            ? $"{matches.Length:N0} records. Showing frozen agreement items only. A full CSV export requires the base version."
            : $"{matches.Length:N0} records";
    });

    private void ConfigureColumns()
    {
        Rows.Columns.Clear();
        if (category != "Notes") Column("Code", nameof(GridRow.Code));
        else Column("Work category", nameof(GridRow.Chapter));
        Rows.Columns.Add(new DataGridTemplateColumn { Header = category == "Notes" ? "Note" : "Specification / description",
            CellTemplate = (DataTemplate)FindResource("Specification"), Width = new DataGridLength(3, DataGridLengthUnitType.Star), MinWidth = 240 });
        if (category is not ("Notes" or "Labour")) Column("Unit", "Row.Fields[unit]");
        if (category == "Materials")
        {
            Column("Category", "Row.Fields[category]");
            Column("HSN", "Row.Fields[hsn_code]");
            Column("GST", "Row.Fields[gst]");
        }
        if (category == "Labour") Column("Class", "Row.Fields[employment_class]");
        if (RateCard.RateFields.TryGetValue(category, out var fields))
            foreach (var field in fields) Column(field.Replace('_', ' '), $"Row.Fields[{field}]");
        Column("Source file", "Row.File");
        if (category != "Labour") Column("Page", "Row.Fields[source_page]");
    }

    private void Column(string title, string path) => Rows.Columns.Add(new DataGridTextColumn { Header = title, Binding = new Binding(path) });
    private void OpenLibrary(object sender, RoutedEventArgs e) => openLibrary();

    private void SelectRow(object sender, RoutedEventArgs e) => UpdatePinButton();

    private void UpdatePinButton()
    {
        if (Pin is not null) Pin.IsEnabled = pinWork is not null && Selection?.Agreement is null
            && Rows.SelectedItem is GridRow item && item.IsWork && !string.IsNullOrWhiteSpace(item.Row.Get("unit"));
    }

    private void PinWork(object sender, RoutedEventArgs e)
    {
        if (pinWork is null || Selection?.Agreement is not null || Rows.SelectedItem is not GridRow item) return;
        Run(() =>
        {
            var definition = RateCard.EstimateWork(item.Row, Version);
            pinWork(definition);
            Status.Text = $"Pinned {definition.Code} · {definition.Edition}";
        });
    }

    private void Export(object sender, RoutedEventArgs e)
    {
        var file = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"ESTI-rates-{Version}.csv" };
        if (file.ShowDialog(Shell) != true) return;
        Run(() => { card.Export(Version, file.FileName, Selection?.Agreement); Status.Text = "Rate CSV exported."; });
    }

    private async void CreateVersion(object sender, RoutedEventArgs e)
    {
        var wizard = new RateCreatorWorkspace(card, Version);
        if (await wizard.ShowInWorkspace())
        {
            LoadVersions(wizard.CreatedVersion);
            Render();
        }
    }

    public static bool IsRateError(Exception error) => error is IOException or UnauthorizedAccessException or
        ArgumentException or InvalidOperationException or InvalidDataException or JsonException or MalformedLineException
        or System.Data.Common.DbException;

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (IsRateError(error)) { Status.Text = error.Message; }
    }

    private sealed class GridRow(RateCardRow row, string chapter)
    {
        public RateCardRow Row { get; } = row;
        public string Chapter { get; } = chapter;
        public string Code { get; } = row.Code;
        public string Description { get; } = row.Description;
        public bool HasParents { get; } = row.Parents.Count > 0;
        public string ParentText { get; } = string.Join(Environment.NewLine, row.Parents);
        public bool IsNote { get; } = row.Category == "Works" && row.Get("row_type") == "note";
        public bool IsWork { get; } = row.Category == "Works" && row.DisplayWorkItem;
        public bool Matches(string query) => query.Length == 0 ||
            Code.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            ParentText.Contains(query, StringComparison.OrdinalIgnoreCase);
    }
    private sealed record VersionChoice(string Name, string Label, AgreementSchedule? Agreement = null);
}
