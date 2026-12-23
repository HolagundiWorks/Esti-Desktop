using System.Globalization;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Esti.Infrastructure.Reports;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    private sealed record TenderChoice(TenderRecord Record, string Label);

    /// <summary>Carries the chosen bid's rates into a draft agreement schedule.</summary>
    private void Award(TenderRecord tender, TenderBid bid)
    {
        if (project is not { } owner || projectPath is not { } path) return;
        if (workbook.ReadAgreements(path, owner.Id).Any(item => item.Contractor.Equals(bid.Bidder, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"{bid.Bidder} already has an agreement schedule. Change it under Agreement schedule.");
        // The approved estimate names the catalogue row behind each item, which keeps the two comparable.
        // A builder's project holds the tender but not the estimate it was made from.
        var issue = workbook.ListEstimates(path, owner.Id).Any(estimate => estimate.Id == tender.Package.EstimateId)
            ? workbook.ReadApprovals(path, owner.Id, tender.Package.EstimateId).FirstOrDefault(item => item.Revision == tender.Package.Revision)
            : null;
        var schedule = TenderAward.Schedule(tender.Package, bid, rates.Versions().Last(), issue is null ? null : item =>
            issue.Draft.Items.FirstOrDefault(value => value.Id == item.Sheet.Id) is { } source ? AgreementComparer.RowId(issue, source) : null);
        workbook.SaveAgreement(path, owner.Id, schedule, freeze: false);
        ShowAgreement(bid.Bidder);
        ReportStatus($"Draft agreement made from the bid by {bid.Bidder}. Check it and freeze.");
    }

    /// <summary>Invite bids on an approved estimate, collect the bid files, mark them and report the comparison.</summary>
    private void ShowTenders(string? selected = null)
    {
        if (project is null || projectPath is null) return;
        if (IsBuilder) { ShowBuilderTenders(selected); return; }
        var path = projectPath;
        var owner = project;
        var tenders = workbook.ReadTenders(path, owner.Id);
        var page = Show("tenders", "Tenders and bids", ProjectBreadcrumbs());

        var approved = workbook.ListEstimates(path, owner.Id)
            .SelectMany(estimate => workbook.ReadApprovals(path, owner.Id, estimate.Id))
            .Select(issue => new EstimateSource($"{issue.Estimate.Name} · approved revision {issue.Revision}", issue)).ToArray();
        if (!readOnly)
        {
            var create = WorkspaceSection("Call for tender");
            if (approved.Length == 0)
            {
                create.Children.Add(Label("Approve an estimate in Pricing and issue first. A tender is made from an approved revision."));
                create.Children.Add(Actions(Action("Open estimates", () => { ShowEstimates(); return Task.CompletedTask; }, true)));
            }
            else
            {
                var fields = FormFields(create);
                var source = new ComboBox { Header = "Approved estimate", ItemsSource = approved, DisplayMemberPath = "Label", SelectedIndex = 0,
                    HorizontalAlignment = HorizontalAlignment.Stretch };
                fields.Children.Add(source);
                var due = AddText(fields, "Bids due (optional)", "");
                var instructions = AddText(fields, "Instructions to bidders (optional)", "");
                create.Children.Add(Actions(Action("Call for tender…", async () =>
                {
                    if (source.SelectedItem is not EstimateSource chosen) return;
                    var package = TenderPackage.From(chosen.Issue, office.Read().Company.Name, due.Text, instructions.Text);
                    var output = await PickSave(TenderFiles.TenderExtension, "ESTI tender package",
                        DocumentReference.For(package.ProjectCode, "TDR", $"R{package.Revision}", package.EstimateName));
                    if (output is null) return;
                    var key = SigningKey();
                    await Working("Writing the tender package…", () => TenderFiles.WriteTender(output, package, key));
                    workbook.SaveTender(path, owner.Id, new TenderRecord(package, 0, [], TenderScoring.PriceOnly));
                    ShowTenders(package.TenderId);
                    Exported(output);
                }, tenders.Count == 0)));
            }
            page.Children.Add(create);
        }
        if (tenders.Count == 0)
        {
            page.Children.Add(EmptyState("handshake", "No tenders yet."));
            return;
        }

        var choices = tenders.Select(record => new TenderChoice(record,
            $"{record.Package.EstimateName} · revision {record.Package.Revision} · {record.Bids.Count} bid(s)" +
            (record.Package.DueDate.Length > 0 ? $" · due {record.Package.DueDate}" : ""))).ToArray();
        var picker = new ComboBox { Header = "Tender", ItemsSource = choices, DisplayMemberPath = "Label", MinWidth = 420 };
        picker.SelectedItem = choices.FirstOrDefault(choice => choice.Record.Package.TenderId == selected) ?? choices.FirstOrDefault(choice => choice.Record.Bids.Count > 0) ?? choices[0];
        picker.SelectionChanged += async (_, _) => await Run(async () =>
        {
            if (picker.SelectedItem is TenderChoice choice && await CanLeave()) ShowTenders(choice.Record.Package.TenderId);
        });
        page.Children.Add(picker);
        var tender = ((TenderChoice)picker.SelectedItem).Record;
        var id = tender.Package.TenderId;

        var files = new List<Button>
        {
            Action("Export tender package…", async () =>
            {
                var output = await PickSave(TenderFiles.TenderExtension, "ESTI tender",
                    DocumentReference.For(tender.Package.ProjectCode, "TDR", $"R{tender.Package.Revision}", tender.Package.EstimateName));
                if (output is null) return;
                var key = SigningKey();
                await Working("Exporting…", () => TenderFiles.WriteTender(output, tender.Package, key));
                Exported(output);
            }, tender.Bids.Count == 0)
        };
        if (!readOnly) files.Add(Action("Import bid…", async () =>
        {
            var input = await PickOpen(TenderFiles.BidExtension);
            if (input is null) return;
            FileSigner? signer = null;
            var encrypted = false;
            var folder = company.Folder;
            var (_, bid) = await Working("Reading the bid…", () => TenderFiles.ReadBid(input, folder, out signer, out encrypted));
            bid.Validated(tender.Package);
            if (bid.SubmittedAt is null) throw new InvalidDataException("This bid is a draft. Ask the bidder to submit it.");
            var existing = tender.Bids.FirstOrDefault(item => item.Bidder.Equals(bid.Bidder, StringComparison.OrdinalIgnoreCase));
            if (existing is not null && existing.Version > bid.Version)
                throw new InvalidDataException($"Version {existing.Version} of this bid is already imported; this file is version {bid.Version}.");
            if (await AcceptSigner(signer, "bid") is not { } mark) return;
            const string readable = "Not encrypted: anyone who had the file could read its rates";
            bid = bid with { FileSource = encrypted ? mark : $"{mark} · {readable}" };
            if (existing is not null)
            {
                var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = $"Replace the bid from {existing.Bidder}?",
                    PrimaryButtonText = "Replace", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
                if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
            }
            workbook.SaveTender(path, owner.Id, tender with { Bids = [.. tender.Bids.Where(item => item != existing), bid] });
            ShowTenders(id);
            ReportStatus((bid.Version > 0 ? $"Bid version {bid.Version} from {bid.Bidder} imported." : $"Bid from {bid.Bidder} imported.")
                + (encrypted ? "" : $" {readable}. Export the tender again so that later bids are encrypted."));
        }));
        page.Children.Add(Actions([.. files]));
        if (tender.Bids.Count == 0)
        {
            page.Children.Add(Label("No bids yet. A bidder opens the tender package in ESTI-Builder, prices it and sends back the bid file."));
            return;
        }

        page.Children.Add(SectionHeading("Ranking"));
        page.Children.Add(Label(string.Join(" · ", tender.Bids.Select(item => item.Version > 0 ? $"{item.Bidder} V{item.Version}" : item.Bidder)
            .Prepend(DocumentReference.For(tender.Package.ProjectCode, "TDR", $"R{tender.Package.Revision}")))));
        foreach (var item in tender.Bids.Where(item => item.FileSource.Length > 0))
            page.Children.Add(Label($"{item.Bidder}: {item.FileSource}"));
        var standings = TenderEvaluation.Rank(tender);
        static string Two(decimal value) => MeasurementBook.Money(value);
        page.Children.Add(ReviewTable(["Rank", "Bidder", "Tender amount (₹)", "Price score", "Criteria score", "Total", "As proposed (₹)"],
            standings.Select(item => new[] { item.Rank?.ToString(CultureInfo.InvariantCulture) ?? $"{item.Unpriced} unpriced", item.Bidder,
                Two(item.Comparable), Two(item.PriceScore), Two(item.CriteriaScore), Two(item.Total), Two(item.Proposed) }), "Tender ranking"));
        page.Children.Add(Actions(ReportButtons(() => ProjectReports.Tender(tender), () => $"{owner.Details.Name} - Tender comparison")));

        if (!readOnly)
        {
            var award = WorkspaceSection("Award");
            var winner = new ComboBox { Header = "Winning bidder", ItemsSource = standings.Select(item => item.Bidder).ToArray(),
                SelectedIndex = 0, MinWidth = 260 };
            award.Children.Add(winner);
            award.Children.Add(Label("Their rates become a draft agreement schedule for you to check and freeze."));
            award.Children.Add(Actions(Action("Set up agreement", () =>
            {
                RequireRole(UserRole.Manager, "award a tender");
                Award(tender, tender.Bids.First(bid => bid.Bidder == (string)winner.SelectedItem));
                return Task.CompletedTask;
            })));
            page.Children.Add(award);
        }

        if (!readOnly) page.Children.Add(TenderScoringEditor(tender, path, owner.Id));

        page.Children.Add(SectionHeading("Remarks and proposed changes"));
        var changes = tender.Bids.SelectMany(bid => TenderEvaluation.Changes(tender.Package, bid)).ToArray();
        if (changes.Length == 0) page.Children.Add(Label("No bidder added remarks or changes."));
        foreach (var group in changes.GroupBy(change => change.Bidder))
        {
            var rows = new StackPanel { Spacing = WorkspaceSpacing.Micro };
            foreach (var change in group)
                rows.Children.Add(Label($"{change.Item} — {change.Kind}" +
                    (change.Issued.Length + change.Bid.Length > 0 ? $": {(change.Issued.Length > 0 ? change.Issued : "—")} → {(change.Bid.Length > 0 ? change.Bid : "—")}" : "") +
                    (change.Remark.Length > 0 ? $". {change.Remark}" : "")));
            page.Children.Add(new Expander { Header = $"{group.Key} · {group.Count()} record(s)", Content = rows,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch });
        }

        if (readOnly) return;
        var remove = new ComboBox { Header = "Remove a bid", ItemsSource = tender.Bids.Select(bid => bid.Bidder).ToArray(), MinWidth = 260 };
        page.Children.Add(remove);
        page.Children.Add(Action("Remove", async () =>
        {
            if (remove.SelectedItem is not string name) throw new ArgumentException("Choose the bid to remove.");
            var confirm = new ContentDialog { XamlRoot = ShellRoot.XamlRoot, Title = $"Remove the bid from {name}?",
                Content = "Its rates, remarks and marks leave this tender. Import the bid file again to restore it.",
                PrimaryButtonText = "Remove", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Close };
            if (await ShowDialogAsync(confirm) != ContentDialogResult.Primary) return;
            workbook.SaveTender(path, owner.Id, tender with { Bids = tender.Bids.Where(bid => bid.Bidder != name).ToArray() });
            ShowTenders(id);
        }));
    }

    /// <summary>Weights for price and named criteria, and each bidder's mark out of 100 for each criterion.</summary>
    private StackPanel TenderScoringEditor(TenderRecord tender, string path, string projectId)
    {
        var section = WorkspaceSection("Scoring");
        AddTip(section, "The lowest complete bid earns the full price weight; others pro rata. Weights total 100.");
        var fields = FormFields(section);
        var price = AddText(fields, "Price weight", tender.Scoring.PriceWeight.ToString(CultureInfo.InvariantCulture));
        var criteria = tender.Scoring.Criteria.Select(item => (Name: item.Name, Weight: item.Weight.ToString(CultureInfo.InvariantCulture),
            Marks: tender.Bids.ToDictionary(bid => bid.Bidder, bid => tender.Scoring.Marks.GetValueOrDefault(bid.Bidder) is { } marks
                && marks.TryGetValue(item.Name, out var mark) ? mark.ToString(CultureInfo.InvariantCulture) : ""))).ToList();
        var list = new StackPanel { Spacing = WorkspaceSpacing.Related };
        section.Children.Add(list);
        var dirty = false;
        price.TextChanged += (_, _) => dirty = true;

        void Draw()
        {
            list.Children.Clear();
            for (var index = 0; index < criteria.Count; index++)
            {
                var position = index;
                var row = FormFields(list);
                var name = AddText(row, $"Criterion {position + 1}", criteria[position].Name);
                name.TextChanged += (_, _) => { criteria[position] = criteria[position] with { Name = name.Text }; dirty = true; };
                var weight = AddText(row, "Weight", criteria[position].Weight);
                weight.TextChanged += (_, _) => { criteria[position] = criteria[position] with { Weight = weight.Text }; dirty = true; };
                foreach (var bid in tender.Bids)
                {
                    var mark = AddText(row, $"{bid.Bidder} mark", criteria[position].Marks.GetValueOrDefault(bid.Bidder) ?? "");
                    mark.TextChanged += (_, _) => { criteria[position].Marks[bid.Bidder] = mark.Text; dirty = true; };
                }
                list.Children.Add(Action($"Remove criterion {position + 1}", () =>
                {
                    criteria.RemoveAt(position);
                    dirty = true;
                    Draw();
                    return Task.CompletedTask;
                }));
            }
        }

        static decimal Number(string text, string what) =>
            decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value
                : throw new ArgumentException($"Enter a number for {what}.");
        Task Save()
        {
            var list = criteria.Select(item => new TenderCriterion(item.Name.Trim(), Number(item.Weight, $"the weight of {item.Name}"))).ToArray();
            var marks = tender.Bids.ToDictionary(bid => bid.Bidder, bid => (IReadOnlyDictionary<string, decimal>)criteria
                .Where(item => !string.IsNullOrWhiteSpace(item.Marks.GetValueOrDefault(bid.Bidder)))
                .ToDictionary(item => item.Name.Trim(), item => Number(item.Marks[bid.Bidder], $"{bid.Bidder}'s mark")));
            var scoring = new TenderScoring(Number(price.Text, "the price weight"), list, marks).Validated();
            workbook.SaveTender(path, projectId, tender with { Scoring = scoring });
            dirty = false;
            ShowTenders(tender.Package.TenderId);
            ReportStatus("Scoring saved.");
            return Task.CompletedTask;
        }
        hasPendingEdit = () => dirty;
        SaveEditor = Save;
        section.Children.Add(Actions(Action("Add criterion", () =>
        {
            criteria.Add(("", "", []));
            dirty = true;
            Draw();
            return Task.CompletedTask;
        }), Action("Save scoring", Save, true)));
        Draw();
        return section;
    }
}
