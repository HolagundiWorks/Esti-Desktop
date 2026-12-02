using System.Data.Common;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;

namespace Esti.Desktop;

public partial class AgreementWorkspace : WorkspaceView
{
    private readonly IProjectWorkbook workbook;
    private readonly RateCard card;
    private readonly string path;
    private readonly string projectId;
    private readonly bool readOnly;
    private AgreementSchedule? baseline;
    private readonly ObservableCollection<WorkRow> lines = [];
    private IReadOnlyList<RateCardRow> catalogue = [];
    private readonly HashSet<string> included = new(StringComparer.Ordinal);
    private bool loaded;

    public AgreementWorkspace(IProjectWorkbook workbook, RateCard card, string path, string projectId,
        OfficeProfile directory, string projectContractor, bool readOnly)
    {
        this.workbook = workbook;
        this.card = card;
        this.path = path;
        this.projectId = projectId;
        this.readOnly = readOnly;
        InitializeComponent();
        Works.ItemsSource = lines;
        var names = directory.Contractors.Select(contact => contact.Name)
            .Concat(workbook.ReadAgreements(path, projectId).Select(schedule => schedule.Contractor))
            .Append(projectContractor).Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        Contractor.ItemsSource = names;
        Contractor.SelectedItem = names.FirstOrDefault(name => name.Equals(projectContractor, StringComparison.OrdinalIgnoreCase));
        Chapter.ItemsSource = card.Chapters.OrderBy(pair => int.Parse(pair.Key, CultureInfo.InvariantCulture))
            .Prepend(new("", "All work categories")).ToArray();
        Chapter.SelectedIndex = 0;
        loaded = true;
        LoadSchedule();
    }

    private bool Editable => !readOnly && baseline?.IsFrozen != true && Contractor.SelectedItem is string;
    private string Basis => BaseVersion.SelectedItem as string ?? RateCard.BundledVersion;

    internal override bool CanLeave() => ConfirmDiscard();

    private bool ConfirmDiscard()
    {
        CommitCell();
        var changed = Editable && (lines.Count != (baseline?.Works.Count ?? 0) ||
            (baseline is not null && baseline.BaseVersion != Basis) ||
            lines.Where((row, index) => baseline is not null && index < baseline.Works.Count)
                .Select((row, index) => row.Work != baseline!.Works[index] || row.Override != Format(baseline.Works[index].OverrideRate))
                .Any(difference => difference));
        return !changed || MessageBox.Show(Shell, "Discard unsaved agreement changes?", "ESTI",
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private void SelectContractor(object sender, SelectionChangedEventArgs e)
    {
        if (!loaded) return;
        // Finish the current draft before switching contractor.
        if ((baseline is not null || lines.Count > 0) && !ConfirmDiscard())
        {
            RestoreSelection(Contractor, e);
            return;
        }
        try { LoadSchedule(); }
        catch (Exception error) when (RateCardWorkspace.IsRateError(error))
        {
            RestoreSelection(Contractor, e);
            Status.Text = error.Message;
        }
    }

    private void LoadSchedule()
    {
        var contractor = Contractor.SelectedItem as string;
        var schedule = workbook.ReadAgreements(path, projectId)
            .FirstOrDefault(schedule => schedule.Contractor.Equals(contractor, StringComparison.OrdinalIgnoreCase));
        var versions = card.Versions();
        baseline = schedule;
        loaded = false;
        BaseVersion.ItemsSource = (baseline is null ? versions : versions.Append(baseline.BaseVersion).Distinct()).ToArray();
        BaseVersion.SelectedItem = baseline?.BaseVersion ?? versions.Last();
        loaded = true;
        ReplaceLines((baseline?.Works ?? []).Select(work => new WorkRow(work)).ToArray());
        Works.IsReadOnly = !Editable;
        BaseVersion.IsEnabled = Editable;
        Editor.Visibility = SaveActions.Visibility = Editable ? Visibility.Visible : Visibility.Collapsed;
        Status.Text = baseline?.FrozenVersion is { } version ? $"Frozen agreement · {version}" :
            contractor is null ? "Select a contractor. Manage the contractor list from the Contractors menu." :
            readOnly ? "Read-only project." : "Draft agreement. Blank overrides use the base rate.";
        catalogue = [];
        if (Editable)
        {
            if (card.HasVersion(Basis)) Run(() => catalogue = card.Rows(Basis));
            else Status.Text = "Base version is unavailable. Existing draft items retain their saved rates.";
            RenderMatches();
        }
    }

    private void SelectBase(object sender, SelectionChangedEventArgs e)
    {
        if (!loaded || !Editable) return;
        try
        {
            CommitCell();
            var selected = card.Rows(Basis);
            var byId = selected.ToDictionary(row => row.Id);
            var updated = lines.Select(row => new WorkRow(row.Work with
            {
                BaseRate = byId.TryGetValue(row.Work.SourceId, out var source) ? ReadSourceRate(source) : null
            }) { Override = row.Override }).ToArray();
            catalogue = selected;
            ReplaceLines(updated);
            RenderMatches();
            Status.Text = "Base version changed. Review the rates before saving.";
        }
        catch (Exception error) when (RateCardWorkspace.IsRateError(error))
        {
            RestoreSelection(BaseVersion, e);
            Status.Text = error.Message;
        }
    }

    private void RestoreSelection(ComboBox picker, SelectionChangedEventArgs args)
    {
        loaded = false;
        picker.SelectedItem = args.RemovedItems.Count == 1 ? args.RemovedItems[0] : null;
        loaded = true;
    }

    private void Search(object sender, RoutedEventArgs e)
    {
        if (loaded && Editable) RenderMatches();
    }

    private void RenderMatches()
    {
        var query = Query.Text.Trim();
        var chapter = Chapter.SelectedValue as string ?? "";
        Matches.ItemsSource = catalogue.Where(row => row.Category == "Works" && row.DisplayWorkItem && row.Code.Length > 0
            && row.Get("unit").Length > 0 && !included.Contains(row.Id)
            && (chapter.Length == 0 || row.Chapter == chapter)
            && (query.Length == 0 || row.Code.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.Parents.Any(text => text.Contains(query, StringComparison.OrdinalIgnoreCase))))
            .Take(75).Select(row => new Match(row)).ToArray();
        Matches.SelectedIndex = 0;
    }

    private void Add(object sender, RoutedEventArgs e)
    {
        if (!Editable || Matches.SelectedItem is not Match match) return;
        CommitCell();
        var row = match.Row;
        lines.Add(new WorkRow(new(row.Id, row.Code, row.Description, row.Get("unit"),
            $"{row.File} · p. {row.Get("source_page")}", row.Parents, ReadSourceRate(row), null)));
        included.Add(row.Id);
        RenderMatches();
    }

    private void Remove(object sender, RoutedEventArgs e)
    {
        if (!Editable || Works.SelectedItem is not WorkRow work) return;
        CommitCell();
        lines.Remove(work);
        included.Remove(work.Work.SourceId);
        RenderMatches();
    }

    private void ReplaceLines(IReadOnlyList<WorkRow> items)
    {
        lines.Clear();
        included.Clear();
        foreach (var item in items)
        {
            lines.Add(item);
            included.Add(item.Work.SourceId);
        }
    }

    private void SaveDraft(object sender, RoutedEventArgs e) => Save(freeze: false);
    private void Freeze(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(Shell, "Freeze these work items and rates?", "ESTI", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) Save(freeze: true);
    }

    private void Save(bool freeze)
    {
        if (!Editable || Contractor.SelectedItem is not string contractor) return;
        if (baseline is not null && !baseline.Contractor.Equals(contractor, StringComparison.OrdinalIgnoreCase))
        {
            Status.Text = "Reopen the contractor schedule before saving.";
            return;
        }
        CommitCell();
        Run(() =>
        {
            var work = lines.Select(row => row.Work with { OverrideRate = ParseOverride(row.Override, row.Work.Code) }).ToArray();
            workbook.SaveAgreement(path, projectId, new(contractor, Basis, baseline?.Revision ?? 0, work), freeze);
            LoadSchedule();
            if (!freeze) Status.Text = "Draft agreement saved.";
        });
    }

    private void CommitCell()
    {
        Works.CommitEdit(DataGridEditingUnit.Cell, true);
        Works.CommitEdit(DataGridEditingUnit.Row, true);
    }

    private static decimal? ParseOverride(string input, string code)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        if (decimal.TryParse(input.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate))
            return rate;
        throw new ArgumentException($"Enter a nonnegative decimal for work item {code}.");
    }

    private static decimal? ReadSourceRate(RateCardRow row) =>
        decimal.TryParse(row.Get("rate_inr"), NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
            CultureInfo.InvariantCulture, out var rate) && rate >= 0 ? rate : null;

    private static string Format(decimal? rate) => rate?.ToString(CultureInfo.InvariantCulture) ?? "";

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (RateCardWorkspace.IsRateError(error) || error is DbException) { Status.Text = error.Message; }
    }

    private sealed record Match(RateCardRow Row)
    {
        public string Label => $"{Row.Code} · {Row.Description}";
    }

    private sealed class WorkRow(AgreementWork work)
    {
        public AgreementWork Work { get; } = work;
        public string Override { get; set; } = Format(work.OverrideRate);
        public string Parents => string.Join(Environment.NewLine, Work.ParentSpecifications);
        public bool HasParents => Work.ParentSpecifications.Count > 0;
    }
}
