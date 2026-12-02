using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Esti.Domain;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;

namespace Esti.Desktop;

public sealed class IssueReviewWindow : WorkspaceView
{
    private readonly ComboBox baseline = new() { DisplayMemberPath = "Label", MinWidth = 125 };
    private readonly ComboBox selected = new() { DisplayMemberPath = "Label", MinWidth = 125 };
    private readonly DataGrid results = new() { IsReadOnly = true, CanUserAddRows = false };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,8,0,0) };
    private object? report;
    public sealed record Choice(ApprovedEstimate Issue)
    {
        public string Label => $"Revision {Issue.Revision}";
    }

    public IssueReviewWindow(IReadOnlyList<ApprovedEstimate> issues)
    {
        Title = "Approved revision review";
        var root = new DockPanel { Margin = new Thickness(16) };
        Content = root;
        var commands = new WrapPanel { Margin = new Thickness(0,0,0,8) };
        DockPanel.SetDock(commands,Dock.Top);
        root.Children.Add(commands);
        DockPanel.SetDock(status,Dock.Bottom);
        root.Children.Add(status);
        root.Children.Add(results);
        var entries = issues.Select(issue => new Choice(issue)).ToArray();
        baseline.ItemsSource = selected.ItemsSource = entries;
        selected.SelectedIndex = 0;
        baseline.SelectedIndex = entries.Length > 1 ? 1 : 0;
        commands.Children.Add(new Label { Content = "Baseline", Target = baseline });
        commands.Children.Add(baseline);
        commands.Children.Add(new Label { Content = "Issue", Target = selected });
        commands.Children.Add(selected);
        Add("Compare revisions", Compare, entries.Length > 1);
        Add("Import tender rates…", Tender, entries.Length > 0);
        Add("Approval history", () =>
        {
            var history = issues.Select(issue => new
            {
                issue.Revision, issue.ApprovedAt, issue.ApprovedBy, issue.Pricing.Policy.Currency, issue.Pricing.Total
            }).ToArray();
            results.ItemsSource = history;
            report = new { Type = "Approval history", Rows = history };
            status.Text = $"{history.Length} approved revisions.";
        },entries.Length > 0);
        Add("Export review…", ExportReview, entries.Length > 0);
        status.Text = entries.Length == 0 ? "Approve an estimate revision to review it." : "Tender CSV requires ItemId,Rate. Rates use the issue currency.";

        void Add(string label, Action action, bool enabled)
        {
            var button = new Button { Content = label, IsEnabled = enabled, Margin = new Thickness(6,0,0,0), Padding = new Thickness(8,4,8,4) };
            button.Click += (_,_) =>
            {
                try { action(); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                    or InvalidDataException or MalformedLineException or OverflowException)
                {
                    results.ItemsSource = null;
                    report = null;
                    status.Text = error.Message;
                }
            };
            commands.Children.Add(button);
        }
    }

    private void Compare()
    {
        if (baseline.SelectedItem is not Choice before || selected.SelectedItem is not Choice after) return;
        var rows = IssueComparison.Compare(before.Issue,after.Issue);
        results.ItemsSource = rows;
        report = new { Type = "Revision comparison", From = before.Issue.Revision, To = after.Issue.Revision,
            after.Issue.Pricing.Policy.Currency, Rows = rows, NetChange = rows.Sum(row => row.AmountChange) };
        status.Text = $"Revision {before.Issue.Revision} to {after.Issue.Revision} · {after.Issue.Pricing.Policy.Currency} {rows.Sum(row => row.AmountChange)} net change";
    }

    private void Tender()
    {
        if (selected.SelectedItem is not Choice choice) return;
        var dialog = new OpenFileDialog { Filter = "Tender CSV (*.csv)|*.csv" };
        if (dialog.ShowDialog(Shell) != true) return;
        using var file = File.OpenRead(dialog.FileName);
        if (file.Length > 4 * 1024 * 1024) throw new InvalidDataException("Tender CSV must be at most 4 MiB.");
        using var csv = new TextFieldParser(file) { TrimWhiteSpace = true };
        csv.SetDelimiters(",");
        var columns = csv.ReadFields();
        if (columns is not [var id,var rate] ||
            !id.Equals("ItemId",StringComparison.OrdinalIgnoreCase) || !rate.Equals("Rate",StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Tender CSV must begin with ItemId,Rate.");
        var rates = new List<TenderRate>();
        while (!csv.EndOfData)
        {
            var line = csv.LineNumber;
            if (csv.ReadFields() is not [var itemId,var amount] ||
                !decimal.TryParse(amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var value))
                throw new InvalidDataException($"Invalid tender rate on line {line}.");
            rates.Add(new(itemId,value));
        }
        var rows = IssueComparison.Tender(choice.Issue,rates);
        results.ItemsSource = rows;
        var exceptions = rows.Count(row => row.Status != "Matched");
        report = new { Type = "Tender return", choice.Issue.EstimateId, choice.Issue.Revision,
            choice.Issue.Pricing.Policy.Currency, Rows = rows, MatchedSubtotal = rows.Sum(row => row.Amount), Exceptions = exceptions };
        status.Text = $"Matched subtotal {choice.Issue.Pricing.Policy.Currency} {rows.Sum(row => row.Amount)}" +
            (exceptions == 0 ? " · Complete return" : $" · {exceptions} unmatched or missing rows");
    }

    private void ExportReview()
    {
        if (report is null) throw new ArgumentException("Run a comparison, import a tender, or open approval history first.");
        var file = new SaveFileDialog { Filter = "Review report (*.json)|*.json", OverwritePrompt = false, AddExtension = true };
        if (file.ShowDialog(Shell) != true) return;
        var directory = Path.GetDirectoryName(file.FileName)!;
        var temporary = Path.Combine(directory,$".esti-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temporary,System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(report));
            File.Move(temporary,file.FileName);
        }
        finally { File.Delete(temporary); }
        status.Text = $"Exported {Path.GetFileName(file.FileName)}";
    }
}
