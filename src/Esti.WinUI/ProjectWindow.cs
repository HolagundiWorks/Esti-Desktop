using System.Data.Common;
using System.Runtime.InteropServices;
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
    private const int WindowCornerPreference = 33;
    private const int DoNotRoundWindow = 1;

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);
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
    private Func<Task>? SaveEditor
    {
        get => saveEditor;
        set
        {
            saveEditor = value;
            UpdateProjectCommands();
        }
    }
    private string activeSection = "projects";
    private BreadcrumbStep[] breadcrumbParents = [];

    private sealed record BreadcrumbStep(string Label, Action Navigate);

    public ProjectWindow()
    {
        InitializeComponent();
        Title = "ESTI · WinUI 3 preview";
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            _ = DwmSetWindowAttribute(WinRT.Interop.WindowNative.GetWindowHandle(this), WindowCornerPreference,
                DoNotRoundWindow, sizeof(int));
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
        {
            ShellTitleBar.Visibility = Visibility.Visible;
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(ShellTitleBar);
            Sidebar.IsPaneToggleButtonVisible = false;
        }
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1140, 760));
        var folder = AppContext.BaseDirectory;
        var data = File.Exists(Path.Combine(folder, "ESTI.portable"))
            ? Path.Combine(folder, "Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ESTI");
        history = new SqliteProjectHistory(Path.Combine(data, "preferences.sqlite"));
        office = new OfficeDirectory(Path.Combine(data, "office.json"));
        rates = new RateCard(Path.Combine(folder, "Esti_SOR_CSV"), Path.Combine(data, "RateCards"));
        AppWindow.Closing += GuardClose;
        Status.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => AnnounceStatus());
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
            ReportStatus(error.Message);
        }
        finally { busy = false; }
    }

    private void AnnounceStatus() => FrameworkElementAutomationPeer.CreatePeerForElement(Status)
        ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);

    private void ReportStatus(string message)
    {
        if (Status.Text == message) AnnounceStatus();
        else Status.Text = message;
    }

    private static void FocusWhenLoaded(Control control)
    {
        control.Loaded += MoveFocus;
        void MoveFocus(object sender, RoutedEventArgs args)
        {
            control.Loaded -= MoveFocus;
            control.Focus(FocusState.Programmatic);
        }
    }

    private static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap,
        FontFamily = (FontFamily)Microsoft.UI.Xaml.Application.Current.Resources["EstiFont"] };

    private static TextBlock SectionHeading(string text)
    {
        var heading = new TextBlock { Text = text, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["WorkspaceSectionHeading"] };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        return heading;
    }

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

    private StackPanel Show(string section, string heading, BreadcrumbStep[]? parents = null, string? breadcrumbLabel = null)
    {
        activeSection = section;
        breadcrumbParents = parents ?? [];
        WorkspaceBreadcrumbs.ItemsSource = breadcrumbParents.Select(step => step.Label).Append(breadcrumbLabel ?? heading).ToArray();
        WorkspaceBreadcrumbs.Visibility = breadcrumbParents.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        hasPendingEdit = null;
        SaveEditor = null;
        var page = new StackPanel { Spacing = 16, Padding = new Thickness(24) };
        var title = new TextBlock { Text = heading, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["WorkspaceHeading"] };
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        page.Children.Add(title);
        Workspace.Content = new ScrollViewer { Content = page };
        ProjectIdentity.Visibility = project is null ? Visibility.Collapsed : Visibility.Visible;
        ProjectTitle.Text = project?.Details.Name ?? "";
        ProjectNumber.Text = project?.Details.Number ?? "";
        ProjectNumber.Visibility = ProjectNumber.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        DetailsLink.Visibility = EstimatesLink.Visibility = AgreementLink.Visibility = project is null ? Visibility.Collapsed : Visibility.Visible;
        RateNavigation.Visibility = section == "rates" ? Visibility.Visible : Visibility.Collapsed;
        Sidebar.SelectedItem = section switch
        {
            "projects" => ProjectsLink, "details" => DetailsLink, "estimates" => EstimatesLink, "agreement" => AgreementLink,
            "settings" => Sidebar.SettingsItem, _ => null
        };
        return page;
    }

    private BreadcrumbStep[] ProjectBreadcrumbs()
    {
        var root = new BreadcrumbStep("Projects", ShowProjects);
        if (project is not { } owner) return [root];
        return [root, new(owner.Details.Name, () => ShowDetails(owner.Details, false))];
    }

    private BreadcrumbStep[] EstimateBreadcrumbs() =>
        [.. ProjectBreadcrumbs(), new("Estimates", () => ShowEstimates())];

    private async void OpenBreadcrumb(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (args.Index < 0 || args.Index >= breadcrumbParents.Length) return;
        var destination = breadcrumbParents[args.Index];
        await Run(async () =>
        {
            if (await CanLeave()) destination.Navigate();
        });
    }

    private async void SelectSection(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var section = args.IsSettingsSelected ? "settings" : (args.SelectedItem as NavigationViewItem)?.Tag as string;
        if (section is not null) await NavigateToSection(section);
    }

    private Task NavigateToSection(string section)
    {
        if (busy || section == activeSection) return Task.CompletedTask;
        return Run(async () =>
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

    private void ToggleNavigationPane(TitleBar sender, object args) => Sidebar.IsPaneOpen = !Sidebar.IsPaneOpen;

    private void FocusWorkspace(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (Sidebar.DisplayMode != NavigationViewDisplayMode.Expanded)
            Sidebar.IsPaneOpen = false;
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
            var recent = new ListView { DisplayMemberPath = "Name", MaxHeight = 260 };
            var empty = Label("");
            var heading = SectionHeading("Recent projects");
            AutomationProperties.SetLabeledBy(recent, heading);
            var open = Action("Open or locate…", async () =>
            {
                if (recent.SelectedItem is not RecentProject item || !await CanLeave()) return;
                var file = File.Exists(item.Path) ? item.Path : await PickOpen(ProjectExtension);
                if (file is not null) Open(file, false, item);
            });
            var archive = Action("Archive from list", () =>
            {
                if (recent.SelectedItem is not RecentProject item) return Task.CompletedTask;
                history.Archive(item.Path);
                RefreshRecent();
                if (recent.Visibility == Visibility.Visible) recent.Focus(FocusState.Programmatic);
                else remember.Focus(FocusState.Programmatic);
                ReportStatus("Project removed from the recent list.");
                return Task.CompletedTask;
            });
            recent.SelectionChanged += (_, _) => UpdateActions();
            remember.Click += async (_, _) => await Run(() =>
            {
                history.SetRememberProjects(remember.IsChecked == true);
                RefreshRecent();
                return Task.CompletedTask;
            });
            page.Children.Add(new StackPanel
            {
                Spacing = 8, MaxWidth = 760,
                Children = { heading, remember, empty, recent, Actions(open, archive) }
            });
            RefreshRecent();
            UpdateActions();

            void RefreshRecent()
            {
                var items = history.ReadRecent();
                recent.ItemsSource = items;
                recent.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                empty.Visibility = items.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
                empty.Text = remember.IsChecked == true ? "No recent projects." : "Recent projects are turned off.";
            }

            void UpdateActions() => open.IsEnabled = archive.IsEnabled = recent.SelectedItem is RecentProject;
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
        var page = Show("details", creating ? "New project" : editing ? "Edit project details" : "Project details",
            creating || !editing ? [new("Projects", ShowProjects)] : ProjectBreadcrumbs(),
            !creating && !editing ? details.Name : null);
        if (!editing)
        {
            if (!readOnly) page.Children.Add(Action("Edit project details", () =>
            {
                ShowDetails(details, true);
                return Task.CompletedTask;
            }, true));
            foreach (var (key, value) in new[] {
                ("Project name", details.Name), ("Project number", details.Number), ("Location", details.Location),
                ("Site address", details.Profile.SiteAddress), ("Scope and exclusions", details.Profile.Scope),
                ("Client", details.Client), ("Contractor", details.Profile.Contractor),
                ("Client address", details.Profile.ClientAddress), ("Client contact", details.Profile.ClientContact),
                ("Client email", details.Profile.ClientDirectoryDetails?.Email ?? ""),
                ("Client phone", details.Profile.ClientDirectoryDetails?.Phone ?? ""),
                ("Client directory reference", details.Profile.ClientDirectoryDetails?.Reference ?? ""),
                ("Client registration", details.Profile.ClientDirectoryDetails?.Registration ?? ""),
                ("Client requisition reference", details.Profile.ClientReference),
                ("Contractor address", details.Profile.ContractorDirectoryDetails?.Address ?? ""),
                ("Contractor contact", details.Profile.ContractorDirectoryDetails?.Contact ?? ""),
                ("Contractor email", details.Profile.ContractorDirectoryDetails?.Email ?? ""),
                ("Contractor phone", details.Profile.ContractorDirectoryDetails?.Phone ?? ""),
                ("Contractor directory reference", details.Profile.ContractorDirectoryDetails?.Reference ?? ""),
                ("Contractor registration", details.Profile.ContractorDirectoryDetails?.Registration ?? ""),
                ("Prepared by", details.Profile.Engineer), ("Checked by", details.Profile.CheckedBy),
                ("Designation and discipline", details.Profile.Designation), ("Registration or credentials", details.Profile.Registration),
                ("Sanction reference", details.Profile.SanctionReference), ("Rate basis", details.Profile.RateBasis) })
            {
                var fieldLabel = Label(key);
                fieldLabel.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
                page.Children.Add(new StackPanel { Spacing = 4, Children = { fieldLabel, Label(string.IsNullOrWhiteSpace(value) ? "—" : value) } });
            }
            return;
        }

        var profile = office.Read();
        var name = AddText(page, "Project name (required)", details.Name);
        AutomationProperties.SetIsRequiredForForm(name, true);
        var number = AddText(page, "Project number", details.Number);
        var location = AddText(page, "Location", details.Location);
        var site = AddText(page, "Site address", details.Profile.SiteAddress);
        var scope = AddText(page, "Scope and exclusions", details.Profile.Scope);
        var client = AddChoice(page, "Client", details.Client, profile.Clients.Select(item => item.Name));
        var clientDetails = details.Profile.ClientDirectoryDetails;
        var clientSummary = Label(FormatPartyDetails(clientDetails, includeAddressAndContact: creating));
        page.Children.Add(clientSummary);
        var address = creating ? null : AddText(page, "Client address", details.Profile.ClientAddress);
        var contact = creating ? null : AddText(page, "Client contact", details.Profile.ClientContact);
        client.SelectionChanged += (_, _) =>
        {
            clientDetails = FindPartyDetails(profile.Clients, client.SelectedItem as string);
            clientSummary.Text = FormatPartyDetails(clientDetails, includeAddressAndContact: creating);
            if (address is not null) address.Text = clientDetails?.Address ?? "";
            if (contact is not null) contact.Text = clientDetails?.Contact ?? "";
        };
        var reference = AddText(page, "Client requisition reference", details.Profile.ClientReference);
        var contractor = AddChoice(page, "Contractor", details.Profile.Contractor, profile.Contractors.Select(item => item.Name));
        var contractorDetails = details.Profile.ContractorDirectoryDetails;
        var contractorSummary = Label(FormatPartyDetails(contractorDetails));
        page.Children.Add(contractorSummary);
        contractor.SelectionChanged += (_, _) =>
        {
            contractorDetails = FindPartyDetails(profile.Contractors, contractor.SelectedItem as string);
            contractorSummary.Text = FormatPartyDetails(contractorDetails);
        };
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
                ClientAddress = address?.Text ?? clientDetails?.Address ?? "",
                ClientContact = contact?.Text ?? clientDetails?.Contact ?? "", ClientReference = reference.Text,
                ClientDirectoryDetails = clientDetails is null ? null : clientDetails with
                    { Address = address?.Text ?? clientDetails.Address, Contact = contact?.Text ?? clientDetails.Contact },
                ContractorDirectoryDetails = contractorDetails,
                Designation = designation.Text, Registration = registration.Text,
                SanctionReference = sanction.Text, RateBasis = basis.Text
            }
        };
        hasPendingEdit = () => Read() != details;
        SaveEditor = async () =>
        {
            if (!CheckRequiredName(name, "Enter a project name.")) return;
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
        page.Children.Add(Actions(Action("Save project", SaveEditor, true), Action("Cancel", () =>
        {
            if (project is null) ShowProjects();
            else ShowDetails(project.Details, false);
            return Task.CompletedTask;
        })));
        FocusWhenLoaded(name);
    }

    private static ProjectPartyDetails? FindPartyDetails(IEnumerable<OfficeContact> entries, string? name)
    {
        var entry = entries.FirstOrDefault(item => item.Name == name);
        return entry is null ? null : new ProjectPartyDetails(entry.Address ?? "", entry.Contact ?? "",
            entry.Email ?? "", entry.Phone ?? "", entry.Reference ?? "", entry.Registration ?? "");
    }

    private static string FormatPartyDetails(ProjectPartyDetails? details, bool includeAddressAndContact = true)
    {
        if (details is null) return "No directory details selected.";
        var fields = new[] { ("Address", includeAddressAndContact ? details.Address : ""),
            ("Contact person", includeAddressAndContact ? details.Contact : ""), ("Email", details.Email),
            ("Phone", details.Phone), ("Directory reference", details.Reference), ("Registration", details.Registration) };
        var populated = fields.Where(field => !string.IsNullOrWhiteSpace(field.Item2))
            .Select(field => $"{field.Item1}  {field.Item2}").ToArray();
        return populated.Length == 0 ? "No further details in the directory." : string.Join(Environment.NewLine, populated);
    }

    private static TextBox AddText(StackPanel page, string title, string value)
    {
        var box = new TextBox { Header = title, Text = value ?? "", MaxWidth = 680, HorizontalAlignment = HorizontalAlignment.Stretch };
        page.Children.Add(box);
        return box;
    }

    private bool CheckRequiredName(TextBox field, string message)
    {
        if (!string.IsNullOrWhiteSpace(field.Text)) return true;
        if (field.Description is null)
        {
            field.Description = Label(message);
            AutomationProperties.SetHelpText(field, message);
            field.TextChanged += ClearError;
        }
        field.Focus(FocusState.Programmatic);
        ReportStatus(message);
        return false;

        void ClearError(object sender, TextChangedEventArgs args)
        {
            if (string.IsNullOrWhiteSpace(field.Text)) return;
            field.TextChanged -= ClearError;
            field.Description = null;
            field.ClearValue(AutomationProperties.HelpTextProperty);
        }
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
    private async void ShowProjectWorkspace(object sender, RoutedEventArgs args)
    {
        if (sender is MenuFlyoutItem { Tag: string section }) await NavigateToSection(section);
    }
    private async void NewProject(object sender, RoutedEventArgs args) => await Run(CreateProject);
    private async void OpenProject(object sender, RoutedEventArgs args) => await Run(() => ChooseProject(false));
    private async void OpenReadOnly(object sender, RoutedEventArgs args) => await Run(() => ChooseProject(true));

    private void UpdateProjectCommands()
    {
        var hasWorkbook = project is not null && projectPath is not null;
        ProjectDetailsCommand.IsEnabled = ProjectEstimatesCommand.IsEnabled = ProjectAgreementCommand.IsEnabled = hasWorkbook;
        SaveProjectCommand.IsEnabled = SaveEditor is not null;
        BackupProjectCommand.IsEnabled = ExportProjectCommand.IsEnabled = ExportResourcesCommand.IsEnabled = hasWorkbook;
        DuplicateProjectCommand.IsEnabled = ImportResourcesCommand.IsEnabled = hasWorkbook && !readOnly;
        CloseProjectCommand.IsEnabled = hasWorkbook || SaveEditor is not null;
    }

    private async void SaveProject(object sender, RoutedEventArgs args)
    {
        if (SaveEditor is { } save) await Run(save);
    }

    private static void InvokeShortcut(KeyboardAcceleratorInvokedEventArgs args, MenuFlyoutItem command, RoutedEventHandler handler)
    {
        if (!command.IsEnabled) return;
        args.Handled = true;
        handler(command, new RoutedEventArgs());
    }

    private void NewProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, NewProjectCommand, NewProject);
    private void OpenProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, OpenProjectCommand, OpenProject);
    private void SaveProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, SaveProjectCommand, SaveProject);
    private void DuplicateProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, DuplicateProjectCommand, DuplicateProject);
    private void CloseProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, CloseProjectCommand, CloseProject);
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
