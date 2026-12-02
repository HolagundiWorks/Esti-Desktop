using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Esti.Application;

namespace Esti.Desktop;

public partial class SorImportWindow : WorkspaceView
{
    private readonly IResourceLibrary library;
    private CancellationTokenSource? operation;
    private SorCsv? csv;
    private SorPreview? staged;

    public SorImportWindow(IResourceLibrary library, string path)
    {
        InitializeComponent();
        this.library = library;
        SourceInput.Text = Path.GetFileName(path);
        Options.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => InvalidatePreview()));
        Options.AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler((_, _) => InvalidatePreview()));
        Loaded += LoadCsv;
        async void LoadCsv(object sender, RoutedEventArgs args)
        {
            Loaded -= LoadCsv;
            await Run(async token =>
            {
            csv = await Task.Run(() => SorCsv.Read(path, token), token);
            foreach (var (box, name) in new[] { (CodeMap,"Code"), (DescriptionMap,"Description"), (UnitMap,"Unit"), (RateMap,"Rate") })
            {
                box.ItemsSource = csv.Headers;
                box.SelectedIndex = Array.FindIndex(csv.Headers, h => string.Equals(h.Trim(), name, StringComparison.OrdinalIgnoreCase));
            }
            Status.Text = "Map columns and enter catalogue details, then preview.";
            });
        }
    }

    private void InvalidatePreview()
    {
        staged = null;
        GridPreview.ItemsSource = null;
        ImportButton.IsEnabled = false;
    }

    private async void Preview(object sender, RoutedEventArgs args)
    {
        if (csv is null) return;
        InvalidatePreview();
        var catalogue = new SorCatalogue(CatalogueInput.Text.Trim(), EditionInput.Text.Trim(),
            CurrencyInput.Text.Trim().ToUpperInvariant(), SourceInput.Text.Trim(), RightsInput.Text.Trim());
        var mapping = new SorMapping(CodeMap.SelectedIndex, DescriptionMap.SelectedIndex, UnitMap.SelectedIndex, RateMap.SelectedIndex);
        var culture = Decimals.SelectedIndex == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("de-DE");
        await Run(async token =>
        {
            staged = await Task.Run(() => csv.Preview(catalogue, mapping, culture,
                library.CatalogueCodes(catalogue.Name, catalogue.Edition), token), token);
            GridPreview.ItemsSource = staged.Rows;
            Status.Text = $"{staged.Rows.Count} rows · {staged.Rows.Count(r => r.Error.Length > 0)} rows with errors";
        });
    }

    private async void Commit(object sender, RoutedEventArgs args)
    {
        if (staged is not { CanImport: true } preview) return;
        if (await Run(token => Task.Run(() => library.Import(preview, token), token)))
            Finish(true);
    }

    private async Task<bool> Run(Func<CancellationToken,Task> action)
    {
        if (operation is not null) return false;
        using var cancellation = new CancellationTokenSource();
        operation = cancellation;
        Options.IsEnabled = PreviewButton.IsEnabled = ImportButton.IsEnabled = false;
        Status.Text = "Working…";
        try { await action(cancellation.Token); return true; }
        catch (OperationCanceledException) { Status.Text = "Cancelled."; }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or DbException or UnauthorizedAccessException)
        { Status.Text = error.Message; }
        finally
        {
            operation = null;
            Options.IsEnabled = true;
            PreviewButton.IsEnabled = csv is not null;
            ImportButton.IsEnabled = staged?.CanImport == true;
        }
        return false;
    }

    private void Cancel(object sender, RoutedEventArgs args) => Finish();
    internal override bool CanLeave()
    {
        if (operation is null) return true;
        operation.Cancel();
        return false;
    }
}
