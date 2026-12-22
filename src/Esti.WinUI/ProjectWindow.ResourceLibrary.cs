using System.Globalization;
using Esti.Application;
using Esti.Domain;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

public sealed partial class ProjectWindow
{
    /// <summary>
    /// The local work-definition library: search every definition and version, publish a new definition or a new
    /// version of one, pin it to the open project, and import a rate schedule from CSV with column mapping and preview.
    /// </summary>
    private void ShowResourceLibrary()
    {
        var page = Show("library", "Resource library");
        page.Children.Add(Label("Definitions are immutable once published. Publishing a changed entry creates the next version, and projects keep the version they pinned."));

        var search = AddText(page, "Code prefix", "");
        var catalogues = new ComboBox { Header = "Catalogue" };
        var list = new ListView { DisplayMemberPath = "Label", MaxHeight = 320, Header = "Definitions" };
        AsTable(list, Column<WorkDefinition>("Definition", 1, item => item.Label));
        AutomationProperties.SetName(list, "Work definitions");
        var count = Label("");
        void Refresh()
        {
            var filter = catalogues.SelectedIndex <= 0 ? "" : (string)catalogues.SelectedItem;
            var found = localCatalogue.List(search.Text.Trim(), filter);
            list.ItemsSource = found.Take(200).ToArray();
            count.Text = found.Count > 200 ? $"Showing 200 of {found.Count:N0}. Narrow the code prefix." : $"{found.Count:N0} definition{(found.Count == 1 ? "" : "s")}.";
        }
        void LoadCatalogues()
        {
            var chosen = catalogues.SelectedItem as string;
            var names = localCatalogue.List().Select(item => item.Catalogue).Where(name => name.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase);
            catalogues.ItemsSource = names.Prepend("All catalogues").ToArray();
            catalogues.SelectedItem = chosen is not null && ((IEnumerable<string>)catalogues.ItemsSource).Contains(chosen) ? chosen : "All catalogues";
        }
        LoadCatalogues();
        search.TextChanged += (_, _) => Refresh();
        catalogues.SelectionChanged += (_, _) => Refresh();
        page.Children.Add(FormColumn(catalogues));
        Refresh();
        page.Children.Add(list);
        page.Children.Add(count);

        var form = WorkspaceSection("Publish definition");
        page.Children.Add(form);
        var name = AddText(form, "Name or specification", "");
        name.AcceptsReturn = true;
        name.TextWrapping = TextWrapping.Wrap;
        var unit = AddText(form, "Unit", "");
        var catalogue = AddText(form, "Catalogue", "");
        var edition = AddText(form, "Edition", "");
        var source = AddText(form, "Source", "");
        var rights = AddText(form, "Rights or licence", "");
        var versionNote = Label("Choose a definition to publish its next version, or enter a new one.");
        form.Children.Add(versionNote);
        list.SelectionChanged += (_, _) =>
        {
            var definition = list.SelectedItem as WorkDefinition;
            name.Text = definition?.Name ?? "";
            unit.Text = definition?.Unit ?? "";
            catalogue.Text = definition?.Catalogue ?? "";
            edition.Text = definition?.Edition ?? "";
            source.Text = definition?.Source ?? "";
            rights.Text = definition?.Rights ?? "";
            versionNote.Text = definition is null ? "Choose a definition to publish its next version, or enter a new one."
                : string.IsNullOrEmpty(definition.Code) ? $"Publishing creates version {definition.Version + 1} of this definition."
                : "Imported schedule items are read-only. Enter a new definition to add your own.";
        };
        var publish = Action("Publish", () =>
        {
            var current = list.SelectedItem as WorkDefinition;
            if (current is { Code.Length: > 0 }) throw new ArgumentException("Imported schedule items cannot be changed.");
            var saved = localCatalogue.Publish(new WorkDefinition(current?.Id ?? "", current?.Version ?? 0, name.Text, unit.Text,
                catalogue.Text, edition.Text, source.Text, rights.Text, ""));
            search.Text = "";
            LoadCatalogues();
            Refresh();
            list.SelectedItem = ((IEnumerable<WorkDefinition>)list.ItemsSource).FirstOrDefault(item => item.Id == saved.Id && item.Version == saved.Version);
            ReportStatus($"Published {saved.Label}");
            return Task.CompletedTask;
        }, true);
        var commands = new List<Button> { publish };
        if (project is not null && projectPath is not null && !readOnly)
            commands.Add(Action("Pin to project", () =>
            {
                if (list.SelectedItem is not WorkDefinition item) throw new ArgumentException("Select a definition to pin.");
                workbook.PinResource(projectPath, project.Id, item);
                ReportStatus($"Pinned {item.Label}");
                return Task.CompletedTask;
            }));
        form.Children.Add(Actions([.. commands]));

        var import = WorkspaceSection("Import a schedule of rates");
        page.Children.Add(import);
        AddTip(import, "Choose a CSV with a header row, map its columns (rates are in Indian rupees, ₹), enter the catalogue details and preview before importing.");
        var details = new StackPanel { Spacing = WorkspaceSpacing.Related, Visibility = Visibility.Collapsed };
        var fileLabel = Label("");
        var maps = new[] { "Code", "Description", "Unit", "Rate" }.Select(field => new ComboBox { Header = $"{field} column" }).ToArray();
        foreach (var box in maps) details.Children.Add(FormColumn(box));
        var catalogueName = AddText(details, "Catalogue name", "");
        var catalogueEdition = AddText(details, "Edition", "");
        var importSource = AddText(details, "Source", "");
        var importRights = AddText(details, "Rights or licence", "");
        var decimals = new ComboBox { Header = "Decimal format", ItemsSource = new[] { "1,234.56 (point)", "1.234,56 (comma)" }, SelectedIndex = 0 };
        details.Children.Add(FormColumn(decimals));
        var summary = Label("");
        var errors = new ListView { MaxHeight = 220, Header = "Rows needing attention", Visibility = Visibility.Collapsed };
        AsTable(errors, Column<string>("Line and problem", 1, row => row));
        SorCsv? csv = null;
        SorPreview? staged = null;
        Button? commit = null;
        void Invalidate()
        {
            staged = null;
            errors.Visibility = Visibility.Collapsed;
            summary.Text = "";
            if (commit is not null) commit.IsEnabled = false;
        }
        foreach (var box in maps) box.SelectionChanged += (_, _) => Invalidate();
        foreach (var box in new[] { catalogueName, catalogueEdition, importSource, importRights })
            box.TextChanged += (_, _) => Invalidate();
        decimals.SelectionChanged += (_, _) => Invalidate();

        var preview = Action("Preview import", async () =>
        {
            if (csv is null) throw new ArgumentException("Choose a CSV first.");
            Invalidate();
            var details2 = new SorCatalogue(catalogueName.Text.Trim(), catalogueEdition.Text.Trim(),
                Rupee.Code, importSource.Text.Trim(), importRights.Text.Trim());
            var mapping = new SorMapping(maps[0].SelectedIndex, maps[1].SelectedIndex, maps[2].SelectedIndex, maps[3].SelectedIndex);
            var culture = decimals.SelectedIndex == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo("de-DE");
            var existing = localCatalogue.CatalogueCodes(details2.Name, details2.Edition);
            var table = csv;
            staged = await Working("Checking rows…", () => table.Preview(details2, mapping, culture, existing, CancellationToken.None));
            var bad = staged.Rows.Where(row => row.Error.Length > 0).ToArray();
            summary.Text = $"{staged.Rows.Count:N0} rows · {bad.Length:N0} with errors";
            errors.ItemsSource = bad.Take(100).Select(row => $"Line {row.Line}: {row.Error}").ToArray();
            errors.Visibility = bad.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (commit is not null) commit.IsEnabled = staged.CanImport;
        });
        commit = Action("Import", async () =>
        {
            if (staged is not { CanImport: true } ready) throw new ArgumentException("Preview the import and resolve its errors first.");
            await Working("Importing…", () => localCatalogue.Import(ready, CancellationToken.None));
            var rowCount = ready.Rows.Count;
            ShowResourceLibrary();
            ReportStatus($"Imported {rowCount:N0} items into {ready.Catalogue.Name} {ready.Catalogue.Edition}.");
        }, true);
        commit.IsEnabled = false;
        details.Children.Add(fileLabel);
        details.Children.Add(summary);
        details.Children.Add(errors);
        details.Children.Add(Actions(preview, commit));

        import.Children.Add(Action("Choose SOR CSV…", async () =>
        {
            var file = await PickOpen(".csv");
            if (file is null) return;
            var read = await Working("Reading the file…", () => SorCsv.Read(file, CancellationToken.None));
            csv = read;
            string[] names = ["Code", "Description", "Unit", "Rate"];
            for (var index = 0; index < maps.Length; index++)
            {
                maps[index].ItemsSource = read.Headers;
                maps[index].SelectedIndex = Array.FindIndex(read.Headers, header =>
                    string.Equals(header.Trim(), names[index], StringComparison.OrdinalIgnoreCase));
            }
            fileLabel.Text = $"{Path.GetFileName(file)} · {read.Headers.Length} columns";
            Invalidate();
            details.Visibility = Visibility.Visible;
        }));
        import.Children.Add(details);
    }
}
