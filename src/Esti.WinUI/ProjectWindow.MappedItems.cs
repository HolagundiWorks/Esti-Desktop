using System.Text.Json;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// Mapped items: an item made of related items. Its flow is wired once on the mapper canvas; an estimate then asks only
/// for the dimensions and takes every related item from them.
/// </summary>
public sealed partial class ProjectWindow
{
    private sealed record MappedChoice(MappedItem Item)
    {
        public string Label => Item.Name;
    }

    private sealed record SourceChoice(string Label, MappedSource Source);

    private MappedItemStore MappedItems => new(Path.Combine(company.Folder, OfficeRecords.MappedItemsFile));

    private void ShowMappedItems(string? selectedId = null)
    {
        var saved = MappedItems.Read();
        var page = Show("mapped-items", "Mapped items");
        page.Children.Add(Label("Wire related items once, such as brickwork with its plaster and paint. In an estimate you then type only the dimensions."));
        var choices = saved.Select(item => new MappedChoice(item)).ToArray();
        var list = new ListView { ItemsSource = choices, MaxHeight = 360 };
        AutomationProperties.SetName(list, "Mapped items");
        AsTable(list, Column<MappedChoice>("Mapped item", 3, item => item.Item.Name),
            Column<MappedChoice>("You type", 3, item => string.Join(", ", item.Item.Inputs.Select(input => input.Label))),
            Column<MappedChoice>("Related items", 1, item => item.Item.Outputs.Count.ToString(), true));
        list.SelectedItem = choices.FirstOrDefault(choice => choice.Item.Id == selectedId) ?? choices.FirstOrDefault();
        page.Children.Add(choices.Length == 0 ? EmptyState("documentation", "No mapped items yet.") : list);

        var buttons = new List<Button>
        {
            Action("New mapped item", () => { ShowMapper(definition: NewMappedItem()); return Task.CompletedTask; }, true)
        };
        if (choices.Length > 0)
        {
            buttons.Add(Action("Edit", () =>
            {
                if (list.SelectedItem is MappedChoice choice) ShowMapper(definition: choice.Item);
                return Task.CompletedTask;
            }));
            buttons.Add(Action("Duplicate", () =>
            {
                if (list.SelectedItem is not MappedChoice choice) return Task.CompletedTask;
                var name = $"{choice.Item.Name} copy";
                for (var number = 2; saved.Any(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); number++)
                    name = $"{choice.Item.Name} copy {number}";
                var copy = choice.Item with { Id = Guid.NewGuid().ToString("N"), Name = name };
                RequireOwnLibraries();
                MappedItems.Save(copy);
                ShowMapper(definition: copy);
                return Task.CompletedTask;
            }));
            buttons.Add(Action("Delete", async () =>
            {
                if (list.SelectedItem is not MappedChoice choice) return;
                var confirm = new ContentDialog
                {
                    XamlRoot = ShellRoot.XamlRoot, Title = $"Delete {choice.Item.Name}?",
                    Content = "Estimates that already use it keep their own copy.",
                    PrimaryButtonText = "Delete", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close
                };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
                RequireOwnLibraries();
                MappedItems.Delete(choice.Item.Id);
                ShowMappedItems();
                ReportStatus("Mapped item deleted.");
            }));
        }
        page.Children.Add(Actions([.. buttons]));
    }

    // Starts with the two sizes a wall needs; the rest is added on the canvas.
    private static MappedItem NewMappedItem() => new(Guid.NewGuid().ToString("N"), "", new MapperGraph(3,
    [
        new(Guid.NewGuid().ToString("N"), MapperKind.Input, 16, 16, "m", 1, null, "Length"),
        new(Guid.NewGuid().ToString("N"), MapperKind.Input, 16, 228, "m", 1, null, "Height")
    ], []));

    /// <summary>Chooses the rate list work an output of a mapped item adds to estimates.</summary>
    private async Task<MappedSource?> PickMappedSource(MappedSource? current)
    {
        var version = rates.Versions().Where(RateCard.IsMainVersion).Last();
        var works = rates.Rows(version).Where(row => row.Category == "Works" && row.DisplayWorkItem && row.Get("unit").Length > 0)
            .Select(row => (row, unit: RateCard.BillingUnit(row.Get("unit"))))
            .Where(entry => QuantityMapper.OutputUnits.Contains(entry.unit)).ToArray();
        var market = MarketRates.Items().Where(item => QuantityMapper.OutputUnits.Contains(item.Unit)).ToArray();

        string[] lists = ["PWD schedule", "Market rates", "My own description"];
        var from = new ComboBox { Header = "Rate list", ItemsSource = lists, SelectedIndex = (int)(current?.Kind ?? MappedSourceKind.Sor), MinWidth = 260 };
        var search = new TextBox { Header = "Search", PlaceholderText = "Code or words" };
        var type = new ComboBox { Header = "Rate type", ItemsSource = RateTypes.All.Select(value => value.Label()).ToArray(),
            SelectedItem = (current?.RateType ?? RateType.Complete).Label(), MinWidth = 260 };
        var unit = new ComboBox { Header = "Unit", ItemsSource = QuantityMapper.OutputUnits, SelectedItem = current?.Unit ?? "m²", MinWidth = 120 };
        var results = new ListView { DisplayMemberPath = nameof(SourceChoice.Label), Height = 280, Width = 640 };
        AutomationProperties.SetName(results, "Items found");
        var none = Label("No item found. Change the search or the rate type.");
        var panel = new StackPanel { Spacing = WorkspaceSpacing.Related, Width = 660 };
        foreach (var control in new FrameworkElement[] { from, search, type, unit, none, results }) panel.Children.Add(control);

        void Find()
        {
            var kind = (MappedSourceKind)from.SelectedIndex;
            type.Visibility = kind == MappedSourceKind.Market ? Visibility.Visible : Visibility.Collapsed;
            unit.Visibility = kind == MappedSourceKind.Own ? Visibility.Visible : Visibility.Collapsed;
            results.Visibility = kind == MappedSourceKind.Own ? Visibility.Collapsed : Visibility.Visible;
            search.Header = kind == MappedSourceKind.Own ? "Description" : "Search";
            var words = search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool Matches(string text) => words.All(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
            results.ItemsSource = kind switch
            {
                MappedSourceKind.Sor => works
                    .Select(entry => (entry, text: string.Join(" ", entry.row.Parents.Append(entry.row.Description))))
                    .Where(found => Matches($"{found.entry.row.Code} {found.text}")).Take(80)
                    .Select(found => new SourceChoice($"{found.entry.row.Code} · {found.text.ReplaceLineEndings(" ")} ({found.entry.unit})",
                        new(MappedSourceKind.Sor, found.entry.row.Id, found.text, found.entry.unit))).ToArray(),
                // Only what has a rate of the chosen type, so that an estimate is never given an unpriced item.
                MappedSourceKind.Market => market.Where(item => item.BillingRate(RateTypes.Parse((string)type.SelectedItem)) is not null
                        && Matches($"{item.Code} {item.Trade} {item.Name}")).Take(80)
                    .Select(item => new SourceChoice($"{item.Code} · {item.Name} · ₹{item.BillingRate(RateTypes.Parse((string)type.SelectedItem)):N2} per {item.Unit}",
                        new(MappedSourceKind.Market, item.Code, item.Name, item.Unit))).ToArray(),
                _ => Array.Empty<SourceChoice>()
            };
            none.Visibility = kind != MappedSourceKind.Own && ((SourceChoice[])results.ItemsSource).Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        from.SelectionChanged += (_, _) => Find();
        search.TextChanged += (_, _) => Find();
        type.SelectionChanged += (_, _) => Find();
        if (current?.Kind == MappedSourceKind.Own) search.Text = current.Description;
        Find();

        var dialog = new ContentDialog
        {
            XamlRoot = ShellRoot.XamlRoot, Title = "Choose the item", Content = panel, PrimaryButtonText = "Use this item",
            CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary
        };
        dialog.Resources["ContentDialogMaxWidth"] = 720d;
        if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return null;
        if ((MappedSourceKind)from.SelectedIndex == MappedSourceKind.Own)
        {
            if (string.IsNullOrWhiteSpace(search.Text)) throw new ArgumentException("Describe the item.");
            return new(MappedSourceKind.Own, "", search.Text.Trim(), (string)unit.SelectedItem);
        }
        if (results.SelectedItem is not SourceChoice chosen) throw new ArgumentException("Choose an item from the list.");
        return chosen.Source with { RateType = RateTypes.Parse((string)type.SelectedItem) };
    }

    // Schedule descriptions run to a paragraph; a table of totals needs their opening words.
    private static string Shortened(string text) =>
        text.ReplaceLineEndings(" ") is { Length: > 90 } line ? line[..90].TrimEnd() + "…" : text.ReplaceLineEndings(" ");

    private static string MappedTemplate(string unit) => unit switch
    {
        "m³" => "volume", "m²" => "area", "m" => "length", "kg" => "weight", _ => "count"
    };

    // Brings the mapped item's related items into the estimate, priced from its own rate version.
    private void AddMappedUse(Estimate estimate, MappedItem item)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var state = workbook.ReadMapper(path, owner.Id, estimate.Id);
        var use = new MappedUse(Guid.NewGuid().ToString("N"), item, []);
        var version = draft.PricingPolicy.RateVersion is { Length: > 0 } chosen ? chosen : rates.Versions().Where(RateCard.IsMainVersion).Last();
        var works = rates.Rows(version).ToDictionary(row => row.Id);
        var market = MarketRates.Items().ToDictionary(entry => entry.Code, StringComparer.OrdinalIgnoreCase);
        var pins = new List<WorkDefinition>();
        var added = item.Outputs.Select(output =>
        {
            var source = output.Source!;
            DraftItem Made(string description, string? resource = null, long? revision = null) =>
                new(use.ItemId(output), item.Name, "Mapped item", description, MappedTemplate(source.Unit), resource, revision, []);
            switch (source.Kind)
            {
                case MappedSourceKind.Sor:
                    if (!works.TryGetValue(source.Key, out var row))
                        throw new InvalidOperationException($"{source.Description} is not in rate version {version}. Edit the mapped item.");
                    var definition = RateCard.EstimateWork(row, version);
                    pins.Add(definition);
                    return Made(definition.Name, definition.Id, definition.Version);
                case MappedSourceKind.Market:
                    if (!market.TryGetValue(source.Key, out var priced))
                        throw new InvalidOperationException($"{source.Description} is no longer in the market rates. Edit the mapped item.");
                    return Made(priced.Description(source.RateType)) with
                    {
                        RateType = source.RateType,
                        Pricing = new ItemPricing(priced.BillingRate(source.RateType), MarketSource(source.RateType), 1, [], []) { ManualUnit = priced.Unit }
                    };
                default:
                    return Made(source.Description);
            }
        }).ToArray();
        var saved = workbook.SaveMapper(path, owner.Id, estimate.Id, state.Graph with { Uses = [.. state.Graph.Uses, use] },
            state.Version, draft.Version, new(added, pins, []));
        DraftHistory(estimate.Id).Sync(saved.Version);
        ShowMappedUses(estimate, focusNew: true);
        ReportStatus($"Added {item.Name} with {added.Length} items. Type its dimensions and save.");
    }

    /// <summary>One table of dimensions for each mapped item of the estimate, with the quantities it gives.</summary>
    private void ShowMappedUses(Estimate estimate, bool focusNew = false)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var state = workbook.ReadMapper(path, owner.Id, estimate.Id);
        var editable = !readOnly && !draft.Approved;
        var page = Show("mapped-use", $"{estimate.Details.Name} · Mapped items",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate))], "Mapped items", estimateTabContext: estimate);
        if (editable)
        {
            var library = MappedItems.Read().Select(item => new MappedChoice(item)).ToArray();
            var picker = new ComboBox { Header = "Mapped item", ItemsSource = library, DisplayMemberPath = nameof(MappedChoice.Label),
                PlaceholderText = library.Length == 0 ? $"Define one under {(IsBuilder ? "Rates" : "Reference")}, Mapped items" : "Choose a mapped item", MinWidth = 420 };
            page.Children.Add(picker);
            page.Children.Add(Actions(Action("Add to estimate", async () =>
            {
                if (picker.SelectedItem is not MappedChoice choice) throw new ArgumentException("Choose a mapped item.");
                // Dimensions already typed are saved first, so that adding does not lose them.
                if (hasPendingEdit?.Invoke() == true && SaveEditor is { } save) await save();
                AddMappedUse(estimate, choice.Item);
            }, true)));
        }
        if (state.Graph.Uses.Count == 0)
            page.Children.Add(EmptyState("documentation", "No mapped item in this estimate."));
        var reads = new List<Func<MappedUse>>();

        foreach (var use in state.Graph.Uses) Section(use);

        IReadOnlyList<MappedUse> Current() => reads.Select(read => read()).ToArray();
        var stored = JsonSerializer.Serialize(state.Graph.Uses);
        var actions = new List<Button> { Action("Open measurements", async () => { if (await CanLeave()) ShowDraft(estimate); }) };
        if (editable && state.Graph.Uses.Count > 0)
        {
            hasPendingEdit = () => JsonSerializer.Serialize(Current()) != stored;
            SaveEditor = () =>
            {
                Save(Current(), []);
                ReportStatus("Dimensions saved and quantities written to the estimate.");
                return Task.CompletedTask;
            };
            actions.Add(Action("Save dimensions", SaveEditor, true));
        }
        SetFormActions([.. actions]);

        void Save(IReadOnlyList<MappedUse> uses, IReadOnlyList<string> remove)
        {
            var saved = workbook.SaveMapper(path, owner.Id, estimate.Id, state.Graph with { Uses = uses }, state.Version, draft.Version,
                new([], [], remove));
            DraftHistory(estimate.Id).Sync(saved.Version);
            hasPendingEdit = null;
            ShowMappedUses(estimate);
        }

        void Section(MappedUse use)
        {
            var (view, read) = DimensionTable(use, editable, () => { }, _ => null, "this estimate",
                "Its dimension rows and the items it added are removed. Items holding rows of their own stay.", () =>
                {
                    Save(Current().Where(other => other.Id != use.Id).ToArray(), use.Item.Outputs.Select(use.ItemId).ToArray());
                    ReportStatus("Mapped item removed.");
                }, focus: focusNew && use.Id == state.Graph.Uses[^1].Id);
            page.Children.Add(view);
            reads.Add(read);
        }
    }

    /// <summary>One mapped item's dimension rows with the quantities they give, for an estimate or a running bill.</summary>
    /// <param name="note">What to say beside a related item, such as that it is not in the agreement.</param>
    private (FrameworkElement View, Func<MappedUse> Read) DimensionTable(MappedUse use, bool editable, System.Action changed,
        Func<MappedSource, string?> note, string from, string consequence, System.Action remove, bool focus = false)
    {
        var inputs = use.Item.Inputs;
        var section = WorkspaceSection(use.Item.Name);
        var table = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        double[] widths = [170, 64, .. inputs.Select(input => input.Unit == QuantityMapper.Opening ? 220d : 96d), 96];
        foreach (var width in widths) table.ColumnDefinitions.Add(new() { Width = new GridLength(width) });
        string[] headings = ["Location", "Nos",
            .. inputs.Select(input => input.Unit switch
            {
                QuantityMapper.Opening => $"{input.Label} (width x height x nos; …)", "" => input.Label, _ => $"{input.Label} ({input.Unit})"
            }), ""];
        table.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (var column = 0; column < headings.Length; column++)
            Put(new TextBlock { Text = headings[column], TextWrapping = TextWrapping.Wrap, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, 0, column);
        section.Children.Add(new ScrollViewer { Content = table, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });

        var rows = new List<(string Id, TextBox[] Boxes)>();
        var results = new StackPanel { Spacing = 4 };
        foreach (var row in use.Rows) AddRow(row);
        if (editable && use.Rows.Count == 0) AddRow(null);
        if (editable)
            section.Children.Add(Actions(
                Action("Add row", () => { AddRow(null).Focus(FocusState.Programmatic); return Task.CompletedTask; }),
                Action("Remove mapped item", async () =>
                {
                    var confirm = new ContentDialog
                    {
                        XamlRoot = ShellRoot.XamlRoot, Title = $"Remove {use.Item.Name} from {from}?", Content = consequence,
                        PrimaryButtonText = "Remove", CloseButtonText = "Keep", DefaultButton = ContentDialogButton.Close
                    };
                    if (await ShowDialogAsync(confirm) == ContentDialogResult.Primary) remove();
                })));
        if (editable)
            section.Children.Add(Label("Rows copied from a spreadsheet can be pasted into any box, with the columns in this order."));
        section.Children.Add(SectionHeading("Related items"));
        section.Children.Add(results);
        if (focus && rows.Count > 0) rows[0].Boxes[0].Loaded += (sender, _) => ((TextBox)sender).Focus(FocusState.Programmatic);
        Totals();
        return (section, Read);

        void Put(FrameworkElement element, int row, int column)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            table.Children.Add(element);
        }

        void Changed()
        {
            Totals();
            changed();
        }

        TextBox AddRow(MappedRow? row)
        {
            var at = table.RowDefinitions.Count;
            table.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var texts = new[] { row?.Location ?? "", row?.Nos ?? "1" }
                .Concat(inputs.Select(input => row?.Values.GetValueOrDefault(input.Id, "") ?? "")).ToArray();
            var boxes = texts.Select((text, column) =>
            {
                var box = new TextBox { Text = text, IsReadOnly = !editable };
                AutomationProperties.SetName(box, $"{(column == 0 ? "Location" : column == 1 ? "Nos" : inputs[column - 2].Label)}, row {at} of {use.Item.Name}");
                Put(box, at, column);
                return box;
            }).ToArray();
            var entry = (row?.Id ?? Guid.NewGuid().ToString("N"), boxes);
            rows.Add(entry);
            foreach (var box in boxes) box.TextChanged += (_, _) => Changed();
            if (editable)
                foreach (var (box, column) in boxes.Select((box, column) => (box, column)))
                    box.Paste += async (_, args) =>
                    {
                        var clipboard = Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
                        if (!clipboard.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text)) return;
                        // Claimed before the clipboard is read, or the box pastes it too.
                        args.Handled = true;
                        Paste(boxes, column, await clipboard.GetTextAsync());
                    };
            // Enter in the last box goes on to the next row, adding one at the end.
            if (editable)
                boxes[^1].KeyDown += (_, args) =>
                {
                    if (args.Key != Windows.System.VirtualKey.Enter) return;
                    args.Handled = true;
                    var next = rows.FindIndex(other => other.Boxes == boxes) + 1;
                    (next < rows.Count ? rows[next].Boxes[0] : AddRow(null)).Focus(FocusState.Programmatic);
                };
            if (editable)
            {
                var delete = Action("Remove", () =>
                {
                    rows.Remove(entry);
                    foreach (var element in table.Children.OfType<FrameworkElement>().Where(element => Grid.GetRow(element) == at).ToArray())
                        table.Children.Remove(element);
                    Changed();
                    return Task.CompletedTask;
                });
                AutomationProperties.SetName(delete, $"Remove row {at} of {use.Item.Name}");
                Put(delete, at, texts.Length);
            }
            return boxes[0];
        }

        // One value goes in as usual; a block of cells fills this box and those to its right and below.
        void Paste(TextBox[] from, int column, string text)
        {
            var cells = QuantityMapper.ReadCells(text);
            if (cells.Count == 0) return;
            if (cells.Count == 1 && cells[0].Count == 1)
            {
                var box = from[column];
                var at = box.SelectionStart;
                box.SelectedText = cells[0][0];
                box.Select(at + cells[0][0].Length, 0);
                return;
            }
            var start = rows.FindIndex(row => row.Boxes == from);
            if (start < 0) return;
            for (var line = 0; line < cells.Count; line++)
            {
                if (start + line == rows.Count) AddRow(null);
                var boxes = rows[start + line].Boxes;
                for (var cell = 0; cell < cells[line].Count && column + cell < boxes.Length; cell++)
                    boxes[column + cell].Text = cells[line][cell];
            }
        }

        // A row with nothing typed in it is not kept.
        MappedUse Read() => use with
        {
            Rows = rows.Where(row => row.Boxes.Skip(2).Any(box => box.Text.Trim().Length > 0) || row.Boxes[0].Text.Trim().Length > 0)
                .Select(row => new MappedRow(row.Id, row.Boxes[0].Text.Trim(), row.Boxes[1].Text.Trim(),
                    inputs.Select((input, index) => (input.Id, row.Boxes[index + 2].Text.Trim())).ToDictionary(pair => pair.Id, pair => pair.Item2)))
                .ToArray()
        };

        void Totals()
        {
            results.Children.Clear();
            var outputs = use.Item.Outputs;
            var sums = outputs.ToDictionary(output => output.Id, _ => 0m);
            string? problem = null;
            foreach (var row in Read().Rows)
            {
                try
                {
                    var (nos, values) = QuantityMapper.EvaluateRow(use.Item, row);
                    foreach (var output in outputs)
                        if (values[output.Id].Value is { } value) sums[output.Id] += value * nos;
                        else problem ??= values[output.Id].Error;
                }
                catch (Exception error) when (error is ArgumentException or OverflowException) { problem ??= error.Message; }
            }
            foreach (var output in outputs)
            {
                var beside = note(output.Source!);
                results.Children.Add(SummaryRow(Shortened(output.Source!.Description) + (beside is null ? "" : $" · {beside}"),
                    $"{sums[output.Id]:0.00} {output.Source.Unit}"));
            }
            if (problem is not null) results.Children.Add(Label($"Not yet complete: {problem}"));
        }
    }
}
