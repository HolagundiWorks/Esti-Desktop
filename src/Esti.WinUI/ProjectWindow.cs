using System.Data.Common;
using System.Text.Json;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Windows.Storage.Pickers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Media;

namespace Esti.WinUI;

public sealed partial class ProjectWindow : Window
{
    private const string ProjectExtension = ".esti";
    private readonly IProjectWorkbook workbook = new SqliteProjectWorkbook();
    private readonly SqliteProjectHistory history;
    private readonly OfficeDirectory office;
    private readonly RateCard rates;
    private Project? project;
    private string? projectPath;
    private bool readOnly;
    private bool busy;
    private Func<bool>? hasPendingEdit;
    private Func<Task>? saveEditor;
    private string activeSection = "projects";

    public ProjectWindow()
    {
        InitializeComponent();
        Title = "ESTI · WinUI 3 preview";
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1140, 760));
        var folder = AppContext.BaseDirectory;
        var data = File.Exists(Path.Combine(folder, "ESTI.portable"))
            ? Path.Combine(folder, "Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ESTI");
        history = new SqliteProjectHistory(Path.Combine(data, "preferences.sqlite"));
        office = new OfficeDirectory(Path.Combine(data, "office.json"));
        rates = new RateCard(Path.Combine(folder, "Esti_SOR_CSV"), Path.Combine(data, "RateCards"));
        AppWindow.Closing += GuardClose;
        Status.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) =>
            FrameworkElementAutomationPeer.CreatePeerForElement(Status)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged));
        ShowProjects();
        InitializeAppearance();
    }

    private async void GuardClose(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
    {
        if (busy) { args.Cancel = true; return; }
        if (hasPendingEdit?.Invoke() != true) return;
        args.Cancel = true;
        if (!await CanLeave()) return;
        hasPendingEdit = null;
        Close();
    }

    private async Task<bool> CanLeave()
    {
        if (hasPendingEdit?.Invoke() != true) return true;
        var dialog = new ContentDialog
        {
            XamlRoot = ShellRoot.XamlRoot, Title = "Discard unsaved changes?",
            PrimaryButtonText = "Discard", CloseButtonText = "Keep editing", DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        try { await action(); }
        catch (Exception error) when (error is IOException or InvalidDataException or DbException or JsonException
            or UnauthorizedAccessException or ArgumentException or InvalidOperationException
            or Microsoft.VisualBasic.FileIO.MalformedLineException)
        {
            Status.Text = error.Message;
        }
        finally { busy = false; }
    }

    private static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap,
        FontFamily = (FontFamily)Microsoft.UI.Xaml.Application.Current.Resources["EstiFont"] };

    private Button Action(string text, Func<Task> action, bool primary = false)
    {
        var button = new Button { Content = text, MinHeight = 32 };
        if (primary) button.Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"];
        button.Click += async (_, _) => await Run(action);
        return button;
    }

    private static VariableSizedWrapGrid Actions(params Button[] buttons)
    {
        var bar = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal };
        foreach (var button in buttons)
        {
            button.Margin = new Thickness(0, 0, 8, 6);
            bar.Children.Add(button);
        }
        return bar;
    }

    private StackPanel Show(string section, string heading)
    {
        activeSection = section;
        hasPendingEdit = null;
        saveEditor = null;
        var page = new StackPanel { Spacing = 16, Padding = new Thickness(24) };
        var title = new TextBlock { Text = heading, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["WorkspaceHeading"] };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        page.Children.Add(title);
        Workspace.Content = new ScrollViewer { Content = page };
        ProjectTitle.Text = project?.Details.Name ?? "Projects";
        ProjectNumber.Text = project?.Details.Number ?? "";
        DetailsLink.Visibility = EstimatesLink.Visibility = AgreementLink.Visibility = project is null ? Visibility.Collapsed : Visibility.Visible;
        RateNavigation.Visibility = section == "rates" ? Visibility.Visible : Visibility.Collapsed;
        Sidebar.SelectedItem = section switch
        {
            "projects" => ProjectsLink, "details" => DetailsLink, "estimates" => EstimatesLink, "agreement" => AgreementLink,
            "settings" => Sidebar.SettingsItem, _ => null
        };
        return page;
    }

    private async void SelectSection(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var section = args.IsSettingsSelected ? "settings" : (args.SelectedItem as NavigationViewItem)?.Tag as string;
        if (busy || section is null || section == activeSection) return;
        await Run(async () =>
        {
            if (!await CanLeave())
            {
                Sidebar.SelectedItem = activeSection switch
                {
                    "details" => DetailsLink, "estimates" => EstimatesLink, "agreement" => AgreementLink,
                    "projects" => ProjectsLink, "settings" => Sidebar.SettingsItem, _ => null
                };
                return;
            }
            if (section == "details" && project is not null) ShowDetails(project.Details, false);
            else if (section == "estimates" && project is not null) ShowEstimates();
            else if (section == "agreement" && project is not null) ShowAgreement();
            else if (section == "settings") ShowAppearance();
            else ShowProjects();
        });
    }

    private void FocusWorkspace(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (FocusManager.FindFirstFocusableElement(Workspace) is Control first)
            args.Handled = first.Focus(FocusState.Keyboard);
    }

    private async Task<string?> PickOpen(string extension)
    {
        var picker = new FileOpenPicker(AppWindow.Id);
        picker.FileTypeFilter.Add(extension);
        return (await picker.PickSingleFileAsync())?.Path;
    }

    private async Task<string?> PickSave(string extension, string label, string suggested)
    {
        var picker = new FileSavePicker(AppWindow.Id) { SuggestedFileName = suggested, DefaultFileExtension = extension };
        picker.FileTypeChoices.Add(label, new List<string> { extension });
        return (await picker.PickSaveFileAsync())?.Path;
    }

    private void ShowProjects()
    {
        var page = Show("projects", "Projects");
        page.Children.Add(Actions(Action("New project", CreateProject, true), Action("Open project…", () => ChooseProject(false))));
        try
        {
            var remember = new CheckBox { Content = "Remember recent projects", IsChecked = history.RememberProjects };
            remember.Click += async (_, _) => await Run(() =>
            {
                history.SetRememberProjects(remember.IsChecked == true);
                ShowProjects();
                return Task.CompletedTask;
            });
            page.Children.Add(remember);
            page.Children.Add(Label("Recent projects"));
            var recent = new ListView { ItemsSource = history.ReadRecent(), DisplayMemberPath = "Name", MaxHeight = 260 };
            AutomationProperties.SetName(recent, "Recent projects");
            page.Children.Add(recent);
            page.Children.Add(Actions(
                Action("Open or locate…", async () =>
                {
                    if (recent.SelectedItem is not RecentProject item || !await CanLeave()) return;
                    var file = File.Exists(item.Path) ? item.Path : await PickOpen(ProjectExtension);
                    if (file is not null) Open(file, false, item);
                }),
                Action("Archive from list", () =>
                {
                    if (recent.SelectedItem is RecentProject item) history.Archive(item.Path);
                    ShowProjects();
                    return Task.CompletedTask;
                })));
        }
        catch (Exception error) when (error is IOException or DbException or UnauthorizedAccessException)
        {
            Status.Text = "Recent projects are unavailable.";
        }
    }

    private async Task ChooseProject(bool inspection)
    {
        if (!await CanLeave()) return;
        var file = await PickOpen(ProjectExtension);
        if (file is not null) Open(file, inspection);
    }

    private void Open(string file, bool inspection, RecentProject? recent = null)
    {
        var snapshot = workbook.OpenReadOnly(file);
        if (recent is not null && snapshot.Project.Id != recent.ProjectId)
            throw new InvalidDataException("The selected workbook belongs to a different project.");
        var fileReadOnly = inspection || File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly);
        project = fileReadOnly ? snapshot.Project : workbook.Open(file);
        projectPath = file;
        readOnly = fileReadOnly;
        ShowDetails(project.Details, false);
        Status.Text = $"Opened{(readOnly ? " read-only" : "")} · {file}";
        history.Record(new RecentProject(file, project.Id, project.Details.Name), recent?.Path);
    }

    private async Task CreateProject()
    {
        if (!await CanLeave()) return;
        ShowDetails(new ProjectDetails("", "", "", ""), true, creating: true);
    }

    private void ShowDetails(ProjectDetails details, bool editing, bool creating = false)
    {
        var page = Show("details", creating ? "New project" : "Project details");
        if (!editing)
        {
            foreach (var (key, value) in new[] {
                ("Project name", details.Name), ("Project number", details.Number), ("Location", details.Location),
                ("Site address", details.Profile.SiteAddress), ("Scope and exclusions", details.Profile.Scope),
                ("Client", details.Client), ("Contractor", details.Profile.Contractor),
                ("Client address", details.Profile.ClientAddress), ("Client contact", details.Profile.ClientContact),
                ("Client requisition reference", details.Profile.ClientReference),
                ("Prepared by", details.Profile.Engineer), ("Checked by", details.Profile.CheckedBy),
                ("Designation and discipline", details.Profile.Designation), ("Registration or credentials", details.Profile.Registration),
                ("Sanction reference", details.Profile.SanctionReference), ("Rate basis", details.Profile.RateBasis) })
                page.Children.Add(new StackPanel { Spacing = 4, Children = { Label(key), Label(string.IsNullOrWhiteSpace(value) ? "—" : value) } });
            if (!readOnly) page.Children.Add(Action("Edit project details", () =>
            {
                ShowDetails(details, true);
                return Task.CompletedTask;
            }, true));
            return;
        }

        var profile = office.Read();
        var name = AddText(page, "Project name (required)", details.Name);
        var number = AddText(page, "Project number", details.Number);
        var location = AddText(page, "Location", details.Location);
        var site = AddText(page, "Site address", details.Profile.SiteAddress);
        var scope = AddText(page, "Scope and exclusions", details.Profile.Scope);
        var client = AddChoice(page, "Client", details.Client, profile.Clients.Select(item => item.Name));
        var address = AddText(page, "Client address", details.Profile.ClientAddress);
        var contact = AddText(page, "Client contact", details.Profile.ClientContact);
        var reference = AddText(page, "Client requisition reference", details.Profile.ClientReference);
        var contractor = AddChoice(page, "Contractor", details.Profile.Contractor, profile.Contractors.Select(item => item.Name));
        var engineer = AddChoice(page, "Prepared by", details.Profile.Engineer, profile.Engineers);
        var checker = AddChoice(page, "Checked by", details.Profile.CheckedBy, profile.Engineers);
        var designation = AddText(page, "Designation and discipline", details.Profile.Designation);
        var registration = AddText(page, "Registration or credentials", details.Profile.Registration);
        var sanction = AddText(page, "Sanction reference", details.Profile.SanctionReference);
        var basis = AddText(page, "SOR edition and rate basis", details.Profile.RateBasis);
        ProjectDetails Read() => details with
        {
            Name = name.Text, Number = number.Text, Location = location.Text, Client = (string?)client.SelectedItem ?? "",
            Profile = details.Profile with
            {
                Contractor = (string?)contractor.SelectedItem ?? "", SiteAddress = site.Text, Scope = scope.Text,
                Engineer = (string?)engineer.SelectedItem ?? "", CheckedBy = (string?)checker.SelectedItem ?? "",
                ClientAddress = address.Text, ClientContact = contact.Text, ClientReference = reference.Text,
                Designation = designation.Text, Registration = registration.Text,
                SanctionReference = sanction.Text, RateBasis = basis.Text
            }
        };
        hasPendingEdit = () => Read() != details;
        saveEditor = async () =>
        {
            var input = Read().Validated();
            if (profile.Company.Name.Length > 0)
                input = input with { Profile = input.Profile with { Company = profile.Company.Name, CompanyAddress = profile.Company.Address ?? "" } };
            if (creating)
            {
                var file = await PickSave(ProjectExtension, "ESTI workbook", input.Name);
                if (file is null) return;
                project = workbook.Create(file, input);
                projectPath = file;
                readOnly = false;
            }
            else if (project is not null && projectPath is not null)
                project = workbook.Save(projectPath, project with { Details = input });
            if (project is null || projectPath is null) return;
            ShowDetails(project.Details, false);
            Status.Text = $"Saved · {projectPath}";
            history.Record(new RecentProject(projectPath, project.Id, project.Details.Name));
        };
        page.Children.Add(Actions(Action("Save project", saveEditor, true), Action("Cancel", () =>
        {
            if (project is null) ShowProjects();
            else ShowDetails(project.Details, false);
            return Task.CompletedTask;
        })));
        name.Focus(FocusState.Programmatic);
    }

    private static TextBox AddText(StackPanel page, string title, string value)
    {
        var box = new TextBox { Header = title, Text = value ?? "", MaxWidth = 680, HorizontalAlignment = HorizontalAlignment.Stretch };
        page.Children.Add(box);
        return box;
    }

    private static ComboBox AddChoice(StackPanel page, string title, string value, IEnumerable<string> options)
    {
        var box = new ComboBox { Header = title, ItemsSource = options.Append(value).Prepend("").Distinct().ToArray(),
            MaxWidth = 680, HorizontalAlignment = HorizontalAlignment.Stretch };
        box.SelectedItem = value;
        page.Children.Add(box);
        return box;
    }

    private async void ShowProjectList(object sender, RoutedEventArgs args) =>
        await Run(async () => { if (await CanLeave()) ShowProjects(); });
    private async void NewProject(object sender, RoutedEventArgs args) => await Run(CreateProject);
    private async void OpenProject(object sender, RoutedEventArgs args) => await Run(() => ChooseProject(false));
    private async void OpenReadOnly(object sender, RoutedEventArgs args) => await Run(() => ChooseProject(true));
    private async void SaveProject(object sender, RoutedEventArgs args) =>
        await Run(saveEditor ?? (() => Task.CompletedTask));
    private async void CloseProject(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (!await CanLeave()) return;
        project = null;
        projectPath = null;
        readOnly = false;
        ShowProjects();
        Status.Text = "Ready";
    });
    private async void DuplicateProject(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (project is null || projectPath is null || readOnly || !await CanLeave()) return;
        var destination = await PickSave(ProjectExtension, "ESTI workbook", $"{project.Details.Name} copy");
        if (destination is null) return;
        workbook.Duplicate(projectPath, destination, project);
        Open(destination, false);
    });
    private async void BackupProject(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (projectPath is null) return;
        var destination = await PickSave(".estibak", "ESTI backup", Path.GetFileNameWithoutExtension(projectPath));
        if (destination is null) return;
        workbook.CopySnapshot(projectPath, destination);
        Status.Text = $"Backup created · {destination}";
    });
    private async void RestoreProject(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (!await CanLeave()) return;
        var backup = await PickOpen(".estibak");
        if (backup is null) return;
        var destination = await PickSave(ProjectExtension, "ESTI workbook", "Restored project");
        if (destination is null) return;
        workbook.CopySnapshot(backup, destination);
        Open(destination, false);
    });

    private async void ExportProjectPackage(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (projectPath is not { } saved) return;
        var output = await PickSave(".estipkg", "ESTI project package", Path.GetFileNameWithoutExtension(saved));
        if (output is null) return;
        await Task.Run(() => PortableProject.Export(workbook, saved, output));
        Status.Text = $"Exported · {output}";
    });

    private async void RestoreProjectPackage(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (!await CanLeave()) return;
        var package = await PickOpen(".estipkg");
        if (package is null) return;
        var output = await PickSave(ProjectExtension, "ESTI workbook", "Imported project");
        if (output is null) return;
        await Task.Run(() => PortableProject.Restore(workbook, package, output));
        Open(output, false);
    });

    private async void ExportResourcePackage(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (projectPath is not { } saved) return;
        var output = await PickSave(".estires", "ESTI resource package", "Project resources");
        if (output is null) return;
        DefinitionExchange.ExportResources(output, workbook.OpenReadOnly(saved).Resources);
        Status.Text = $"Exported · {output}";
    });

    private async void ImportResourcePackage(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (readOnly || projectPath is not { } saved || project is not { } owner) return;
        var file = await PickOpen(".estires");
        if (file is null) return;
        var definitions = DefinitionExchange.ImportResources(file);
        workbook.PinResources(saved, owner.Id, definitions);
        Status.Text = $"Imported {definitions.Count:N0} resource versions.";
    });

    private async void ShowCompany(object sender, RoutedEventArgs args) =>
        await Run(async () => { if (await CanLeave()) ShowOffice("Company settings"); });
    private async void ShowClients(object sender, RoutedEventArgs args) =>
        await Run(async () => { if (await CanLeave()) ShowOffice("Clients"); });
    private async void ShowContractors(object sender, RoutedEventArgs args) =>
        await Run(async () => { if (await CanLeave()) ShowOffice("Contractors"); });
    private async void ShowRates(object sender, RoutedEventArgs args) =>
        await Run(async () => { if (await CanLeave()) ShowRateCard(); });
}
