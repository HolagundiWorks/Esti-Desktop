using System.Windows;
using Esti.Infrastructure;
using Microsoft.Win32;

namespace Esti.Desktop;

public partial class RateCreatorWorkspace : WorkspaceView
{
    private readonly RateCard card;
    private readonly string baseVersion;
    private RateCardReview? review;
    private string? csvPath;
    public string CreatedVersion { get; private set; } = "";

    public RateCreatorWorkspace(RateCard card, string baseVersion)
    {
        this.card = card;
        this.baseVersion = baseVersion;
        InitializeComponent();
        Basis.Text = $"Base version · {baseVersion}";
    }

    private void InvalidateReview(object sender, RoutedEventArgs args)
    {
        review = null;
        if (Commit is not null) Commit.IsEnabled = false;
        if (Feedback is not null) Feedback.Text = "";
    }

    private void Browse(object sender, RoutedEventArgs args)
    {
        var picker = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" };
        if (picker.ShowDialog(Shell) != true) return;
        csvPath = picker.FileName;
        SelectedFile.Text = csvPath;
        InvalidateReview(sender, args);
    }

    private void Export(object sender, RoutedEventArgs args)
    {
        var picker = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"ESTI-rates-{baseVersion}.csv" };
        if (picker.ShowDialog(Shell) == true) Run(() => card.Export(baseVersion, picker.FileName));
    }

    private void Review(object sender, RoutedEventArgs args)
    {
        InvalidateReview(sender, args);
        if (csvPath is null) { Feedback.Text = "Choose the edited CSV."; return; }
        Run(() =>
        {
            review = card.Review(VersionName.Text, baseVersion, csvPath);
            Feedback.Text = $"{review.ChangedRows:N0} records changed from {baseVersion}.";
            Commit.IsEnabled = true;
        });
    }

    private void Create(object sender, RoutedEventArgs args)
    {
        if (review is null) return;
        Run(() =>
        {
            card.Create(review);
            CreatedVersion = review.Name;
            Finish(true);
        });
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (RateCardWorkspace.IsRateError(error)) { Feedback.Text = error.Message; }
    }
}
