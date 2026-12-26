using System.Globalization;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// Additional work: the contractor raises and submits it, the office checks it and records the client's decision, and a
/// .estiwork file carries it between them.
/// </summary>
public sealed partial class ProjectWindow
{
    private sealed record AgreedChoice(AgreementWork? Work, string Label);

    private IReadOnlyList<AdditionalWork> AdditionalWorks => project?.Details.Profile.AdditionalWorks ?? [];

    private static string TodayText => DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private void StoreAdditionalWork(AdditionalWork value)
    {
        var owner = project!;
        var updated = AdditionalWorks.Where(item => item.Id != value.Id).Append(value)
            .OrderBy(item => item.Contractor, StringComparer.OrdinalIgnoreCase).ThenBy(item => item.Number).ToArray();
        project = workbook.Save(projectPath!, owner with { Details = owner.Details with
            { Profile = owner.Details.Profile with { AdditionalWorks = updated } } });
    }

    private string[] AgreedContractors() => workbook.ReadAgreements(projectPath!, project!.Id)
        .Where(item => item.FrozenVersions().Any()).Select(item => item.Contractor).ToArray();

    private void ShowAdditionalWork()
    {
        if (project is null || projectPath is null) return;
        var page = Show("additional-work", "Additional work", ProjectBreadcrumbs());
        page.Children.Add(Label(IsBuilder
            ? "Raise work outside your agreement, or an omission, and send it to the engineer's office. Only approved work can be billed."
            : "Check the contractor's requests, record the client's decision and send it back. Only approved work can be billed."));
        var entries = AdditionalWorks.ToArray();
        if (!readOnly)
            page.Children.Add(Actions(
                Action("New request", () => { EditAdditionalWork(null); return Task.CompletedTask; }, true),
                Action(IsBuilder ? "Import decision…" : "Import request…", ImportAdditionalWork)));
        if (entries.Length == 0)
        {
            page.Children.Add(EmptyState("documentation", "No additional work yet."));
            return;
        }
        var list = new ListView { ItemsSource = entries, MaxHeight = 420, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Additional work requests");
        AsTable(list, Column<AdditionalWork>("Number", 1, item => item.Reference), Column<AdditionalWork>("Date", 1.2, item => item.Date),
            Column<AdditionalWork>("Contractor", 2, item => item.Contractor), Column<AdditionalWork>("Subject", 3, item => item.Subject),
            Column<AdditionalWork>("Status", 1.2, item => item.Status.ToString()),
            Column<AdditionalWork>("Amount (₹)", 1.3, item => MeasurementBook.Money(item.Amount), true));
        page.Children.Add(list);
        page.Children.Add(Actions(Action("Open request", () =>
        {
            if (list.SelectedItem is AdditionalWork chosen) EditAdditionalWork(chosen);
            return Task.CompletedTask;
        })));
    }

    private async Task ImportAdditionalWork()
    {
        var input = await PickOpen(AdditionalWorkFiles.Extension);
        if (input is null) return;
        var file = AdditionalWorkFiles.Read(input, project!.Details.Number, out var signer);
        var held = AdditionalWorks.FirstOrDefault(item => item.Id == file.Id);
        var received = AdditionalWork.Receive(held, file, IsBuilder);
        if (await AcceptSigner(signer, "additional work file") is not { } source) return;
        received = received with { FileSource = source };
        StoreAdditionalWork(received);
        EditAdditionalWork(received);
        ReportStatus($"{received.Reference} imported.");
    }

    private async Task ExportAdditionalWork(AdditionalWork work)
    {
        var code = project!.Details.Number;
        var output = await PickSave(AdditionalWorkFiles.Extension, "ARTO additional work",
            Coded($"{work.Reference} {work.Status}"));
        if (output is null) return;
        AdditionalWorkFiles.Write(output, code, work, SigningKey());
        Exported(output);
    }

    private void EditAdditionalWork(AdditionalWork? existing)
    {
        if (project is null || projectPath is null) return;
        var contractors = AgreedContractors();
        if (existing is null && contractors.Length == 0)
            throw new InvalidOperationException("Freeze the contractor's agreement first: additional work is measured against it.");
        var status = existing?.Status ?? AdditionalWorkStatus.Draft;
        var drafting = status == AdditionalWorkStatus.Draft && !readOnly;
        var checking = !IsBuilder && !readOnly && status is AdditionalWorkStatus.Submitted or AdditionalWorkStatus.Checked;
        var deciding = !IsBuilder && !readOnly && status == AdditionalWorkStatus.Checked;
        var title = existing is null ? "New additional work" : $"{existing.Reference} · {existing.Status}";
        var page = Show("additional-work-edit", title, [.. ProjectBreadcrumbs(), new("Additional work", ShowAdditionalWork)]);

        if (existing?.FileSource is { Length: > 0 } arrived) page.Children.Add(Label($"Imported file: {arrived}"));
        var main = WorkspaceSection("Request");
        var fields = FormFields(main);
        // A request from another office may name its contractor differently; the check settles which agreement it is for.
        var named = existing?.Contractor ?? contractors[0];
        var choices = contractors.Contains(named, StringComparer.OrdinalIgnoreCase) ? contractors : [named, .. contractors];
        var contractor = AddChoice(fields, "Contractor",
            choices.First(name => name.Equals(named, StringComparison.OrdinalIgnoreCase)), choices);
        contractor.IsEnabled = drafting || checking;
        var date = AddText(fields, "Date (year-month-day)", existing?.Date ?? TodayText);
        var subject = AddText(fields, "Subject", existing?.Subject ?? "");
        var reason = AddText(fields, "Reason", existing?.Reason ?? "");
        var instruction = AddText(fields, "Instruction reference", existing?.Instruction ?? "");
        foreach (var box in new[] { date, subject, reason, instruction }) box.IsReadOnly = !drafting;
        page.Children.Add(main);

        var lines = (existing?.Lines ?? []).ToList();
        var dirty = false;
        var section = WorkspaceSection("Items");
        var list = new ListView { MaxHeight = 260 };
        AutomationProperties.SetName(list, "Additional work items");
        AsTable(list, Column<AdditionalWorkLine>("Code", 1, line => line.Code),
            Column<AdditionalWorkLine>("Description", 3, line => line.Specification), Column<AdditionalWorkLine>("Unit", 1, line => line.Unit),
            Column<AdditionalWorkLine>("Asked", 1, line => MeasurementBook.Money(line.Quantity), true),
            Column<AdditionalWorkLine>("Rate (₹)", 1, line => MeasurementBook.Money(line.Rate), true),
            Column<AdditionalWorkLine>("Accepted", 1, line => line.Refused ? "Refused" : MeasurementBook.Money(line.AcceptedQuantity), true),
            Column<AdditionalWorkLine>("Accepted rate", 1, line => MeasurementBook.Money(line.AcceptedRate), true),
            Column<AdditionalWorkLine>("Amount (₹)", 1.2, line => MeasurementBook.Money(line.Amount), true));
        section.Children.Add(list);
        var total = Label("");
        section.Children.Add(total);
        var detail = Label("");
        section.Children.Add(detail);
        void Refresh()
        {
            list.ItemsSource = lines.ToArray();
            total.Text = $"Total ₹{MeasurementBook.Money(lines.Sum(line => line.Amount))}";
            detail.Text = "";
        }
        list.SelectionChanged += (_, _) => detail.Text = list.SelectedItem is AdditionalWorkLine line
            ? string.Join(" · ", new[] { line.Measurement.Length > 0 ? $"Measurement: {line.Measurement}" : "",
                line.Remark.Length > 0 ? $"Office remark: {line.Remark}" : "" }.Where(text => text.Length > 0)) : "";
        Refresh();
        AdditionalWorkLine Selected() => list.SelectedItem as AdditionalWorkLine ?? throw new ArgumentException("Select an item.");
        void Put(int index, AdditionalWorkLine line)
        {
            if (index < 0) lines.Add(line); else lines[index] = line;
            dirty = true;
            Refresh();
        }

        if (drafting)
        {
            var add = FormFields(section);
            var agreed = new ComboBox { Header = "Agreement item (for more or less of it)", DisplayMemberPath = nameof(AgreedChoice.Label),
                HorizontalAlignment = HorizontalAlignment.Stretch };
            add.Children.Add(agreed);
            var code = AddText(add, "Code", "");
            var description = AddText(add, "Description", "");
            var unit = AddText(add, "Unit", "");
            var quantity = AddText(add, "Quantity (negative to omit)", "");
            var rate = AddText(add, "Rate (₹)", "");
            var measurement = AddText(add, "Measurement details", "");
            void ListAgreed()
            {
                var works = workbook.ReadAgreements(projectPath!, project!.Id)
                    .FirstOrDefault(item => item.Contractor.Equals((string)contractor.SelectedItem, StringComparison.OrdinalIgnoreCase))
                    ?.FrozenVersions().LastOrDefault()?.Works ?? [];
                agreed.ItemsSource = works.Where(work => work.Rate is not null)
                    .Select(work => new AgreedChoice(work, $"{work.Code} · {work.Specification}")).Prepend(new(null, "New item")).ToArray();
                agreed.SelectedIndex = 0;
            }
            agreed.SelectionChanged += (_, _) =>
            {
                var work = (agreed.SelectedItem as AgreedChoice)?.Work;
                (code.Text, description.Text, unit.Text, rate.Text) = work is null ? ("", "", "", "")
                    : (work.Code, work.Specification, work.Unit, FormatRate(work.Rate));
                // An agreed item keeps its wording and its agreed rate.
                code.IsReadOnly = description.IsReadOnly = unit.IsReadOnly = rate.IsReadOnly = work is not null;
            };
            contractor.SelectionChanged += (_, _) => ListAgreed();
            ListAgreed();
            section.Children.Add(Actions(Action("Add item", () =>
            {
                var work = (agreed.SelectedItem as AgreedChoice)?.Work;
                if (description.Text.Trim().Length == 0 || unit.Text.Trim().Length == 0)
                    throw new ArgumentException("Enter the description and unit.");
                var amount = ParseNumber(quantity.Text, "quantity");
                if (amount == 0) throw new ArgumentException("Enter a quantity other than zero.");
                if (amount < 0 && work is null) throw new ArgumentException("Choose the agreement item to omit work from.");
                var price = ParseOverride(rate.Text, "rate") ?? throw new ArgumentException("Enter the rate.");
                Put(-1, new(work?.SourceId ?? $"aw:{Guid.NewGuid():N}", code.Text.Trim(), description.Text.Trim(), unit.Text.Trim(), amount, price)
                    { Measurement = measurement.Text.Trim() });
                // Going back to "New item" clears the item's own fields, but only when another item was chosen.
                agreed.SelectedIndex = 0;
                code.Text = description.Text = unit.Text = rate.Text = quantity.Text = measurement.Text = "";
                return Task.CompletedTask;
            }), Action("Remove item", () =>
            {
                lines.Remove(Selected());
                dirty = true;
                Refresh();
                return Task.CompletedTask;
            })));
        }

        TextBox? checkedBy = null, checkRemarks = null;
        StackPanel? officeSection = null, clientSection = null;
        if (checking)
        {
            var check = FormFields(section);
            var quantity = AddText(check, "Accepted quantity", "");
            var rate = AddText(check, "Accepted rate (₹)", "");
            var remark = AddText(check, "Remark on this item", "");
            var refuse = new CheckBox { Content = "Refuse this item" };
            check.Children.Add(refuse);
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedItem is not AdditionalWorkLine line) return;
                (quantity.Text, rate.Text, remark.Text) = (Plain(line.CheckedQuantity ?? line.Quantity), Plain(line.AcceptedRate), line.Remark);
                refuse.IsChecked = line.Refused;
                // More or less of an agreed item is always at the agreed rate.
                rate.IsReadOnly = !line.SourceId.StartsWith("aw:", StringComparison.Ordinal);
            };
            section.Children.Add(Actions(Action("Update item", () =>
            {
                var line = Selected();
                var accepted = ParseNumber(quantity.Text, "accepted quantity");
                var price = ParseNumber(rate.Text, "accepted rate");
                if (price < 0 || Math.Sign(accepted) != Math.Sign(line.Quantity) && accepted != 0)
                    throw new ArgumentException("Keep the sign of the quantity asked for, and a rate of zero or more.");
                Put(lines.IndexOf(line), line with
                {
                    CheckedQuantity = accepted == line.Quantity ? null : accepted,
                    CheckedRate = price == line.Rate ? null : price,
                    Refused = refuse.IsChecked == true, Remark = remark.Text.Trim()
                });
                return Task.CompletedTask;
            })));
        }
        page.Children.Add(section);

        TextBox? clientName = null, clientDate = null, clientReference = null;
        if (checking || existing?.CheckedBy.Length > 0)
        {
            var office = officeSection = WorkspaceSection("Office check");
            var check = FormFields(office);
            checkedBy = AddText(check, "Checked by", existing?.CheckedBy ?? "");
            checkRemarks = AddText(check, "Remarks", existing?.CheckRemarks ?? "");
            checkedBy.IsReadOnly = checkRemarks.IsReadOnly = !checking;
            page.Children.Add(office);
        }
        if (deciding || existing?.ClientName.Length > 0)
        {
            var client = clientSection = WorkspaceSection("Client decision");
            var decision = FormFields(client);
            clientName = AddText(decision, "Decided by (client)", existing?.ClientName ?? "");
            clientDate = AddText(decision, "Decision date (year-month-day)", existing?.ClientDate.Length > 0 ? existing.ClientDate : TodayText);
            clientReference = AddText(decision, "Letter or reference", existing?.ClientReference ?? "");
            clientName.IsReadOnly = clientDate.IsReadOnly = clientReference.IsReadOnly = !deciding;
            page.Children.Add(client);
        }

        AdditionalWork Typed()
        {
            var name = (string)contractor.SelectedItem;
            var number = existing is not null && existing.Contractor.Equals(name, StringComparison.OrdinalIgnoreCase) ? existing.Number
                : AdditionalWorks.Where(item => item.Contractor.Equals(name, StringComparison.OrdinalIgnoreCase))
                    .Select(item => item.Number).DefaultIfEmpty().Max() + 1;
            var basis = existing ?? new AdditionalWork(Guid.NewGuid().ToString("N"), number, name, "", "", "", "", []);
            return basis with
            {
                Number = number, Contractor = name, Date = date.Text.Trim(), Subject = subject.Text.Trim(), Reason = reason.Text.Trim(),
                Instruction = instruction.Text.Trim(), Lines = lines.ToArray()
            };
        }

        void Done(AdditionalWork value, string message)
        {
            StoreAdditionalWork(value);
            hasPendingEdit = null;
            EditAdditionalWork(value);
            ReportStatus(message);
        }

        var buttons = new List<Button>();
        if (drafting)
            buttons.Add(Action("Submit", () =>
            {
                var value = Typed().Submit();
                Done(value, IsBuilder ? $"{value.Reference} submitted. Export it and send the file to the office." : $"{value.Reference} submitted.");
                return Task.CompletedTask;
            }));
        // The check and the decision sit with their own fields, so neither is tucked into the page's overflow menu.
        if (checking)
            officeSection!.Children.Add(Actions(Action("Complete check", () =>
            {
                var value = Typed().Check(checkedBy!.Text, checkRemarks!.Text);
                Done(value, $"{value.Reference} checked. Record the client's decision.");
                return Task.CompletedTask;
            }, !deciding)));
        if (deciding)
        {
            // The decision is on what was checked and saved, so unsaved changes to the items must be checked first.
            Task Decide(bool approve)
            {
                RequireRole(UserRole.Manager, "record the client's decision");
                if (dirty) throw new InvalidOperationException("Complete the check again after changing items.");
                var value = existing!.Decide(approve, clientName!.Text, clientDate!.Text, clientReference!.Text);
                Done(value, $"{value.Reference} {value.Status.ToString().ToLowerInvariant()}. Export the decision for the contractor.");
                return Task.CompletedTask;
            }
            clientSection!.Children.Add(Actions(Action("Client approved", () => Decide(true), true), Action("Client rejected", () => Decide(false))));
        }
        if (existing is not null && (IsBuilder ? status == AdditionalWorkStatus.Submitted : status >= AdditionalWorkStatus.Checked))
            buttons.Add(Action(IsBuilder ? "Export request…" : "Export decision…", () => ExportAdditionalWork(existing)));
        if (buttons.Count > 0) page.Children.Add(Actions([.. buttons]));

        if (!drafting) return;
        foreach (var box in new[] { date, subject, reason, instruction })
            box.TextChanged += (_, _) => dirty |= box.FocusState != FocusState.Unfocused;
        Task Save()
        {
            var value = Typed();
            Done(value, $"{value.Reference} saved.");
            return Task.CompletedTask;
        }
        hasPendingEdit = () => dirty;
        SaveEditor = Save;
        SetFormActions(Action("Cancel", async () => { if (await CanLeave()) ShowAdditionalWork(); }), Action("Save draft", Save, true));
    }

    private static string Plain(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);
}
