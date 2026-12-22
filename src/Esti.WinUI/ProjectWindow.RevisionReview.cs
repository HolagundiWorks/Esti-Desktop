using System.Globalization;
using System.Text.Json;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    /// <summary>
    /// Review of an approved revision: compare it with another approved revision, check a contractor's tender return
    /// (ItemId,Rate CSV) against it, and export what is on screen as JSON.
    /// </summary>
    private StackPanel RevisionReview(ApprovedEstimate issue, IReadOnlyList<ApprovedEstimate> issues)
    {
        var currency = Rupee.Symbol;
        var section = new StackPanel { Spacing = WorkspaceSpacing.Related };
        section.Children.Add(SectionHeading("Review approved revision"));
        var others = issues.Where(other => other.Revision != issue.Revision).ToList();
        var baseline = new ComboBox { Header = "Compare with", ItemsSource = others,
            DisplayMemberPath = nameof(ApprovedEstimate.Revision), IsEnabled = others.Count > 0 };
        baseline.SelectedItem = others.OrderByDescending(other => other.Revision).FirstOrDefault(other => other.Revision < issue.Revision)
            ?? others.FirstOrDefault();
        AutomationProperties.SetName(baseline, "Baseline approved revision");
        section.Children.Add(baseline);
        var result = new StackPanel();
        var note = Label("Tender CSV requires ItemId,Rate. Rates use the issue currency.");
        object? report = null;

        void Show(string[] headers, IEnumerable<string[]> rows, string name)
        {
            result.Children.Clear();
            result.Children.Add(ReviewTable(headers, rows, name));
        }

        section.Children.Add(Actions(
            Action("Compare revisions", () =>
            {
                if (baseline.SelectedItem is not ApprovedEstimate before) throw new ArgumentException("Approve another revision to compare.");
                var rows = IssueComparison.Compare(before, issue);
                Show(["Work item", "Change", "Quantity before", "Quantity after", $"Amount change ({currency})"],
                    rows.Select(row => new[] { row.Description, row.Change, Number(row.QuantityBefore), Number(row.QuantityAfter),
                        MeasurementBook.Money(row.AmountChange) }), "Revision comparison table");
                var net = rows.Sum(row => row.AmountChange);
                report = new { Type = "Revision comparison", From = before.Revision, To = issue.Revision, Currency = Rupee.Code,
                    Rows = rows, NetChange = net };
                note.Text = $"Revision {before.Revision} to {issue.Revision} · {currency} {MeasurementBook.Money(net)} net change";
                return Task.CompletedTask;
            }), Action("Import tender rates…", async () =>
            {
                var input = await PickOpen(".csv");
                if (input is null) return;
                IReadOnlyList<TenderRate> rates;
                using (var stream = File.OpenRead(input)) rates = TenderCsv.Read(stream);
                var rows = IssueComparison.Tender(issue, rates);
                Show(["Item ID", "Work item", "Status", "Unit", $"Rate ({currency})", $"Amount ({currency})"],
                    rows.Select(row => new[] { row.ItemId, row.Description, row.Status, row.Unit, Number(row.Rate), Number(row.Amount) }),
                    "Tender return table");
                var exceptions = rows.Count(row => row.Status != "Matched");
                var subtotal = rows.Sum(row => row.Amount ?? 0m);
                report = new { Type = "Tender return", issue.EstimateId, issue.Revision, Currency = Rupee.Code, Rows = rows,
                    MatchedSubtotal = subtotal, Exceptions = exceptions };
                note.Text = $"Matched subtotal {currency} {MeasurementBook.Money(subtotal)}" +
                    (exceptions == 0 ? " · Complete return" : $" · {exceptions} unmatched or missing rows");
            }), Action("Approval history", () =>
            {
                var history = issues.OrderBy(item => item.Revision).Select(item => new
                    { item.Revision, item.ApprovedAt, item.ApprovedBy, Currency = Rupee.Symbol, item.Pricing.Total }).ToArray();
                Show(["Revision", "Approved", "Approved by", "Currency", "Total"],
                    history.Select(row => new[] { row.Revision.ToString(CultureInfo.InvariantCulture), row.ApprovedAt.ToString(),
                        row.ApprovedBy, row.Currency, Number(row.Total) }), "Approval history table");
                report = new { Type = "Approval history", Rows = history };
                note.Text = $"{history.Length} approved revision{(history.Length == 1 ? "" : "s")}.";
                return Task.CompletedTask;
            }), Action("Export review…", async () =>
            {
                if (report is null) throw new ArgumentException("Run a comparison, import a tender, or open approval history first.");
                var output = await PickSave(".json", "Review report", $"Revision {issue.Revision} review");
                if (output is null) return;
                var temporary = Path.Combine(Path.GetDirectoryName(output)!, $".esti-{Guid.NewGuid():N}.tmp");
                try
                {
                    await File.WriteAllBytesAsync(temporary, JsonSerializer.SerializeToUtf8Bytes(report));
                    File.Move(temporary, output, overwrite: true);
                }
                finally { File.Delete(temporary); }
                Exported(output);
            })));
        section.Children.Add(note);
        section.Children.Add(result);
        return section;

        static string Number(decimal? value) => MeasurementBook.Money(value);
    }

    private static ScrollViewer ReviewTable(string[] headers, IEnumerable<string[]> rows, string name)
    {
        var table = new StackPanel();
        var body = rows.ToArray();
        // Fixed columns widen to their longest figure, so a large amount never breaks in the middle.
        var widths = Enumerable.Range(0, headers.Length).Select(column =>
            Math.Max(130, body.Select(cells => cells[column].Length).DefaultIfEmpty(0).Max() * 9 + 32)).ToArray();
        void Add(string[] cells, bool header)
        {
            var row = new Grid();
            for (var column = 0; column < headers.Length; column++)
                row.ColumnDefinitions.Add(new() { Width = column == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(widths[column]), MinWidth = column == 1 ? 240 : 0 });
            for (var column = 0; column < cells.Length; column++)
                row.Children.Add(MeasurementBook.Cell(MeasurementBook.Text(cells[column], header), column, header: header));
            table.Children.Add(row);
        }
        Add(headers, true);
        foreach (var cells in body) Add(cells, false);
        var scroller = Wide(table, Math.Max(820, widths.Where((_, column) => column != 1).Sum() + 240));
        AutomationProperties.SetName(scroller, name);
        return scroller;
    }
}
