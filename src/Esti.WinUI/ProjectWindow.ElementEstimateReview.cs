using System.Globalization;
using Esti.Domain;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record ActivityChoice(string? Id, string Label);

    private void ReviewElementEstimate(Project owner, string path, EstimateDetails details)
    {
        var preview = ElementEstimateDraft.Build(owner);
        var page = Show("estimate-edit", "Review building quantities and rates", EstimateBreadcrumbs());
        page.Children.Add(Label("Enter a documented contractual quantity or identify a covering activity when the contract includes this work in another rate."));
        var choices = preview.Items.Select(item => new ActivityChoice(item.ElementActivityId,
            $"{item.Package} · {item.Chapter} · {item.Description} · {MeasurementCalculator.Calculate(item).Net:0.00} {MeasurementTemplate.Find(item.Template).Unit}")).ToArray();
        var byId = choices.ToDictionary(choice => choice.Id!, StringComparer.Ordinal);
        var itemsById = preview.Items.ToDictionary(item => item.ElementActivityId!, StringComparer.Ordinal);
        var ratesById = preview.Resources.ToDictionary(work => (work.Id, (long?)work.Version));
        var itemPicker = new ComboBox { Header = "Activity", ItemsSource = choices,
            DisplayMemberPath = nameof(ActivityChoice.Label), SelectedIndex = 0 };
        var separate = new ActivityChoice(null, "Bill separately");
        var coveringPicker = new ComboBox { Header = "Composite rate coverage", DisplayMemberPath = nameof(ActivityChoice.Label) };
        var specificationPicker = new ComboBox { Header = "Activity specification", DisplayMemberPath = nameof(ActivityChoice.Label) };
        var inherited = new ActivityChoice(null, "Keep the generated specification");
        var trace = Label("");
        var activity = WorkspaceSection("Activity and quantity trace");
        var contract = WorkspaceSection("Contract decision");
        activity.Children.Add(itemPicker);
        activity.Children.Add(trace);
        contract.Children.Add(coveringPicker);
        contract.Children.Add(specificationPicker);
        var decisionFields = FormFields(contract);
        var approved = AddText(decisionFields, "Contract quantity override (optional)", "");
        var source = AddText(decisionFields, "Contract reference", "");
        var applied = new ListView { Header = "Documented decisions", MaxHeight = 240 };
        var decisions = new Dictionary<string, ElementDraftDecision>(StringComparer.Ordinal);
        page.Children.Add(SectionLayout(activity, contract));
        page.Children.Add(AsTable(applied, Column<string>("Decision", 1, row => row)));
        var refreshing = false;
        void ReadSelection()
        {
            if (itemPicker.SelectedItem is not ActivityChoice { Id: { } id }) return;
            refreshing = true;
            var item = itemsById[id];
            var work = item.ResourceId is { } resourceId ? ratesById.GetValueOrDefault((resourceId, item.ResourceVersion)) : null;
            var rateStatus = work is null || string.IsNullOrWhiteSpace(work.Rate)
                ? "Rate requires review before issue."
                : $"Selected rate · {work.Code} · {work.Edition} · {Rupee.Symbol} {work.Rate}/{work.Unit}";
            trace.Text = $"{item.Rows[0].Notes}\n{rateStatus}";
            var current = decisions.GetValueOrDefault(id);
            var template = MeasurementTemplate.Find(item.Template);
            var specifications = (owner.Details.Profile.Specifications ?? [])
                .Where(spec => MeasurementCalculator.Compatible(spec.Unit, template))
                .Select(spec => new ActivityChoice(spec.SourceId, $"{spec.Code} · {spec.Specification} · {spec.Unit}"))
                .Prepend(inherited).ToArray();
            specificationPicker.ItemsSource = specifications;
            specificationPicker.SelectedItem = specifications.FirstOrDefault(choice => choice.Id == current?.SpecificationSourceId) ?? inherited;
            coveringPicker.ItemsSource = choices.Where(choice => choice.Id != id).Prepend(separate).ToArray();
            coveringPicker.SelectedItem = current?.CoveringActivityId is { } covering ? byId[covering] : separate;
            approved.Text = current?.ContractQuantity?.ToString(CultureInfo.CurrentCulture) ?? "";
            source.Text = current?.Reference ?? "";
            refreshing = false;
            itemPicker.IsEnabled = true;
            applied.ItemsSource = decisions.Values.Select(decision =>
                $"{byId[decision.ActivityId].Label} · {(decision.ContractQuantity is { } quantity ? $"Contract {quantity} · " : "")}" +
                $"{(decision.CoveringActivityId is { } key ? $"Included in {byId[key].Label} · " : "")}" +
                $"{(decision.SpecificationSourceId is { } sourceId ? $"Specification {(owner.Details.Profile.Specifications ?? []).First(spec => spec.SourceId == sourceId).Code} · " : "")}{decision.Reference}").ToArray();
        }
        itemPicker.SelectionChanged += (_, _) => ReadSelection();
        void MarkChanged()
        {
            if (refreshing) return;
            itemPicker.IsEnabled = !HasUnappliedDecision();
        }
        bool HasUnappliedDecision()
        {
            if (itemPicker.SelectedItem is not ActivityChoice { Id: { } id }) return false;
            var expected = decisions.GetValueOrDefault(id);
            return approved.Text != (expected?.ContractQuantity?.ToString(CultureInfo.CurrentCulture) ?? "") ||
                source.Text != (expected?.Reference ?? "") ||
                (coveringPicker.SelectedItem as ActivityChoice)?.Id != expected?.CoveringActivityId ||
                (specificationPicker.SelectedItem as ActivityChoice)?.Id != expected?.SpecificationSourceId;
        }
        coveringPicker.SelectionChanged += (_, _) => MarkChanged();
        specificationPicker.SelectionChanged += (_, _) => MarkChanged();
        approved.TextChanged += (_, _) => MarkChanged();
        source.TextChanged += (_, _) => MarkChanged();
        ReadSelection();
        hasPendingEdit = () => HasUnappliedDecision() || decisions.Count > 0;
        page.Children.Add(Actions(Action("Apply decision", () =>
        {
            var selected = (ActivityChoice)itemPicker.SelectedItem;
            var covering = (coveringPicker.SelectedItem as ActivityChoice)?.Id;
            var specification = (specificationPicker.SelectedItem as ActivityChoice)?.Id;
            decimal? quantity = null;
            if (!string.IsNullOrWhiteSpace(approved.Text))
            {
                if (!decimal.TryParse(approved.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var amount) || amount <= 0)
                    throw new ArgumentException("Enter a positive contractual quantity in the displayed unit.");
                quantity = amount;
            }
            if (quantity is null && covering is null && specification is null) decisions.Remove(selected.Id!);
            else
            {
                if (string.IsNullOrWhiteSpace(source.Text)) throw new ArgumentException("Enter the contract reference for this decision.");
                decisions[selected.Id!] = new(selected.Id!, quantity, covering, source.Text.Trim()) { SpecificationSourceId = specification };
            }
            ReadSelection();
            return Task.CompletedTask;
        }), Action("Reset decision fields", () => { ReadSelection(); return Task.CompletedTask; })));
        SaveEditor = () =>
        {
            if (HasUnappliedDecision()) throw new ArgumentException("Apply the current decision before creating the estimate.");
            var estimate = workbook.CreateEstimateFromElements(path, owner, details, decisions.Values.ToArray());
            ShowDraft(estimate);
            ReportStatus("Estimate created from reviewed measured elements.");
            return Task.CompletedTask;
        };
        SetFormActions(Action("Create reviewed estimate", SaveEditor, true));
    }
}
