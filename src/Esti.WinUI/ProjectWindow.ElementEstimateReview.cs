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
        var page = Show("estimate-edit", "Review measured scope", EstimateBreadcrumbs());
        page.Children.Add(Label("Enter a documented contractual quantity or identify a covering activity when the contract includes this work in another rate."));
        var choices = preview.Items.Select(item => new ActivityChoice(item.ElementActivityId,
            $"{item.Description} · {item.Rows.Single().A} {MeasurementTemplate.Find(item.Template).Unit}")).ToArray();
        var byId = choices.ToDictionary(choice => choice.Id!, StringComparer.Ordinal);
        var itemPicker = new ComboBox { Header = "Activity", ItemsSource = choices,
            DisplayMemberPath = nameof(ActivityChoice.Label), SelectedIndex = 0 };
        var separate = new ActivityChoice(null, "Bill separately");
        var coveringPicker = new ComboBox { Header = "Composite rate coverage", DisplayMemberPath = nameof(ActivityChoice.Label) };
        var approved = AddText(page, "Contract quantity override (optional)", "");
        var source = AddText(page, "Contract reference", "");
        var applied = new ListView { Header = "Documented decisions", MaxHeight = 240 };
        var decisions = new Dictionary<string, ElementDraftDecision>(StringComparer.Ordinal);
        page.Children.Insert(2, itemPicker);
        page.Children.Insert(3, coveringPicker);
        page.Children.Add(applied);
        var refreshing = false;
        void ReadSelection()
        {
            if (itemPicker.SelectedItem is not ActivityChoice { Id: { } id }) return;
            refreshing = true;
            var current = decisions.GetValueOrDefault(id);
            coveringPicker.ItemsSource = choices.Where(choice => choice.Id != id).Prepend(separate).ToArray();
            coveringPicker.SelectedItem = current?.CoveringActivityId is { } covering ? byId[covering] : separate;
            approved.Text = current?.ContractQuantity?.ToString(CultureInfo.CurrentCulture) ?? "";
            source.Text = current?.Reference ?? "";
            refreshing = false;
            itemPicker.IsEnabled = true;
            applied.ItemsSource = decisions.Values.Select(decision =>
                $"{byId[decision.ActivityId].Label} · {(decision.ContractQuantity is { } quantity ? $"Contract {quantity} · " : "")}" +
                $"{(decision.CoveringActivityId is { } key ? $"Included in {byId[key].Label} · " : "")}{decision.Reference}").ToArray();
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
                (coveringPicker.SelectedItem as ActivityChoice)?.Id != expected?.CoveringActivityId;
        }
        coveringPicker.SelectionChanged += (_, _) => MarkChanged();
        approved.TextChanged += (_, _) => MarkChanged();
        source.TextChanged += (_, _) => MarkChanged();
        ReadSelection();
        hasPendingEdit = () => HasUnappliedDecision() || decisions.Count > 0;
        page.Children.Add(Actions(Action("Apply decision", () =>
        {
            var selected = (ActivityChoice)itemPicker.SelectedItem;
            var covering = (coveringPicker.SelectedItem as ActivityChoice)?.Id;
            decimal? quantity = null;
            if (!string.IsNullOrWhiteSpace(approved.Text))
            {
                if (!decimal.TryParse(approved.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out var amount) || amount <= 0)
                    throw new ArgumentException("Enter a positive contractual quantity in the displayed unit.");
                quantity = amount;
            }
            if (quantity is null && covering is null) decisions.Remove(selected.Id!);
            else
            {
                if (string.IsNullOrWhiteSpace(source.Text)) throw new ArgumentException("Enter the contract reference for this decision.");
                decisions[selected.Id!] = new(selected.Id!, quantity, covering, source.Text.Trim());
            }
            ReadSelection();
            return Task.CompletedTask;
        }), Action("Reset decision fields", () => { ReadSelection(); return Task.CompletedTask; }),
        Action("Create reviewed estimate", () =>
        {
            if (HasUnappliedDecision()) throw new ArgumentException("Apply the current decision before creating the estimate.");
            var estimate = workbook.CreateEstimateFromElements(path, owner, details, decisions.Values.ToArray());
            ShowDraft(estimate);
            ReportStatus("Estimate created from reviewed measured elements.");
            return Task.CompletedTask;
        }, true)));
    }
}
