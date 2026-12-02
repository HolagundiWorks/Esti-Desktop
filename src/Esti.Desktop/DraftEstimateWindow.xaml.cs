using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Esti.Application;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;

namespace Esti.Desktop;

public partial class DraftEstimateWindow : WorkspaceView
{
    private IReadOnlyList<WorkDefinition> resources;
    private Func<Task<WorkDefinition?>>? chooseWork;
    private Func<string?,Task<DraftEstimate>>? reviewPricing;
    private readonly Func<DraftEstimate, DraftEstimate>? persist;
    private readonly Stack<DraftEstimate> undo = new();
    private readonly Stack<DraftEstimate> redo = new();
    private DraftEstimate draft;
    private DraftItem? item;
    private bool refreshing;
    private List<RowEditor> editors = [];

    public DraftEstimateWindow(DraftEstimate draft, IReadOnlyList<WorkDefinition> resources,
        Func<DraftEstimate, DraftEstimate>? persist)
    {
        InitializeComponent();
        this.draft = draft;
        this.resources = resources;
        this.persist = persist;
        TemplateInput.ItemsSource = MeasurementTemplate.All;
        TemplateInput.SelectedIndex = 0;
        UpdateWorkChoices();
        ItemControls.IsEnabled = AddItemButton.IsEnabled = CanEdit;
        AddWorkPanel.IsExpanded = CanEdit && draft.Items.Count == 0;
        Refresh(null);
    }

    private bool CanEdit => persist is not null && !draft.Approved;

    public static bool IsWorkChoice(WorkDefinition resource) =>
        resource.Catalogue is not ("Materials" or "Labour" or "Machinery") &&
        MeasurementTemplate.ForRateUnit(resource.Unit).Count > 0;

    private void UpdateWorkChoices() => ResourceInput.ItemsSource = resources.Where(IsWorkChoice).ToArray();

    public void ConfigureWorkflow(Func<Task<WorkDefinition?>> choose, Func<string?,Task<DraftEstimate>> price)
    {
        chooseWork = choose;
        reviewPricing = price;
        ChooseWorkButton.IsEnabled = CanEdit;
        PricingButton.IsEnabled = true;
    }

    private async void ChooseWork(object sender, RoutedEventArgs args)
    {
        if (!CanEdit || chooseWork is null || !CommitGrid()) return;
        try
        {
            if (await chooseWork() is not { } selected) return;
            if (resources.All(work => work.Id != selected.Id || work.Version != selected.Version))
                resources = resources.Append(selected).ToArray();
            UpdateWorkChoices();
            ResourceInput.SelectedItem = selected;
            TemplateInput.Focus();
            Status.Text = "Confirm the quantity template and choose Add item.";
        }
        catch (Exception error) when (IsWorkflowError(error)) { Status.Text = error.Message; }
    }

    private async void ReviewPricing(object sender, RoutedEventArgs args)
    {
        if (reviewPricing is null || !CommitGrid()) return;
        if (HasEdits())
        {
            SaveSheet(editors.Select(row => row.Value()).ToArray());
            if (HasEdits()) return;
        }
        var selected = item?.Id;
        try
        {
            var current = await reviewPricing(selected);
            if (current.Version == draft.Version && current.Approved == draft.Approved &&
                current.RevisionNumber == draft.RevisionNumber) return;
            draft = current;
            undo.Clear();
            redo.Clear();
            ItemControls.IsEnabled = AddItemButton.IsEnabled = ChooseWorkButton.IsEnabled = CanEdit;
            Refresh(selected);
        }
        catch (Exception error) when (IsWorkflowError(error)) { Status.Text = error.Message; }
    }

    private static bool IsWorkflowError(Exception error) => error is IOException or InvalidDataException or DbException
        or ArgumentException or InvalidOperationException or UnauthorizedAccessException;

    private sealed record RegisterRow(DraftItem Item, string Code, string Unit, MeasurementSheetResult Result);

    public void ConfigureDrawings(IProjectWorkbook store, string path, string projectId, bool canImport)
    {
        DrawingsButton.IsEnabled = true;
        DrawingsButton.Click += (_, _) =>
        {
            if (!CommitGrid()) return;
            var selected = (Grid.CurrentItem as RowEditor)?.Value();
            Action<DrawingEvidence>? add = !CanEdit || item is null ? null : evidence =>
            {
                if (evidence.Unit != MeasurementTemplate.Find(item.Template).Unit)
                    throw new ArgumentException("Select a work item with a compatible quantity unit before linking.");
                var rows = editors.Select(editor => editor.Value()).ToList();
                var replacement = BlankRow() with { Evidence = evidence, Description = "Drawing takeoff" };
                var index = selected?.Evidence is not null ? rows.FindIndex(row => row.Id == selected.Id) : -1;
                if (index >= 0)
                {
                    if (MessageBox.Show(Shell, "Replace the selected linked row with this takeoff?", Title,
                            MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                        throw new InvalidOperationException("The existing takeoff link was kept.");
                    rows[index] = rows[index] with { Evidence = evidence };
                }
                else rows.Add(replacement);
                var id = item.Id;
                var version = draft.Version;
                SaveSheet(rows);
                if (draft.Version == version || item?.Id != id)
                    throw new InvalidOperationException(Status.Text);
            };
            _ = new DrawingWindow(store, path, projectId, canImport, add, selected?.Evidence).ShowInWorkspace();
        };
    }

    private void Refresh(string? selected)
    {
        refreshing = true;
        try
        {
            var rows = draft.Items.Select(x => new RegisterRow(x,
                resources.FirstOrDefault(r => r.Id == x.ResourceId && r.Version == x.ResourceVersion)?.Code ?? "",
                MeasurementTemplate.Find(x.Template).Unit, MeasurementCalculator.Calculate(x))).ToArray();
            Register.ItemsSource = rows;
            Register.SelectedItem = rows.FirstOrDefault(x => x.Item.Id == selected);
            ShowItem((Register.SelectedItem as RegisterRow)?.Item);
        }
        finally { refreshing = false; }
        UndoButton.IsEnabled = undo.Count > 0;
        RedoButton.IsEnabled = redo.Count > 0;
    }

    private void SelectItem(object sender, SelectionChangedEventArgs args)
    {
        if (refreshing) return;
        if (!ConfirmDiscard())
        {
            refreshing = true;
            Register.SelectedItem = Register.Items.OfType<RegisterRow>().FirstOrDefault(r => r.Item.Id == item?.Id);
            refreshing = false;
            return;
        }
        ShowItem((Register.SelectedItem as RegisterRow)?.Item);
    }

    private void ShowItem(DraftItem? selected)
    {
        item = selected;
        Grid.ItemsSource = null;
        Grid.Columns.Clear();
        Grid.IsReadOnly = !CanEdit;
        AssemblyButton.IsEnabled = item is not null &&
            (item.Assembly is not null || CanEdit && MeasurementTemplate.Find(item.Template).Unit is "m²" or "m³");
        AddRowButton.IsEnabled = RemoveButton.IsEnabled = SaveButton.IsEnabled =
            PasteButton.IsEnabled = FillButton.IsEnabled = CanEdit && item is not null;
        Specification.Text = item?.Description ?? "";
        Specification.ToolTip = item?.Description;
        if (item is null)
        {
            editors = [];
            Status.Text = "Select a work item to open its measurement sheet.";
            return;
        }

        var template = MeasurementTemplate.Find(item.Template);
        TextColumn("Reference", nameof(RowEditor.Reference), true);
        TextColumn("Description", nameof(RowEditor.Description));
        Grid.Columns.Add(new DataGridCheckBoxColumn { Header = "Deduct", Binding = new Binding(nameof(RowEditor.Deduct)) });
        TextColumn("Count", nameof(RowEditor.Count));
        string[] slots = [nameof(RowEditor.A), nameof(RowEditor.B), nameof(RowEditor.C)];
        for (var i = 0; i < template.Fields.Length; i++)
            TextColumn($"{template.Fields[i].Label} ({template.Fields[i].Unit})", slots[i]);
        TextColumn("Formula", nameof(RowEditor.Formula));
        TextColumn("Notes", nameof(RowEditor.Notes));
        TextColumn("Source", nameof(RowEditor.Source), true);
        TextColumn($"Quantity ({template.Unit})", nameof(RowEditor.Quantity), true);
        TextColumn("Diagnostics", nameof(RowEditor.Diagnostic), true);
        var result = MeasurementCalculator.Calculate(item);
        editors = item.Rows.Select(row => new RowEditor(row, result.Rows[row.Id])).ToList();
        Grid.ItemsSource = editors;
        var revision = $"{(draft.Approved ? "Approved" : "Draft")} revision {draft.RevisionNumber}";
        Status.Text = $"{revision} · {result.Diagnostic ?? $"Net quantity {result.Net} {template.Unit}"}";
    }

    private void TextColumn(string label, string property, bool readOnly = false) =>
        Grid.Columns.Add(new DataGridTextColumn
        {
            Header = label, IsReadOnly = readOnly, MaxWidth = 260,
            Binding = new Binding(property) { Mode = readOnly ? BindingMode.OneWay : BindingMode.TwoWay }
        });

    private void AddItem(object sender, RoutedEventArgs args)
    {
        if (!ConfirmDiscard() || TemplateInput.SelectedItem is not MeasurementTemplate template) return;
        var resource = ResourceInput.SelectedItem as WorkDefinition;
        var description = resource?.Name ?? DescriptionInput.Text.Trim();
        if (description.Length == 0)
        {
            Status.Text = "Enter a custom description or select a pinned work.";
            return;
        }
        var created = new DraftItem(NewId(), PackageInput.Text.Trim(), ChapterInput.Text.Trim(), description,
            template.Key, resource?.Id, resource?.Version, []);
        Change(draft.Items.Append(created).ToArray(), created.Id);
        if (item?.Id == created.Id)
        {
            AddWorkPanel.IsExpanded = false;
            ResourceInput.SelectedItem = null;
            DescriptionInput.Clear();
        }
    }

    private void SelectResource(object sender, SelectionChangedEventArgs args)
    {
        var template = TemplateInput.SelectedItem as MeasurementTemplate;
        var resource = ResourceInput.SelectedItem as WorkDefinition;
        var choices = resource is null ? MeasurementTemplate.All : MeasurementTemplate.ForRateUnit(resource.Unit);
        TemplateInput.ItemsSource = choices;
        TemplateInput.SelectedItem = resource is null && choices.Contains(template)
            ? template : choices.FirstOrDefault();
    }

    private void AddRow(object sender, RoutedEventArgs args)
    {
        if (item is null || !CommitGrid()) return;
        var row = BlankRow();
        SaveSheet(editors.Select(x => x.Value()).Append(row).ToArray());
    }

    private void RemoveRow(object sender, RoutedEventArgs args)
    {
        if (Grid.CurrentItem is not RowEditor row || !CommitGrid()) return;
        if (row.Value().AssemblyOutput)
        {
            Status.Text = "Remove the generated row through the assembly editor.";
            return;
        }
        var rows = editors.Where(x => x != row).Select(x => x.Value()).ToArray();
        if (rows.Any(x => x.Formula.Contains(row.Reference, StringComparison.Ordinal)) &&
            MessageBox.Show(Shell, "Remove this row and leave its dependent formulas unresolved?", Title,
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        SaveSheet(rows);
    }

    private async void EditAssembly(object sender, RoutedEventArgs args)
    {
        if (item is not { } selected || !CommitGrid()) return;
        var unit = MeasurementTemplate.Find(selected.Template).Unit;
        var window = new AssemblyWindow(selected.Assembly ?? AssemblyGraph.Wall(unit == "m³" ? "masonry" : "area"),
            unit,CanEdit);
        if (!await window.ShowInWorkspace()) return;
        var graph = window.Result;
        var rows = editors.Select(editor => editor.Value()).ToList();
        if (graph is null) rows.RemoveAll(row => row.AssemblyOutput);
        else if (rows.All(row => !row.AssemblyOutput))
            rows.Add(BlankRow() with { Description = "Assembly output", AssemblyOutput = true });
        var updated = selected with { Assembly = graph, Rows = rows };
        Change(draft.Items.Select(candidate => candidate.Id == selected.Id ? updated : candidate).ToArray(),selected.Id);
    }

    private static MeasurementRow BlankRow() => new(NewId(), "", false, "1", "", "", "", "", "");
    private static string NewId() => Guid.NewGuid().ToString("N");
    private bool CommitGrid() => Grid.CommitEdit(DataGridEditingUnit.Cell, true) && Grid.CommitEdit(DataGridEditingUnit.Row, true);
    private bool HasEdits() => item is not null && !editors.Select(row => row.Value()).SequenceEqual(item.Rows);

    private void BeginCellEdit(object sender, DataGridBeginningEditEventArgs args)
    {
        if (args.Row.Item is not RowEditor editor || args.Column is not DataGridBoundColumn column
            || editor.CanEdit(ColumnField(column))) return;
        args.Cancel = true;
        Status.Text = "Replace the linked takeoff in the drawing viewer to change its quantity.";
    }

    private void CellEditEnding(object sender, DataGridCellEditEndingEventArgs args)
    {
        if (args.EditAction != DataGridEditAction.Commit || item is null) return;
        var selected = item;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (!ReferenceEquals(item, selected)) return;
            var result = MeasurementCalculator.Calculate(selected with { Rows = editors.Select(row => row.Value()).ToArray() });
            foreach (var editor in editors)
                editor.UpdateResult(result.Rows[editor.Id]);
            var unit = MeasurementTemplate.Find(selected.Template).Unit;
            Status.Text = (HasEdits() ? "Unsaved · " : "") + (result.Diagnostic ?? $"Net quantity {result.Net} {unit}");
        }));
    }

    private bool ConfirmDiscard() => CommitGrid() && (!HasEdits() ||
        MessageBox.Show(Shell, "Discard unsaved measurement cells?", Title, MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes);

    internal override bool CanLeave() => ConfirmDiscard();

    private void SaveRows(object sender, RoutedEventArgs args)
    {
        if (CommitGrid() && HasEdits()) SaveSheet(editors.Select(row => row.Value()).ToArray());
    }

    private void SaveSheet(IReadOnlyList<MeasurementRow> rows)
    {
        if (item is null) return;
        var updated = item with { Rows = rows };
        Change(draft.Items.Select(x => x.Id == updated.Id ? updated : x).ToArray(), updated.Id);
    }

    private bool Write(IReadOnlyList<DraftItem> items)
    {
        if (persist is null) return false;
        try
        {
            draft = persist(draft with { Items = items });
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException
            or ArgumentException or InvalidOperationException or InvalidDataException)
        {
            Status.Text = error.Message;
            return false;
        }
    }

    private void Change(IReadOnlyList<DraftItem> items, string? selected)
    {
        var previous = draft;
        if (!Write(items)) return;
        undo.Push(previous);
        redo.Clear();
        Refresh(selected);
    }

    private void Undo(object sender, RoutedEventArgs args) => Replay(undo, redo);
    private void Redo(object sender, RoutedEventArgs args) => Replay(redo, undo);

    private void Replay(Stack<DraftEstimate> from, Stack<DraftEstimate> to)
    {
        if (!from.TryPeek(out var next) || !ConfirmDiscard()) return;
        var previous = draft;
        if (!Write(next.Items)) return;
        from.Pop();
        to.Push(previous);
        Refresh(item?.Id);
    }

    private void GridKey(object sender, KeyEventArgs args)
    {
        if (!CanEdit || Keyboard.Modifiers != ModifierKeys.Control ||
            Keyboard.FocusedElement is TextBox) return;
        switch (args.Key)
        {
            case Key.V: Paste(sender, args); break;
            case Key.D: Fill(sender, args); break;
            case Key.Z: Undo(sender, args); break;
            case Key.Y: Redo(sender, args); break;
            default: return;
        }
        args.Handled = true;
    }

    private async void Paste(object sender, RoutedEventArgs args)
    {
        if (item is null || !CommitGrid()) return;
        try
        {
            await PreviewPaste(Clipboard.GetText());
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Status.Text = "The clipboard is busy. Try again.";
        }
    }

    private async Task PreviewPaste(string text)
    {
        if (item is null || text.Length == 0) return;
        if (text.Length > 256_000) { Status.Text = "Paste up to 256,000 characters at a time."; return; }
        using var parser = new TextFieldParser(new StringReader(text))
        {
            TextFieldType = FieldType.Delimited, TrimWhiteSpace = false, HasFieldsEnclosedInQuotes = true
        };
        parser.SetDelimiters("\t");
        var cells = new List<string[]>();
        try
        {
            while (!parser.EndOfData)
                cells.Add(parser.ReadFields()!);
        }
        catch (MalformedLineException error)
        {
            Status.Text = $"Paste line {error.LineNumber}: invalid quoted field.";
            return;
        }
        if (cells.Count == 0) return;
        var columns = Grid.Columns.OfType<DataGridBoundColumn>().Where(col => !col.IsReadOnly)
            .OrderBy(col => col.DisplayIndex).ToArray();
        var first = Array.IndexOf(columns, Grid.CurrentColumn);
        if (first < 0) first = 0;
        if (cells.Any(row => row.Length > columns.Length - first))
        {
            Status.Text = "The pasted range extends beyond the editable columns.";
            return;
        }
        var visible = Grid.Items.OfType<RowEditor>().Select(row => row.Id).ToArray();
        var start = Grid.CurrentItem is RowEditor current ? Array.IndexOf(visible, current.Id) : 0;
        var changed = editors.ToDictionary(row => row.Id, row => new RowEditor(row.Value()));
        var rows = editors.Select(row => row.Id).ToList();
        var touched = new List<string>();
        for (var i = 0; i < cells.Count; i++)
        {
            RowEditor editor;
            if (start + i < visible.Length) editor = changed[visible[start+i]];
            else
            {
                editor = new RowEditor(BlankRow());
                rows.Add(editor.Id);
                changed.Add(editor.Id, editor);
            }
            touched.Add(editor.Id);
            for (var j = 0; j < cells[i].Length; j++)
            {
                if (editor.Set(ColumnField(columns[first+j]), cells[i][j])) continue;
                Status.Text = editor.CanEdit(ColumnField(columns[first+j]))
                    ? $"Paste row {i+1}: Deduct accepts Yes, No, True, False, 1 or 0."
                    : $"Paste row {i+1}: Replace linked quantities in the drawing viewer.";
                return;
            }
        }
        var proposed = rows.Select(id => changed[id].Value()).ToArray();
        var result = MeasurementCalculator.Calculate(item with { Rows = proposed });
        var changes = touched.Select((id,index) =>
        {
            var outcome = result.Rows[id];
            var fields = cells[index].Select((value, offset) => $"{columns[first+offset].Header} = {value}");
            return $"{index+1}. {string.Join(" | ", fields)} → {outcome.Diagnostic ?? outcome.Quantity?.ToString(CultureInfo.InvariantCulture)}";
        });
        var previous = MeasurementCalculator.Calculate(item with { Rows = editors.Select(row => row.Value()).ToArray() });
        var touchedIds = touched.ToHashSet();
        var newErrors = result.Rows.Where(pair => !touchedIds.Contains(pair.Key) && pair.Value.Diagnostic is not null &&
            previous.Rows[pair.Key].Diagnostic is null).Select(pair => $"Dependent row ${pair.Key}: {pair.Value.Diagnostic}").ToArray();
        if (await ShowPastePreview(string.Join(Environment.NewLine, changes.Concat(newErrors)),
                touched.All(id => result.Rows[id].Diagnostic is null) && newErrors.Length == 0))
            SaveSheet(proposed);
    }

    private Task<bool> ShowPastePreview(string text, bool valid)
    {
        var panel = new DockPanel { Margin = new Thickness(12) };
        var apply = new Button { Content = "Apply paste", IsDefault = valid, IsEnabled = valid, Margin = new Thickness(0,8,0,0) };
        DockPanel.SetDock(apply, Dock.Bottom);
        panel.Children.Add(apply);
        panel.Children.Add(new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var view = new WorkspaceView { Title = "Measurement paste preview", Content = panel };
        apply.Click += (_, _) => Shell.PopWorkspace(view, true);
        return view.ShowInWorkspace();
    }

    private static string ColumnField(DataGridBoundColumn column) => ((Binding)column.Binding).Path.Path;

    private void Fill(object sender, RoutedEventArgs args)
    {
        if (item is null || !CommitGrid() || Grid.CurrentColumn is not DataGridBoundColumn { IsReadOnly: false } column) return;
        var selection = Grid.SelectedCells.Where(cell => cell.Column == column).Select(cell => cell.Item).OfType<RowEditor>().ToHashSet();
        var ordered = Grid.Items.OfType<RowEditor>().Where(selection.Contains).ToArray();
        if (ordered.Length < 2) { Status.Text = "Select at least two cells in the same editable column."; return; }
        var field = ColumnField(column);
        if (ordered.Skip(1).Any(editor => !editor.CanEdit(field)))
        {
            Status.Text = "Replace linked quantities in the drawing viewer.";
            return;
        }
        var value = ordered[0].Get(field);
        var changed = ordered.Skip(1).ToHashSet();
        SaveSheet(editors.Select(editor =>
        {
            if (!changed.Contains(editor)) return editor.Value();
            var copy = new RowEditor(editor.Value());
            copy.Set(field, value);
            return copy.Value();
        }).ToArray());
    }

    public sealed class RowEditor(MeasurementRow row, MeasurementResult? result = null) : ObservableObject
    {
        public string Id => row.Id;
        public string Reference => row.Reference;
        public string Description { get; set; } = row.Description;
        public bool Deduct { get; set; } = row.Deduct;
        public string Count { get; set; } = row.Count;
        public string A { get; set; } = row.A;
        public string B { get; set; } = row.B;
        public string C { get; set; } = row.C;
        public string Formula { get; set; } = row.Formula;
        public string Notes { get; set; } = row.Notes;
        public decimal? Quantity => result?.Quantity;
        public string? Diagnostic => result?.Diagnostic;
        public string Source => row.AssemblyOutput ? "Assembly" : row.Evidence is not null ? $"Drawing · page {row.Evidence.Page}" :
            string.IsNullOrWhiteSpace(Formula) ? "Manual" : "Formula";
        public void UpdateResult(MeasurementResult updated)
        {
            result = updated;
            OnPropertyChanged(nameof(Quantity));
            OnPropertyChanged(nameof(Diagnostic));
            OnPropertyChanged(nameof(Source));
        }
        public MeasurementRow Value() => new MeasurementRow(Id, Description ?? "", Deduct, Count ?? "", A ?? "", B ?? "", C ?? "", Formula ?? "", Notes ?? "")
            { Evidence = row.Evidence, AssemblyOutput = row.AssemblyOutput };

        public string Get(string field) => field switch
        {
            nameof(Description) => Description, nameof(Deduct) => Deduct.ToString(), nameof(Count) => Count,
            nameof(A) => A, nameof(B) => B, nameof(C) => C, nameof(Formula) => Formula, nameof(Notes) => Notes,
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };

        public bool CanEdit(string field) => row.AssemblyOutput ? field is nameof(Description) or nameof(Notes) :
            row.Evidence is null || field is nameof(Description) or nameof(Deduct) or nameof(Notes);

        public bool Set(string field, string text)
        {
            if (!CanEdit(field)) return false;
            switch (field)
            {
                case nameof(Description): Description = text; break;
                case nameof(Count): Count = text; break;
                case nameof(A): A = text; break;
                case nameof(B): B = text; break;
                case nameof(C): C = text; break;
                case nameof(Formula): Formula = text; break;
                case nameof(Notes): Notes = text; break;
                case nameof(Deduct):
                    switch (text.Trim().ToLowerInvariant())
                    {
                        case "yes": case "true": case "1": Deduct = true; break;
                        case "no": case "false": case "0": Deduct = false; break;
                        default: return false;
                    }
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(field));
            }
            return true;
        }
    }
}
