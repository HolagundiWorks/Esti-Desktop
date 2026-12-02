using System.Data.Common;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Esti.Application;
using Esti.Domain;
using Microsoft.Win32;

namespace Esti.Desktop;

public partial class ResourceLibraryWindow : WorkspaceView
{
    private readonly IResourceLibrary library;
    private readonly Action<WorkDefinition>? pin;
    private readonly Predicate<WorkDefinition>? choose;
    public WorkDefinition? SelectedDefinition { get; private set; }

    public ResourceLibraryWindow(IResourceLibrary library, Action<WorkDefinition>? pin, Predicate<WorkDefinition>? choose = null)
    {
        InitializeComponent();
        this.library = library;
        this.pin = pin;
        this.choose = choose;
        if (choose is not null)
        {
            Title = "Select a work item";
            PinButton.Content = "Use selected work";
            LibraryCommands.Visibility = Visibility.Collapsed;
        }
        RefreshResults();
        PinButton.IsEnabled = false;
        PinButton.Visibility = pin is null && choose is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void NewDefinition(object sender, RoutedEventArgs args)
    {
        Versions.SelectedItem = null;
        ShowDefinition(null);
        NameInput.Focus();
    }

    private void Search(object sender, RoutedEventArgs args) => Run(RefreshResults);

    private void RefreshResults()
    {
        var catalogue = DefaultCatalogue.SelectedIndex <= 0 ? "" :
            (string)((ComboBoxItem)DefaultCatalogue.SelectedItem).Content;
        var results = library.List(SearchCode.Text.Trim(), catalogue);
        Versions.ItemsSource = choose is null ? results : results.Where(item => choose(item)).ToArray();
    }

    private async void ImportCsv(object sender, RoutedEventArgs args)
    {
        var file = new OpenFileDialog { Filter = "SOR CSV (*.csv)|*.csv" };
        if (file.ShowDialog(Shell) != true) return;
        var dialog = new SorImportWindow(library, file.FileName);
        if (!await dialog.ShowInWorkspace()) return;
        Run(() =>
        {
            RefreshResults();
            Feedback.Text = "Catalogue imported.";
        });
    }

    private void SelectVersion(object sender, SelectionChangedEventArgs args) =>
        ShowDefinition(Versions.SelectedItem as WorkDefinition);

    private void ShowDefinition(WorkDefinition? definition)
    {
        NameInput.Text = definition?.Name ?? "";
        UnitInput.Text = definition?.Unit ?? "";
        CatalogueInput.Text = definition?.Catalogue ?? "";
        EditionInput.Text = definition?.Edition ?? "";
        SourceInput.Text = definition?.Source ?? "";
        RightsInput.Text = definition?.Rights ?? "";
        PinButton.IsEnabled = definition is not null && (pin is not null || choose is not null);
        PublishButton.IsEnabled = string.IsNullOrEmpty(definition?.Code);
        Feedback.Text = "";
    }

    private void Publish(object sender, RoutedEventArgs args)
    {
        var selected = Versions.SelectedItem as WorkDefinition;
        Run(() =>
        {
            var saved = library.Publish(new WorkDefinition(selected?.Id ?? "", selected?.Version ?? 0,
                NameInput.Text, UnitInput.Text, CatalogueInput.Text, EditionInput.Text, SourceInput.Text, RightsInput.Text, ""));
            Versions.ItemsSource = library.List();
            SearchCode.Clear();
            DefaultCatalogue.SelectedIndex = 0;
            Versions.SelectedItem = saved;
            Feedback.Text = $"Published {saved.Label}";
        });
    }

    private void Pin(object sender, RoutedEventArgs args)
    {
        if (Versions.SelectedItem is not WorkDefinition selected) return;
        if (choose is not null)
        {
            SelectedDefinition = selected;
            Finish(true);
            return;
        }
        if (pin is null) return;
        Run(() =>
        {
            pin(selected);
            Feedback.Text = $"Pinned {selected.Label}";
        });
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException
            or UnauthorizedAccessException or DbException or InvalidDataException)
        {
            Feedback.Text = error.Message;
        }
    }
}
