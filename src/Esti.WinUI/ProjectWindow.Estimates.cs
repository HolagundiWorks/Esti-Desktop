using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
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
        add.IsEnabled = !readOnly;
        void UpdateActions()
        {
            open.IsEnabled = price.IsEnabled = list.SelectedItem is EstimateChoice;
            edit.IsEnabled = open.IsEnabled && !readOnly;
        }
        list.SelectionChanged += (_, _) => UpdateActions();
        UpdateActions();
        page.Children.Add(Actions(add, edit, open, price));
        page.Children.Add(entries.Length == 0 ? Label("No estimates in this workbook.") : list);
    }

    private void EditEstimate(Estimate? estimate)
    {
        var file = projectPath!;
        var owner = project!;
        if (estimate is null && owner.Details.Profile.SpecificationsFrozenAt is null)
        {
            ShowSpecifications(startEstimate: true);
            return;
        }
        var initial = estimate?.Details ?? new EstimateDetails("", EstimateType.Detailed, "");
        var page = Show("estimate-edit", estimate is null ? "New estimate" : "Edit estimate", EstimateBreadcrumbs());
        var name = AddText(page, "Estimate name (required)", initial.Name);
        AutomationProperties.SetIsRequiredForForm(name, true);
        FocusWhenLoaded(name);
        var type = new ComboBox { Header = "Estimate type", ItemsSource = Enum.GetValues<EstimateType>(), SelectedItem = initial.Type };
        page.Children.Add(type);
        var purpose = AddText(page, "Purpose", initial.Purpose);
        EstimateDetails Read() => new(name.Text, (EstimateType)type.SelectedItem, purpose.Text);
        hasPendingEdit = () => Read() != initial;
        SaveEditor = () =>
        {
            if (!CheckRequiredName(name, "Enter an estimate name.")) return Task.CompletedTask;
            var details = Read();
            var saved = estimate is null ? workbook.CreateEstimateFromSpecifications(file, owner, details)
                : workbook.SaveEstimate(file, estimate with { Details = details });
            if (estimate is null) ShowDraft(saved);
            else ShowEstimates(saved.Id);
            ReportStatus(estimate is null ? "Estimate created from the frozen specifications." : "Estimate saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Actions(Action(estimate is null ? "Create estimate" : "Save estimate", SaveEditor, true),
            Action("Cancel", () => { ShowEstimates(estimate?.Id); return Task.CompletedTask; })));
    }

    private void ShowDraft(Estimate estimate, string? selected = null, bool focusWorkItem = false)
    {
        var path = projectPath!;
        var owner = project!;
        var draft = workbook.ReadDraft(path, owner.Id, estimate.Id);
        var resources = workbook.OpenReadOnly(path).Resources;
        var page = Show("draft", $"{estimate.Details.Name} · Measurements", EstimateBreadcrumbs(), "Measurements");
        var editable = !readOnly && !draft.Approved;
        // The estimate's SOR rate version: chosen explicitly, else the edition its works already use, else the latest.
        var versions = rates.Versions().Where(RateCard.IsMainVersion).ToArray();
        var used = draft.Items.Select(item => resources.FirstOrDefault(entry => entry.Id == item.ResourceId
            && entry.Version == item.ResourceVersion)?.Edition).OfType<string>().Distinct().ToArray();
        var rateVersion = draft.PricingPolicy.RateVersion is { Length: > 0 } chosen ? chosen
            : used.FirstOrDefault(versions.Contains) ?? versions.LastOrDefault() ?? "";
        MeasurementBook? book = null;
        DraftEstimate Current() => book!.Read() with { PricingPolicy = draft.PricingPolicy with { RateVersion = rateVersion } };
        book = MeasurementBook.ForEstimate(draft, resources, editable, (itemId, rowId) => _ = Run(() =>
        {
            // Save the table first so the row editor starts from what is on screen.
            var saved = workbook.SaveDraft(path, owner.Id, estimate.Id, Current());
            var item = saved.Items.First(entry => entry.Id == itemId);
            EditMeasurement(estimate, saved, item, item.Rows.FirstOrDefault(row => row.Id == rowId));
            return Task.CompletedTask;
        }));
        var commands = new List<Button>
        {
            Action("Back to estimates", () => { ShowEstimates(estimate.Id); return Task.CompletedTask; }),
            Action("Pricing and issue", () => { ShowPrice(estimate); return Task.CompletedTask; })
        };
        if (editable)
        {
            SaveEditor = () =>
            {
                var saved = workbook.SaveDraft(path, owner.Id, estimate.Id, Current());
                ShowDraft(estimate, selected);
                var issues = saved.Items.Sum(item => MeasurementCalculator.Calculate(item).Rows.Values.Count(row => row.Diagnostic is not null));
                ReportStatus(issues == 0 ? "Measurements saved." : $"Measurements saved. {issues} row(s) need attention.");
                return Task.CompletedTask;
            };
            hasPendingEdit = () => book.Changed() || rateVersion != draft.PricingPolicy.RateVersion;
            commands.Insert(0, Action("Save measurements", SaveEditor, true));
        }
        page.Children.Add(Actions([.. commands]));
        var versionPicker = new ComboBox { Header = "SOR rate version", ItemsSource = versions, SelectedItem = rateVersion,
            IsEnabled = editable, MinWidth = 200 };
        page.Children.Add(versionPicker);
        var mixed = used.Where(edition => edition != rateVersion).ToArray();
        page.Children.Add(Label(mixed.Length == 0
            ? $"New work items are priced from the {rateVersion} SOR. Billing uses the contractor's agreement version."
            : $"New work items are priced from the {rateVersion} SOR. Some items still use {string.Join(", ", mixed)} rates."));
        if (!editable) page.Children.Add(Label(draft.Approved
            ? "This revision is approved. Start the next revision from Pricing and issue to change measurements."
            : "This workbook is open read-only."));
        if (editable)
        {
            // Double-clicking an item in the SOR reference window adds it here, keeping unsaved measurements.
            sorTargetVersion = rateVersion;
            sorReference?.UseVersion(rateVersion);
            sorTarget = (row, version) =>
            {
                var unit = row.Get("unit");
                if (MeasurementTemplate.ForRateUnit(unit).Count == 0)
                    return Task.FromResult($"{row.Code} has the unit \"{unit}\", which cannot be measured. Choose another item.");
                var work = RateCard.EstimateWork(row, version);
                if (!resources.Any(entry => entry.Id == work.Id && entry.Version == work.Version))
                    workbook.PinResource(path, owner.Id, work);
                var template = MeasurementTemplate.Suggest(unit, string.Join(" ", row.Parents.Append(row.Description)));
                var chapterName = rates.Chapters.TryGetValue(row.Chapter, out var name) ? MeasurementBook.Reflow(name) : "";
                var item = new DraftItem(Guid.NewGuid().ToString("N"), "", chapterName, MeasurementBook.Reflow(row.Description),
                    template.Key, work.Id, work.Version, []);
                var current = Current();
                workbook.SaveDraft(path, owner.Id, estimate.Id, current with { Items = current.Items.Append(item).ToArray() });
                ShowDraft(estimate, item.Id, focusWorkItem: true);
                var note = version == rateVersion ? "" : $" It is priced at {version}, not the estimate's {rateVersion}.";
                var added = $"Added {row.Code} to {estimate.Details.Name} as {template.Label.ToLowerInvariant()} ({string.Join(" × ", template.Fields.Select(field => field.Label))}).{note}";
                ReportStatus(added);
                return Task.FromResult(added);
            };
            var reference = Action("Open SOR reference", () => { OpenSorReference(this, new RoutedEventArgs()); return Task.CompletedTask; }, draft.Items.Count == 0);
            page.Children.Add(new StackPanel { Spacing = 6, Children =
            {
                Label("Add SOR items from the SOR reference window: double-click an item to add it here. Its unit sets the measurement columns."),
                Actions(reference)
            } });
        }
        if (draft.Items.Count > 0) page.Children.Add(book.View);
        if (draft.Items.Count == 0) page.Children.Add(Label("No work items yet. Add them from the SOR reference, or add a custom item below."));
        if (focusWorkItem && book.FirstInput(selected) is { } first) FocusWhenLoaded(first);
        if (editable)
        {
            var add = new Expander { Header = "Add custom or searched work item", IsExpanded = false };
            var form = new StackPanel { Spacing = 8 };
            add.Content = form;
            page.Children.Add(add);
            var package = AddText(form, "Package", "");
            var chapter = AddText(form, "Chapter", "");
            var specification = AddText(form, "Short description (optional for SOR work)", "");
            // SOR works of the estimate's rate version. Choosing one pins it to the project at that version.
            var catalogue = rates.HasVersion(rateVersion) ? LoadWork(rateVersion) : [];
            var search = AddText(form, $"Find SOR work in {rateVersion} by code or text", "");
            var sor = new ComboBox { Header = "SOR work", DisplayMemberPath = "Label", MaxWidth = 700, HorizontalAlignment = HorizontalAlignment.Stretch };
            form.Children.Add(FormColumn(sor));
            void FindWork()
            {
                var query = search.Text.Trim();
                sor.ItemsSource = catalogue.Where(choice => query.Length == 0 || choice.Row.Code.StartsWith(query, StringComparison.OrdinalIgnoreCase)
                    || choice.Row.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || choice.Row.Parents.Any(text => text.Contains(query, StringComparison.OrdinalIgnoreCase))).Take(75).ToArray();
                sor.SelectedIndex = -1;
            }
            search.TextChanged += (_, _) => FindWork();
            FindWork();
            var template = new ComboBox { Header = "Quantity template", ItemsSource = MeasurementTemplate.All, DisplayMemberPath = "Label", SelectedIndex = 0 };
            form.Children.Add(template);
            versionPicker.SelectionChanged += (_, _) =>
            {
                if (versionPicker.SelectedItem is not string choice || choice == rateVersion) return;
                rateVersion = choice;
                catalogue = rates.HasVersion(rateVersion) ? LoadWork(rateVersion) : [];
                search.Header = $"Find SOR work in {rateVersion} by code or text";
                FindWork();
            };
            // The unit of the SOR work decides the dimensions: m³ → L × B × H, floors → L × B, wall finishes → L × H.
            sor.SelectionChanged += (_, _) =>
            {
                var unit = sor.SelectedItem is WorkChoice choice ? choice.Row.Get("unit") : null;
                var choices = unit is null ? MeasurementTemplate.All : MeasurementTemplate.ForRateUnit(unit);
                template.ItemsSource = choices.Count > 0 ? choices : MeasurementTemplate.All;
                template.SelectedItem = sor.SelectedItem is WorkChoice work
                    ? MeasurementTemplate.Suggest(unit!, string.Join(" ", work.Row.Parents.Append(work.Row.Description)))
                    : MeasurementTemplate.All[0];
            };
            form.Children.Add(Action("Add work item", () =>
            {
                if (template.SelectedItem is not MeasurementTemplate kind) throw new ArgumentException("Select a quantity template.");
                var choice = sor.SelectedItem as WorkChoice;
                if (choice is null && !CheckRequiredName(specification, "Enter a description or choose an SOR work."))
                    return Task.CompletedTask;
                WorkDefinition? work = null;
                if (choice is not null)
                {
                    work = RateCard.EstimateWork(choice.Row, rateVersion);
                    if (!resources.Any(entry => entry.Id == work.Id && entry.Version == work.Version))
                        workbook.PinResource(path, owner.Id, work);
                }
                var description = specification.Text.Trim().Length > 0 ? specification.Text.Trim() : choice!.Row.Description.Trim();
                var item = new DraftItem(Guid.NewGuid().ToString("N"), package.Text.Trim(), chapter.Text.Trim(),
                    description, kind.Key, work?.Id, work?.Version, []);
                // Keep unsaved measurement edits when adding an item.
                var current = Current();
                workbook.SaveDraft(path, owner.Id, estimate.Id, current with { Items = current.Items.Append(item).ToArray() });
                ShowDraft(estimate, item.Id, focusWorkItem: true);
                return Task.CompletedTask;
            }, true));
        }
    }

    private void EditMeasurement(Estimate estimate, DraftEstimate draft, DraftItem item, MeasurementRow? existing)
    {
        var path = projectPath!;
        var owner = project!;
        var initial = existing ?? new MeasurementRow(Guid.NewGuid().ToString("N"), "", false, "1", "", "", "", "", "");
        var page = Show("measurement-edit", "Measurement row",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate, item.Id))]);
        var description = AddText(page, "Location or description", initial.Description);
        FocusWhenLoaded(description);
        var deduct = new CheckBox { Content = "Deduct", IsChecked = initial.Deduct };
        page.Children.Add(deduct);
        var count = AddText(page, "Count", initial.Count);
        var dimensions = new[] { initial.A, initial.B, initial.C };
        var fields = MeasurementTemplate.Find(item.Template).Fields.Select((field, index) =>
            AddText(page, $"{field.Label} ({field.Unit})", dimensions[index])).ToArray();
        var formula = AddText(page, "Formula", initial.Formula);
        var notes = AddText(page, "Notes", initial.Notes);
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
            workbook.SaveDraft(path, owner.Id, estimate.Id, draft with { Items = draft.Items.Select(row => row.Id == item.Id ? updated : row).ToArray() });
            ShowDraft(estimate, item.Id, focusWorkItem: true);
            var result = MeasurementCalculator.Calculate(updated).Rows[value.Id];
            ReportStatus(result.Diagnostic is { } diagnostic
                ? $"Measurement saved with a diagnostic. {diagnostic}"
                : "Measurement saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Actions(Action("Save measurement", SaveEditor, true),
            Action("Cancel", () => { ShowDraft(estimate, item.Id); return Task.CompletedTask; })));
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
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate))], "Pricing and issue");
        var choices = issues.Select(item => new IssueChoice($"Approved · Revision {item.Revision}", item)).ToList();
        if (!draft.Approved) choices.Insert(0, new IssueChoice($"Draft · Revision {draft.RevisionNumber}", null));
        var picker = new ComboBox { Header = "Revision", ItemsSource = choices, DisplayMemberPath = "Label",
            SelectedItem = choices.FirstOrDefault(item => item.Issue == issue) };
        picker.SelectionChanged += async (_, _) => await Run(() =>
        {
            if (picker.SelectedItem is IssueChoice selected) ShowPrice(estimate, selected.Issue?.Revision, focusRevision: true);
            return Task.CompletedTask;
        });
        page.Children.Add(Actions(Action("Back to measurements", () => { ShowDraft(estimate); return Task.CompletedTask; })));
        page.Children.Add(picker);
        if (focusRevision) FocusWhenLoaded(picker);
        page.Children.Add(Label(priced.Total is {} total ? $"{priced.Policy.Currency} {total:N2}"
            : "Resolve pricing and measurement diagnostics before approval."));
        foreach (var line in priced.Lines)
            page.Children.Add(Label($"{line.Code} {line.Description}\nQuantity {line.Quantity} {line.QuantityUnit} · Billing quantity {line.PricingQuantity} {line.PricingUnit} · Rate {line.Rate} · Amount {line.Amount} · {line.Status}"));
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
                var dialog = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = "Freeze the saved estimate revision?",
                    PrimaryButtonText = "Approve", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
                workbook.Approve(path, owner.Id, estimate.Id, draft.Version, approver.Text);
                ShowPrice(estimate);
                ReportStatus($"Revision {draft.RevisionNumber} approved.");
            }, true));
        }
        if (!readOnly && draft.Approved && issue?.Revision == draft.RevisionNumber)
            page.Children.Add(Action("Start next revision", () =>
            {
                workbook.StartNextRevision(path, owner.Id, estimate.Id, draft.Version);
                ShowPrice(estimate);
                ReportStatus("Next draft revision started.");
                return Task.CompletedTask;
            }));
        if (priced.Lines.Count == 0) return;
        page.Children.Add(SectionHeading("Export estimate"));
        var withRates = new CheckBox { Content = "Include rates and amounts", IsChecked = priced.CanApprove, IsEnabled = priced.CanApprove };
        page.Children.Add(withRates);
        if (!priced.CanApprove) page.Children.Add(Label("Rates and amounts can be exported once pricing and measurement issues are resolved."));
        page.Children.Add(Actions(
            Action("Export to Excel…", () => Export(".xlsx"), true), Action("Export to PDF…", () => Export(".pdf")),
            Action("CSV…", () => Export(".csv")), Action("JSON…", () => Export(".json"))));
        async Task Export(string extension)
        {
            var includeRates = withRates.IsChecked == true;
            var output = await PickSave(extension, ReportLabel(extension), $"{owner.Details.Name} - {estimate.Details.Name}");
            if (output is null) return;
            var reported = issue?.Draft ?? draft;
            var context = new EstimateExport.ReportContext(issue?.Project.Details ?? owner.Details,
                issue?.Estimate ?? estimate.Details, reported, issue?.ApprovedBy, EstimateExport.RateBasisOf(reported, resources));
            await Task.Run(() => EstimateExport.Write(output, $"{context.Project.Name} · {context.Estimate.Name}",
                issue is null ? $"DRAFT · Revision {draft.RevisionNumber}" : $"APPROVED · Revision {issue.Revision}",
                priced, includeRates, context));
            await Exported(output);
        }
    }

    private void EditRate(Estimate estimate, DraftEstimate draft, DraftItem item, IReadOnlyList<WorkDefinition> resources)
    {
        var file = projectPath!;
        var owner = project!;
        var page = Show("rate-analysis", "Rate analysis",
            [.. EstimateBreadcrumbs(), new("Measurements", () => ShowDraft(estimate)),
                new("Pricing and issue", () => ShowPrice(estimate))]);
        page.Children.Add(Label(item.Description));
        var current = item.Pricing ?? new ItemPricing(null, "", 1, [], []);
        var currency = AddText(page, "Currency", draft.PricingPolicy.Currency);
        var decimals = AddText(page, "Decimal places", draft.PricingPolicy.Decimals.ToString(CultureInfo.InvariantCulture));
        var round = new CheckBox { Content = "Round midpoint away from zero", IsChecked = draft.PricingPolicy.RoundAwayFromZero };
        page.Children.Add(round);
        var manual = AddText(page, "Manual rate (optional)", FormatRate(current.ManualRate));
        var unit = AddText(page, "Manual rate unit", current.ManualUnit ?? "");
        var reason = AddText(page, "Rate or zero reason", current.Reason);
        var basis = AddText(page, "Analysis output basis", FormatRate(current.Basis));
        var components = current.Components.ToList();
        var markups = current.Markups.ToList();
        var componentList = new ListView { MaxHeight = 170 };
        var markupList = new ListView { MaxHeight = 130 };
        var choices = new ComboBox { Header = "Pinned component", ItemsSource = resources.Where(resource => resource.Rate.Length > 0
            && resource.Catalogue is "Materials" or "Labour" or "Machinery").ToArray(), DisplayMemberPath = "Label", MaxWidth = 640 };
        var nested = new ComboBox { Header = "Nested work item", ItemsSource = draft.Items.Where(other => other.Id != item.Id).ToArray(),
            DisplayMemberPath = "Description", MaxWidth = 640 };
        page.Children.Add(choices);
        page.Children.Add(nested);
        var componentUnit = AddText(page, "Component billing unit", "");
        var consumption = AddText(page, "Component consumption", "");
        Button removeComponent = null!, removeMarkup = null!;
        removeComponent = Action("Remove selected component", () =>
        {
            if (componentList.SelectedIndex >= 0) components.RemoveAt(componentList.SelectedIndex);
            UpdateLists();
            return Task.CompletedTask;
        });
        removeMarkup = Action("Remove selected markup", () =>
        {
            if (markupList.SelectedIndex >= 0) markups.RemoveAt(markupList.SelectedIndex);
            UpdateLists();
            return Task.CompletedTask;
        });
        componentList.SelectionChanged += (_, _) => removeComponent.IsEnabled = componentList.SelectedIndex >= 0;
        markupList.SelectionChanged += (_, _) => removeMarkup.IsEnabled = markupList.SelectedIndex >= 0;
        page.Children.Add(Actions(Action("Add component", () =>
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
        page.Children.Add(componentLabel);
        page.Children.Add(componentList);
        var markupName = AddText(page, "Markup name", "");
        var markupPercent = AddText(page, "Markup percent", "");
        page.Children.Add(Actions(Action("Add markup", () =>
        {
            if (!CheckRequiredName(markupName, "Enter a markup name.")) return Task.CompletedTask;
            markups.Add(new(markupName.Text.Trim(), ParseNumber(markupPercent.Text, "markup percent")));
            UpdateLists();
            return Task.CompletedTask;
        }), removeMarkup));
        var markupLabel = Label("Rate markups");
        AutomationProperties.SetLabeledBy(markupList, markupLabel);
        page.Children.Add(markupLabel);
        page.Children.Add(markupList);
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
        hasPendingEdit = () => manual.Text != FormatRate(current.ManualRate) || unit.Text != (current.ManualUnit ?? "")
            || reason.Text != current.Reason || basis.Text != FormatRate(current.Basis)
            || currency.Text != draft.PricingPolicy.Currency || decimals.Text != draft.PricingPolicy.Decimals.ToString(CultureInfo.InvariantCulture)
            || round.IsChecked != draft.PricingPolicy.RoundAwayFromZero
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
            var change = draft with
            {
                PricingPolicy = new PricingPolicy(currency.Text.Trim().ToUpperInvariant(), precision, round.IsChecked == true),
                Items = draft.Items.Select(work => work.Id == item.Id ? work with { Pricing = settings } : work).ToArray()
            };
            EstimatePricing.Calculate(change, resources);
            workbook.SaveDraft(file, owner.Id, estimate.Id, change);
            ShowPrice(estimate);
            ReportStatus("Rate analysis saved.");
            return Task.CompletedTask;
        };
        page.Children.Add(Actions(Action("Save rate analysis", SaveEditor, true),
            Action("Cancel", () => { ShowPrice(estimate); return Task.CompletedTask; })));
    }

    private static decimal ParseNumber(string text, string label) => decimal.TryParse(text.Trim(),
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
        ? value : throw new ArgumentException($"Enter {label} as a decimal using a point.");
}
