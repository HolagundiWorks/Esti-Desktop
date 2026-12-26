using System.Globalization;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private enum EstimateStart { BuildingItems, Manual, FrozenSpecifications }
    private sealed record EstimateChoice(Estimate Estimate)
    {
        public string Label => $"{Estimate.Details.Name} · {Estimate.Details.Type} · {Estimate.Details.Purpose}";
    }

    private void ShowEstimates(string? selectedId = null)
    {
        if (projectPath is null || project is null) return;
        var entries = workbook.OpenReadOnly(projectPath).Estimates.Select(item => new EstimateChoice(item)).ToArray();
        var page = Show("estimates", "Estimates", ProjectBreadcrumbs());
        var list = new ListView { ItemsSource = entries, DisplayMemberPath = "Label", MaxHeight = 330,
            SelectedItem = entries.FirstOrDefault(item => item.Estimate.Id == selectedId) };
        AsTable(list, Column<EstimateChoice>("Estimate", 3, item => item.Estimate.Details.Name), Column<EstimateChoice>("Type", 1, item => item.Estimate.Details.Type.ToString()), Column<EstimateChoice>("Purpose", 3, item => item.Estimate.Details.Purpose));
        AutomationProperties.SetName(list, "Project estimates");
        var edit = Action("Edit estimate", () =>
        {
            if (list.SelectedItem is EstimateChoice item) EditEstimate(item.Estimate);
            return Task.CompletedTask;
        });
        var open = Action("Open estimate", () =>
        {
            if (list.SelectedItem is EstimateChoice item) ShowDraft(item.Estimate);
            return Task.CompletedTask;
        });
        var price = Action("Pricing and issue", () =>
        {
            if (list.SelectedItem is EstimateChoice item) ShowPrice(item.Estimate);
            return Task.CompletedTask;
        });
        var add = Action("New estimate", () => { EditEstimate(null); return Task.CompletedTask; }, true);
        var manual = Action("New manual estimate", () => { EditEstimate(null, EstimateStart.Manual); return Task.CompletedTask; });
        void UpdateActions()
        {
            open.IsEnabled = price.IsEnabled = list.SelectedItem is EstimateChoice;
            edit.IsEnabled = open.IsEnabled && !readOnly;
        }
        var split = Action("Split by trade", () =>
        {
            if (list.SelectedItem is EstimateChoice item) ShowSplit(item.Estimate);
            return Task.CompletedTask;
        });
        list.SelectionChanged += (_, _) => { UpdateActions(); split.IsEnabled = edit.IsEnabled; };
        UpdateActions();
        split.IsEnabled = edit.IsEnabled;
        if (!readOnly)
        {
            page.Children.Add(Actions(add, Action("Import takeoff…", ImportCadTakeoff)));
            var alternate = new Expander { Header = "Other estimate routes",
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(alternate, "Other estimate routes");
            alternate.Content = Actions(manual,
                Action("New estimate", () =>
                {
                    EditEstimate(null, EstimateStart.FrozenSpecifications);
                    return Task.CompletedTask;
                }));
            page.Children.Add(alternate);
            page.Children.Add(TradeEstimates(entries.Select(item => item.Estimate).ToArray()));
        }
        var register = WorkspaceSection("Estimate register");
        register.Children.Add(entries.Length == 0 ? EmptyState("documentation", "No estimates yet.") : list);
        if (entries.Length > 0) register.Children.Add(readOnly ? Actions(open, price) : Actions(open, price, edit, split));
        page.Children.Add(register);
        page.Children.Add(CadDrawingSection());
        estimateRegisterPage = Workspace.Content;
    }

    private void EditEstimate(Estimate? estimate, EstimateStart start = EstimateStart.BuildingItems)
    {
        var file = projectPath!;
        var owner = project!;
        if (estimate is null && start == EstimateStart.FrozenSpecifications && owner.Details.Profile.SpecificationsFrozenAt is null)
        {
            ShowSpecifications(startEstimate: true);
            return;
        }
        var fromElements = estimate is null && start == EstimateStart.BuildingItems;
        if (fromElements && !ElementEstimateDraft.HasMeasuredScope(owner.Details.Profile))
        {
            var setup = Show("estimate-edit", "Prepare the building-item estimate", EstimateBreadcrumbs());
            setup.Children.Add(Label("Set up the building and levels, enable its element families, save and assign project specifications, then record measurements."));
            setup.Children.Add(Actions(
                Action("Building and levels", () => { ShowBuildingSetup(); return Task.CompletedTask; }),
                Action("Elements and specifications", () => { ShowElements(); return Task.CompletedTask; }),
                Action("Measured elements", () => { ShowMeasuredElements(); return Task.CompletedTask; })));
            return;
        }
        var manual = start == EstimateStart.Manual;
        var initial = estimate?.Details ?? new EstimateDetails("", EstimateType.Detailed, "");
        var page = Show("estimate-edit", fromElements ? "New building-item estimate" : estimate is null ? "New estimate" : "Edit estimate", EstimateBreadcrumbs());
        if (fromElements) page.Children.Add(Label("This creates a separate draft from saved geometric quantities. Review contractual quantities and unresolved rates before issue."));
        var form = WorkspaceSection("Estimate details");
        page.Children.Add(form);
        var fields = FormFields(form);
        var name = AddText(fields, "Estimate name (required)", initial.Name);
        AutomationProperties.SetIsRequiredForForm(name, true);
        FocusWhenLoaded(name);
        var type = new ComboBox { Header = "Estimate type", ItemsSource = Enum.GetValues<EstimateType>(), SelectedItem = initial.Type,
            HorizontalAlignment = HorizontalAlignment.Stretch };
        fields.Children.Add(type);
        var purpose = AddText(fields, "Purpose", initial.Purpose);
        EstimateDetails Read() => new(name.Text, (EstimateType)type.SelectedItem, purpose.Text);
        hasPendingEdit = () => Read() != initial;
        SaveEditor = () =>
        {
            if (!CheckRequiredName(name, "Enter an estimate name.")) return Task.CompletedTask;
            var details = Read();
            if (fromElements)
            {
                ReviewElementEstimate(owner, file, details);
                return Task.CompletedTask;
            }
            var saved = estimate is not null ? workbook.SaveEstimate(file, estimate with { Details = details })
                : manual ? workbook.CreateEstimate(file, owner.Id, details)
                : workbook.CreateEstimateFromSpecifications(file, owner, details);
            // An estimate from the specifications goes on to the mapped items, where only dimensions are typed.
            if (estimate is null && !manual) ShowMappedUses(saved);
            else if (estimate is null) ShowDraft(saved);
            else ShowEstimates(saved.Id);
            ReportStatus(estimate is null && !manual ? "Estimate created from the frozen specifications." : "Estimate saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Cancel", () => { ShowEstimates(estimate?.Id); return Task.CompletedTask; }),
            Action(fromElements ? "Review measured scope" : estimate is null ? "Create estimate" : "Save estimate", SaveEditor, true));
    }

    private void ShowDraft(Estimate estimate, string? selected = null, bool focusWorkItem = false, DraftEstimate? restore = null)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var resources = workbook.OpenReadOnly(path).Resources;
        var page = Show("draft", $"{estimate.Details.Name} · Measurements", EstimateBreadcrumbs(), "Measurements",
            estimateTabContext: estimate);
        var editable = !readOnly && !draft.Approved;
        var history = DraftHistory(estimate.Id);
        MeasurementBook? book = null;
        history.Sync(draft.Version);
        // Saves the table and records what it replaced, so Undo can restore it. Edits that change nothing keep the history.
        DraftEstimate SaveTracked(DraftEstimate next)
        {
            discardedEdits.Remove(estimate.Id);
            return SaveDraftTracked(estimate, draft, next);
        }
        // Undo with unsaved edits on screen discards them and keeps them for Redo; otherwise it steps back through saved changes.
        async Task Undo()
        {
            if (book!.Changed())
            {
                discardedEdits[estimate.Id] = book.Read();
                ShowDraft(estimate, selected);
                ReportStatus("Discarded the unsaved edits. Redo brings them back.");
                return;
            }
            if (!history.CanUndo) { ReportStatus("Nothing to undo."); return; }
            await Replay(true);
        }
        async Task Redo()
        {
            if (discardedEdits.Remove(estimate.Id, out var kept))
            {
                ShowDraft(estimate, selected, restore: kept);
                ReportStatus("Brought back the unsaved edits.");
                return;
            }
            if (!history.CanRedo) { ReportStatus("Nothing to redo."); return; }
            await Replay(false);
        }
        // Undo and Redo save the earlier or later items as a new draft version, so approved history is never rewritten.
        async Task Replay(bool undo)
        {
            if (!await CanLeave()) return;
            discardedEdits.Remove(estimate.Id);
            var latest = workbook.ReadDraft(path, owner.Id, estimate.Id);
            if (history.Sync(latest.Version)) { ShowDraft(estimate, selected); ReportStatus("The measurements changed elsewhere, so undo history was cleared."); return; }
            var target = undo ? history.PeekUndo() : history.PeekRedo();
            var saved = workbook.SaveDraft(path, owner.Id, estimate.Id, latest with { Items = target.Items });
            if (undo) history.CommitUndo(latest, saved.Version); else history.CommitRedo(latest, saved.Version);
            ShowDraft(estimate, selected);
            ReportStatus(undo ? "Undid the last saved change." : "Redid the change.");
        }
        // The estimate's SOR rate version: chosen explicitly, else the edition its works already use, else the latest.
        var versions = rates.Versions().Where(RateCard.IsMainVersion).ToArray();
        var used = draft.Items.Select(item => resources.FirstOrDefault(entry => entry.Id == item.ResourceId
            && entry.Version == item.ResourceVersion)?.Edition).OfType<string>().Distinct().ToArray();
        var rateVersion = draft.PricingPolicy.RateVersion is { Length: > 0 } chosen ? chosen
            : used.FirstOrDefault(versions.Contains) ?? versions.LastOrDefault() ?? "";
        var initialRateVersion = rateVersion;
        DraftEstimate Current() => book!.Read() with { PricingPolicy = draft.PricingPolicy with { RateVersion = rateVersion } };
        book = MeasurementBook.ForEstimate(draft, resources, editable, (itemId, rowId) => _ = Run(() =>
        {
            // Save the table first so the row editor starts from what is on screen.
            var saved = SaveTracked(Current());
            var item = saved.Items.First(entry => entry.Id == itemId);
            EditMeasurement(estimate, saved, item, item.Rows.FirstOrDefault(row => row.Id == rowId));
            return Task.CompletedTask;
        }), itemId => _ = Run(() =>
        {
            var saved = SaveTracked(Current());
            EditAssembly(estimate, saved, saved.Items.First(entry => entry.Id == itemId));
            return Task.CompletedTask;
        }), shown: restore);
        if (editable)
        {
            SaveEditor = () =>
            {
                var saved = SaveTracked(Current());
                ShowDraft(estimate, selected);
                var issues = saved.Items.Sum(item => MeasurementCalculator.Calculate(item).Rows.Values.Count(row => row.Diagnostic is not null));
                ReportStatus(issues == 0 ? "Measurements saved." : $"Measurements saved. {issues} row(s) need attention.");
                return Task.CompletedTask;
            };
            hasPendingEdit = () => book.Changed() || rateVersion != initialRateVersion;
            var undoButton = Action("Undo", Undo);
            var redoButton = Action("Redo", Redo);
            redoButton.IsEnabled = history.CanRedo || discardedEdits.ContainsKey(estimate.Id);
            ToolTipService.SetToolTip(undoButton, "Discard unsaved edits, or restore the measurements as they were before the last save (Ctrl+Z outside a text box)");
            ToolTipService.SetToolTip(redoButton, "Bring back the edits you discarded, or the saved change you undid (Ctrl+Y outside a text box)");
            undoButton.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = Windows.System.VirtualKey.Z, Modifiers = Windows.System.VirtualKeyModifiers.Control });
            redoButton.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = Windows.System.VirtualKey.Y, Modifiers = Windows.System.VirtualKeyModifiers.Control });
            SetFormActions(undoButton, redoButton, Action("Save measurements", SaveEditor, true));
        }
        var versionPicker = new ComboBox { Header = "SOR rate version", ItemsSource = versions, SelectedItem = rateVersion,
            IsEnabled = editable, MinWidth = 200 };
        var takeoffButton = Action("Drawing takeoff", OpenTakeoff);
        takeoffButton.IsEnabled = editable;
        page.Children.Add(Actions(Action("Mapped items", () =>
        {
            if (editable && (book.Changed() || rateVersion != initialRateVersion)) SaveTracked(Current());
            ShowMappedUses(estimate);
            return Task.CompletedTask;
        }), Action("Linked quantities", () =>
        {
            if (editable && (book.Changed() || rateVersion != initialRateVersion)) SaveTracked(Current());
            ShowLinkedQuantities(estimate);
            return Task.CompletedTask;
        }), takeoffButton));
        if (editable) page.Children.Add(versionPicker);
        else if (rateVersion.Length > 0) page.Children.Add(Label($"SOR rate version · {rateVersion}"));
        var mixed = used.Where(edition => RateCard.IsMainVersion(edition) && edition != rateVersion).ToArray();
        if (mixed.Length > 0) page.Children.Add(Label($"Some items use SOR rates from {string.Join(", ", mixed)}."));
        if (!editable) page.Children.Add(Label(draft.Approved
            ? "This revision is approved. Start the next revision from Pricing and issue to change measurements."
            : "This project is open read-only."));
        versionPicker.SelectionChanged += (_, _) =>
        {
            if (versionPicker.SelectedItem is string choice) rateVersion = choice;
        };
        if (draft.Items.Count > 0) page.Children.Add(book.View);
        if (draft.Items.Count == 0) page.Children.Add(Label("No work items yet. Add a custom item below."));
        if (focusWorkItem && book.FirstInput(selected) is { } first) FocusWhenLoaded(first);
        if (editable)
        {
            page.Children.Add(TradePicker(estimate, items =>
            {
                // Keep unsaved measurement edits when adding items.
                var current = Current();
                SaveTracked(current with { Items = current.Items.Concat(items).ToArray() });
                ShowDraft(estimate, items[0].Id, focusWorkItem: true);
            }));
            page.Children.Add(MarketPicker("Add to estimate", (market, type) =>
            {
                var item = new DraftItem(Guid.NewGuid().ToString("N"), "Interiors", market.Trade, market.Description(type), market.Template,
                    null, null, []) { RateType = type, Pricing = new ItemPricing(market.BillingRate(type), MarketSource(type), 1, [], []) { ManualUnit = market.Unit } };
                var current = Current();
                SaveTracked(current with { Items = current.Items.Append(item).ToArray() });
                ShowDraft(estimate, item.Id, focusWorkItem: true);
            }));
            var add = new Expander { Header = "Add custom work item", IsExpanded = false };
            var form = new StackPanel { Spacing = 8 };
            add.Content = form;
            page.Children.Add(add);
            var package = AddText(form, "Package", "");
            var chapter = AddText(form, "Chapter", "");
            var specification = AddText(form, "Short description", "");
            var template = new ComboBox { Header = "Quantity template", ItemsSource = MeasurementTemplate.All, DisplayMemberPath = "Label", SelectedIndex = 0 };
            form.Children.Add(template);
            form.Children.Add(Action("Add work item", () =>
            {
                if (template.SelectedItem is not MeasurementTemplate kind) throw new ArgumentException("Select a quantity template.");
                if (!CheckRequiredName(specification, "Enter a description.")) return Task.CompletedTask;
                var item = new DraftItem(Guid.NewGuid().ToString("N"), package.Text.Trim(), chapter.Text.Trim(),
                    specification.Text.Trim(), kind.Key, null, null, []);
                // Keep unsaved measurement edits when adding an item.
                var current = Current();
                SaveTracked(current with { Items = current.Items.Append(item).ToArray() });
                ShowDraft(estimate, item.Id, focusWorkItem: true);
                return Task.CompletedTask;
            }, true));
        }
    }

    private readonly Dictionary<string, EditHistory<DraftEstimate>> draftHistories = [];
    // Unsaved table edits that Undo discarded, kept per estimate until Redo, a save or a saved-change undo replaces them.
    private readonly Dictionary<string, DraftEstimate> discardedEdits = [];

    /// <summary>Saves a draft and records the state it replaced so Undo can restore it. A save that changes no items keeps the history.</summary>
    private DraftEstimate SaveDraftTracked(Estimate estimate, DraftEstimate before, DraftEstimate next)
    {
        var history = DraftHistory(estimate.Id);
        var saved = workbook.SaveDraft(projectPath!, project!.Id, estimate.Id, next);
        if (MeasurementBook.SameItems(saved.Items, before.Items)) history.Rebase(saved.Version);
        else history.Record(before, saved.Version);
        return saved;
    }

    private EditHistory<DraftEstimate> DraftHistory(string estimateId) =>
        draftHistories.TryGetValue(estimateId, out var history) ? history : draftHistories[estimateId] = new EditHistory<DraftEstimate>();

    private void EditMeasurement(Estimate estimate, DraftEstimate draft, DraftItem item, MeasurementRow? existing)
    {
        var path = projectPath!;
        var owner = project!;
        var initial = existing ?? new MeasurementRow(Guid.NewGuid().ToString("N"), "", false, "1", "", "", "", "", "");
        var page = Show("measurement-edit", "Measurement row",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate, item.Id))], estimateTabContext: estimate);
        var details = WorkspaceSection("Description and calculation");
        var quantity = WorkspaceSection("Measurement inputs");
        page.Children.Add(SectionLayout(details, quantity));
        var description = AddText(details, "Location or description", initial.Description);
        FocusWhenLoaded(description);
        var deduct = new CheckBox { Content = "Deduct", IsChecked = initial.Deduct };
        quantity.Children.Add(deduct);
        var inputs = FormFields(quantity);
        var count = AddText(inputs, "Count", initial.Count);
        var dimensions = new[] { initial.A, initial.B, initial.C };
        var fields = MeasurementTemplate.Find(item.Template).Fields.Select((field, index) =>
            AddText(inputs, $"{field.Label} ({field.Unit})", dimensions[index])).ToArray();
        var formula = AddText(details, "Formula", initial.Formula);
        var notes = AddText(details, "Notes", initial.Notes);
        MeasurementRow Read() => initial with {
            Description = description.Text, Deduct = deduct.IsChecked == true, Count = count.Text,
            A = fields.ElementAtOrDefault(0)?.Text ?? initial.A, B = fields.ElementAtOrDefault(1)?.Text ?? initial.B,
            C = fields.ElementAtOrDefault(2)?.Text ?? initial.C, Formula = formula.Text, Notes = notes.Text
        };
        hasPendingEdit = () => Read() != initial;
        SaveEditor = () =>
        {
            var value = Read();
            var updated = item with { Rows = existing is null ? item.Rows.Append(value).ToArray()
                : item.Rows.Select(row => row.Id == value.Id ? value : row).ToArray() };
            SaveDraftTracked(estimate, draft, draft with { Items = draft.Items.Select(row => row.Id == item.Id ? updated : row).ToArray() });
            ShowDraft(estimate, item.Id, focusWorkItem: true);
            var result = MeasurementCalculator.Calculate(updated).Rows[value.Id];
            ReportStatus(result.Diagnostic is { } diagnostic
                ? $"Measurement saved with a diagnostic. {diagnostic}"
                : "Measurement saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Cancel", () => { ShowDraft(estimate, item.Id); return Task.CompletedTask; }),
            Action("Save measurement", SaveEditor, true));
    }

    private sealed record IssueChoice(string Label, ApprovedEstimate? Issue);

    private void ShowPrice(Estimate estimate, int? selectedRevision = null, bool focusRevision = false)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var resources = workbook.OpenReadOnly(path).Resources;
        var issues = workbook.ReadApprovals(path, owner.Id, estimate.Id);
        var issue = selectedRevision.HasValue ? issues.FirstOrDefault(item => item.Revision == selectedRevision)
            : draft.Approved ? issues.FirstOrDefault(item => item.Revision == draft.RevisionNumber) : null;
        var priced = issue?.Pricing ?? EstimatePricing.Calculate(draft, resources);
        var page = Show("price", $"{estimate.Details.Name} · Pricing and issue",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate))], "Pricing and issue",
            estimateTabContext: estimate);
        var choices = issues.Select(item => new IssueChoice($"Approved · Revision {item.Revision}", item)).ToList();
        if (!draft.Approved) choices.Insert(0, new IssueChoice($"Draft · Revision {draft.RevisionNumber}", null));
        var picker = new ComboBox { Header = "Revision", ItemsSource = choices, DisplayMemberPath = "Label",
            SelectedItem = choices.FirstOrDefault(item => item.Issue == issue) };
        picker.SelectionChanged += async (_, _) => await Run(() =>
        {
            if (picker.SelectedItem is IssueChoice selected) ShowPrice(estimate, selected.Issue?.Revision, focusRevision: true);
            return Task.CompletedTask;
        });
        page.Children.Add(picker);
        if (focusRevision) FocusWhenLoaded(picker);
        if (priced.Total is null) page.Children.Add(Label("Resolve pricing and measurement diagnostics before approval."));
        if (priced.Lines.Count > 0) page.Children.Add(PricingTable(priced));
        if (!readOnly && !draft.Approved && issue is null && draft.Items.Count > 0)
        {
            var rateItem = new ComboBox { Header = "Rate analysis work item", ItemsSource = draft.Items,
                DisplayMemberPath = "Description", SelectedIndex = 0 };
            page.Children.Add(rateItem);
            page.Children.Add(Action("Edit rate analysis", () =>
            {
                if (rateItem.SelectedItem is DraftItem item) EditRate(estimate, draft, item, resources);
                return Task.CompletedTask;
            }));
        }
        if (!readOnly && issue is null && priced.CanApprove)
        {
            var approver = AddText(page, "Approved by", owner.Details.Profile.CheckedBy);
            page.Children.Add(Action("Approve revision", async () =>
            {
                RequireRole(UserRole.Manager, "approve an estimate");
                var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Freeze the saved estimate revision?",
                    PrimaryButtonText = "Approve", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;
                workbook.Approve(path, owner.Id, estimate.Id, draft.Version, approver.Text);
                ShowPrice(estimate);
                ReportStatus($"Revision {draft.RevisionNumber} approved.");
            }, true));
        }
        if (!readOnly && !IsBuilder && draft.Approved)
            page.Children.Add(Action("Call for tender", () => { ShowTenders(); return Task.CompletedTask; }, true));
        if (!readOnly && draft.Approved && issue?.Revision == draft.RevisionNumber)
            page.Children.Add(Action("Start next revision", () =>
            {
                workbook.StartNextRevision(path, owner.Id, estimate.Id, draft.Version);
                ShowPrice(estimate);
                ReportStatus("Next draft revision started.");
                return Task.CompletedTask;
            }));
        if (issue is not null) page.Children.Add(RevisionReview(issue, issues));
        if (priced.Lines.Count == 0) return;
        page.Children.Add(SectionHeading("Export estimate"));
        var withRates = new CheckBox { Content = "Include rates and amounts", IsChecked = priced.CanApprove, IsEnabled = priced.CanApprove };
        page.Children.Add(withRates);
        if (!priced.CanApprove) page.Children.Add(Label("Rates and amounts can be exported once pricing and measurement issues are resolved."));
        page.Children.Add(Actions(
            Action("Excel…", () => Export(".xlsx")), Action("PDF…", () => Export(".pdf")),
            Action("CSV…", () => Export(".csv")), Action("JSON…", () => Export(".json"))));
        async Task Export(string extension)
        {
            var includeRates = withRates.IsChecked == true;
            var output = await PickSave(extension, ReportLabel(extension), Coded($"{owner.Details.Name} - {estimate.Details.Name}"));
            if (output is null) return;
            var reported = issue?.Draft ?? draft;
            var context = new EstimateExport.ReportContext(issue?.Project.Details ?? owner.Details,
                issue?.Estimate ?? estimate.Details, reported, issue?.ApprovedBy, EstimateExport.RateBasisOf(reported, resources));
            await Working("Exporting…", () => EstimateExport.Write(output, $"{context.Project.Name} · {context.Estimate.Name}",
                issue is null ? $"DRAFT · Revision {draft.RevisionNumber}" : $"APPROVED · Revision {issue.Revision}",
                priced, includeRates, context));
            Exported(output);
        }
    }

    private static ScrollViewer PricingTable(PricedEstimate priced)
    {
        GridLength[] widths = [new(96), new(1, GridUnitType.Star), new(108), new(126), new(100), new(110), new(148)];
        var table = new StackPanel();
        AddRow(["Code", "Description", "Measured quantity", "Billing quantity",
            $"Rate (₹)", $"Amount (₹)", "Status"], header: true);
        foreach (var line in priced.Lines)
            AddRow([line.Code, line.Description, Quantity(line.Quantity, line.QuantityUnit),
                Quantity(line.PricingQuantity, line.PricingUnit), Number(line.Rate), Number(line.Amount), line.Status]);
        if (priced.Total is { } total)
        {
            var footer = Row();
            footer.Children.Add(MeasurementBook.Cell(MeasurementBook.Text("Total", true), 0, header: true, span: 5));
            footer.Children.Add(MeasurementBook.Cell(MeasurementBook.Text($"₹ {MeasurementBook.Money(total)}", true), 5,
                header: true, span: 2, right: true));
            table.Children.Add(footer);
        }
        var scroller = Wide(table, 900);
        AutomationProperties.SetName(scroller, "Estimate pricing table");
        return scroller;

        Grid Row()
        {
            var row = new Grid();
            foreach (var width in widths) row.ColumnDefinitions.Add(new() { Width = width });
            return row;
        }

        void AddRow(string[] cells, bool header = false)
        {
            var row = Row();
            for (var column = 0; column < cells.Length; column++)
                row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(cells[column], header), column,
                    header: header, right: column is >= 2 and <= 5));
            table.Children.Add(row);
        }

        static string Number(decimal? value) => MeasurementBook.Money(value);
        static string Quantity(decimal? value, string unit) => value is { } number ? $"{MeasurementBook.Money(number)} {unit}" : "—";
    }

    private void EditRate(Estimate estimate, DraftEstimate draft, DraftItem item, IReadOnlyList<WorkDefinition> resources)
    {
        var file = projectPath!;
        var owner = project!;
        var page = Show("rate-analysis", "Rate analysis",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate)),
                new("Pricing and issue", () => ShowPrice(estimate))], estimateTabContext: estimate);
        page.Children.Add(Label(item.Description));
        var current = item.Pricing ?? new ItemPricing(null, "", 1, [], []);
        var rounding = WorkspaceSection("Currency and rounding");
        var manualRate = WorkspaceSection("Manual rate and output basis");
        var componentSection = WorkspaceSection("Components");
        var markupSection = WorkspaceSection("Markups");
        page.Children.Add(SectionLayout(rounding, manualRate));
        page.Children.Add(Compose(WorkspaceComposition.MainAndAside, componentSection, markupSection));
        var roundingFields = FormFields(rounding);
        var rateFields = FormFields(manualRate);
        var currency = AddText(roundingFields, "Currency", Rupee.Name);
        currency.IsReadOnly = true;
        var decimals = AddText(roundingFields, "Decimal places", draft.PricingPolicy.Decimals.ToString(CultureInfo.InvariantCulture));
        var startType = RateTypes.Of(item);
        var rateType = AddChoice(rateFields, "Rate type", startType.Label(), RateTypes.All.Select(value => value.Label()));
        var manual = AddText(rateFields, "Manual rate (optional)", FormatRate(current.ManualRate));
        var unit = AddText(rateFields, "Manual rate unit", current.ManualUnit ?? "");
        var reason = AddText(rateFields, "Rate or zero reason", current.Reason);
        var basis = AddText(rateFields, "Analysis output basis", FormatRate(current.Basis));
        var components = current.Components.ToList();
        var markups = current.Markups.ToList();
        var componentList = new ListView { MaxHeight = 170 };
        var markupList = new ListView { MaxHeight = 130 };
        AsTable(componentList, Column<string>("Component and consumption", 1, row => row));
        AsTable(markupList, Column<string>("Markup", 1, row => row));
        var choices = new ComboBox { Header = "Pinned component", ItemsSource = resources.Where(resource => resource.Rate.Length > 0
            && resource.Catalogue is "Materials" or "Labour" or "Machinery").ToArray(), DisplayMemberPath = "Label", MaxWidth = 640 };
        var nested = new ComboBox { Header = "Nested work item", ItemsSource = draft.Items.Where(other => other.Id != item.Id).ToArray(),
            DisplayMemberPath = "Description", MaxWidth = 640 };
        var componentFields = FormFields(componentSection);
        componentFields.Children.Add(choices);
        componentFields.Children.Add(nested);
        var componentUnit = AddText(componentFields, "Component billing unit", "");
        var consumption = AddText(componentFields, "Component consumption", "");
        Button removeComponent = null!, removeMarkup = null!;
        removeComponent = Action("Remove", () =>
        {
            if (componentList.SelectedIndex >= 0) components.RemoveAt(componentList.SelectedIndex);
            UpdateLists();
            return Task.CompletedTask;
        });
        removeMarkup = Action("Remove", () =>
        {
            if (markupList.SelectedIndex >= 0) markups.RemoveAt(markupList.SelectedIndex);
            UpdateLists();
            return Task.CompletedTask;
        });
        componentList.SelectionChanged += (_, _) => removeComponent.IsEnabled = componentList.SelectedIndex >= 0;
        markupList.SelectionChanged += (_, _) => removeMarkup.IsEnabled = markupList.SelectedIndex >= 0;
        componentSection.Children.Add(Actions(Action("Add component", () =>
        {
            if (choices.SelectedItem is not WorkDefinition resource) throw new ArgumentException("Select a pinned component.");
            var selectedUnit = componentUnit.Text.Trim().Length > 0 ? componentUnit.Text.Trim() : resource.Unit;
            if (selectedUnit.Length == 0) throw new ArgumentException("Enter the component billing unit.");
            components.Add(new(resource.Id, resource.Version, ParseNumber(consumption.Text, "consumption"), selectedUnit));
            UpdateLists();
            return Task.CompletedTask;
        }), Action("Add nested rate", () =>
        {
            if (nested.SelectedItem is not DraftItem work) throw new ArgumentException("Select a nested work item.");
            var selectedUnit = componentUnit.Text.Trim().Length > 0 ? componentUnit.Text.Trim() : MeasurementTemplate.Find(work.Template).Unit;
            components.Add(new("", 0, ParseNumber(consumption.Text, "consumption"), selectedUnit) { NestedItemId = work.Id });
            UpdateLists();
            return Task.CompletedTask;
        }), removeComponent));
        var componentLabel = Label("Rate components");
        AutomationProperties.SetLabeledBy(componentList, componentLabel);
        componentSection.Children.Add(componentLabel);
        componentSection.Children.Add(componentList);
        var markupFields = FormFields(markupSection);
        var markupName = AddText(markupFields, "Markup name", "");
        var markupPercent = AddText(markupFields, "Markup percent", "");
        markupSection.Children.Add(Actions(Action("Add markup", () =>
        {
            if (!CheckRequiredName(markupName, "Enter a markup name.")) return Task.CompletedTask;
            markups.Add(new(markupName.Text.Trim(), ParseNumber(markupPercent.Text, "markup percent")));
            UpdateLists();
            return Task.CompletedTask;
        }), removeMarkup));
        var markupLabel = Label("Rate markups");
        AutomationProperties.SetLabeledBy(markupList, markupLabel);
        markupSection.Children.Add(markupLabel);
        markupSection.Children.Add(markupList);
        void UpdateLists()
        {
            componentList.ItemsSource = components.Select(component => component.NestedItemId is { } id
                ? $"{draft.Items.FirstOrDefault(work => work.Id == id)?.Description ?? id} · {component.Consumption} {component.Unit}"
                : $"{resources.FirstOrDefault(resource => resource.Id == component.ResourceId && resource.Version == component.Version)?.Name ?? component.ResourceId} · {component.Consumption} {component.Unit}").ToArray();
            markupList.ItemsSource = markups.Select(markup => $"{markup.Name} · {markup.Percent}%").ToArray();
            removeComponent.IsEnabled = componentList.SelectedIndex >= 0;
            removeMarkup.IsEnabled = markupList.SelectedIndex >= 0;
        }
        UpdateLists();
        hasPendingEdit = () => (string)rateType.SelectedItem != startType.Label() || manual.Text != FormatRate(current.ManualRate) || unit.Text != (current.ManualUnit ?? "")
            || reason.Text != current.Reason || basis.Text != FormatRate(current.Basis)
            || decimals.Text != draft.PricingPolicy.Decimals.ToString(CultureInfo.InvariantCulture)
            || !components.SequenceEqual(current.Components) || !markups.SequenceEqual(current.Markups);
        SaveEditor = () =>
        {
            var rate = manual.Text.Trim().Length == 0 ? (decimal?)null : ParseNumber(manual.Text, "manual rate");
            if (rate is not null && components.Count > 0) throw new ArgumentException("Choose either a manual rate or component analysis.");
            if (markups.Count > 0 && components.Count == 0) throw new ArgumentException("Add components before applying markups.");
            if (!int.TryParse(decimals.Text, CultureInfo.InvariantCulture, out var precision))
                throw new ArgumentException("Enter the number of decimal places.");
            var settings = new ItemPricing(rate, reason.Text.Trim(), ParseNumber(basis.Text, "analysis basis"), components.ToArray(), markups.ToArray())
                { ManualUnit = unit.Text.Trim() };
            var chosen = RateTypes.Parse((string)rateType.SelectedItem);
            if (chosen != startType && rate is not null && rate == current.ManualRate)
                throw new ArgumentException($"Enter the {chosen.Label().ToLowerInvariant()} rate; the present rate is for {startType.Label().ToLowerInvariant()}.");
            // An item whose type is left alone keeps its own wording.
            var typed = chosen == startType ? item with { Pricing = settings }
                : item with { Pricing = settings, RateType = chosen, Description = RateTypes.Describe(item.Description, chosen) };
            var change = draft with
            {
                PricingPolicy = (draft.PricingPolicy with { Currency = Rupee.Code }) with { Decimals = precision },
                Items = draft.Items.Select(work => work.Id == item.Id ? typed : work).ToArray()
            };
            EstimatePricing.Calculate(change, resources);
            SaveDraftTracked(estimate, draft, change);
            ShowPrice(estimate);
            ReportStatus("Rate analysis saved.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Cancel", () => { ShowPrice(estimate); return Task.CompletedTask; }),
            Action("Save rate analysis", SaveEditor, true));
    }

    private static decimal ParseNumber(string text, string label) => decimal.TryParse(text.Trim(),
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
        ? value : throw new ArgumentException($"Enter {label} as a decimal using a point.");
}
