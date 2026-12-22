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
    private readonly EntityNumbering numbering;
    private readonly RateCard rates;
    private readonly ProjectRecovery recovery;
    private readonly HashSet<string> recoveryCaptured = new(StringComparer.OrdinalIgnoreCase);
    private Project? project;
    private string? projectPath;
    private bool readOnly;
    private bool busy;
    private Func<bool>? hasPendingEdit;
    private Func<Task>? SaveEditor { get; set; }
    private bool HasWorkbook => project is not null && projectPath is not null;
    private string activeSection = "projects";
    private BreadcrumbStep[] breadcrumbParents = [];

    private sealed record BreadcrumbStep(string Label, Action Navigate);

    public ProjectWindow()
    {
        InitializeComponent();
        BuildMenus();
        if (IsBuilder)
        {
            ShellTitleBar.Title = BrandLabel.Text = ProductName;
            AutomationProperties.SetName(BrandLabel, ProductName);
        }
        Activated += CheckCadPush;
        Title = IsBuilder ? ProductName : "ESTI · WinUI 3 preview";
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            _ = DwmSetWindowAttribute(WinRT.Interop.WindowNative.GetWindowHandle(this), WindowCornerPreference,
                DoNotRoundWindow, sizeof(int));
        if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported())
        {
            ShellTitleBar.Visibility = Visibility.Visible;
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(ShellTitleBar);
        }
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1140, 760));
        var folder = AppContext.BaseDirectory;
        var data = DataFolder();
        history = new SqliteProjectHistory(Path.Combine(data, "preferences.sqlite"));
        office = new OfficeDirectory(Path.Combine(data, "office.json"));
        contractorRates = new ContractorRateStore(Path.Combine(data, "contractor-rates.json"));
        numbering = new EntityNumbering(Path.Combine(data, "numbering.sqlite"));
        rates = new RateCard(Path.Combine(folder, "Esti_SOR_CSV"), Path.Combine(data, "RateCards"));
        localCatalogue = new SqliteResourceLibrary(Path.Combine(data, "local-catalogue.sqlite"));
        recovery = new ProjectRecovery(workbook, Path.Combine(data, "Recovery"));
        AppWindow.Closing += GuardClose;
        Closed += (_, _) => sorReference?.Close();
        Status.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => AnnounceStatus());
        if (IsBuilder) ShowBidRegister();
        else ShowProjects();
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

    /// <summary>App data: the portable Data folder beside ESTI when ESTI.portable exists, otherwise %LOCALAPPDATA%\ESTI.</summary>
    internal static string DataFolder()
    {
        var folder = AppContext.BaseDirectory;
        return File.Exists(Path.Combine(folder, "ESTI.portable"))
            ? Path.Combine(folder, "Data")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductName);
    }

    /// <summary>Logs the time from starting a page to its first rendered frame, which includes build and layout.</summary>
    private static void TimeFirstFrame(string section)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Rendered(object? sender, object args)
        {
            Microsoft.UI.Xaml.Media.CompositionTarget.Rendered -= Rendered;
            App.Log.Timing($"page {section}", clock.Elapsed);
        }
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendered += Rendered;
    }

    /// <summary>Shows an unexpected failure without closing ESTI; the details are in the diagnostic log.</summary>
    internal void ReportFailure(Exception error)
    {
        busy = false;
        ReportStatus($"Something went wrong: {error.Message} Your saved work is unaffected. Details are in the diagnostic log.");
    }

    private async Task<bool> CanLeave()
    {
        if (hasPendingEdit?.Invoke() != true) return true;
        var dialog = new ContentDialog
        {
            XamlRoot = ShellRoot.XamlRoot, Title = "Discard unsaved changes?",
            PrimaryButtonText = "Discard", CloseButtonText = "Keep editing", DefaultButton = ContentDialogButton.Close
        };
        return await ShowDialogAsync(dialog) == ContentDialogResult.Primary;
    }

    private async Task Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        try { await action(); }
        catch (Exception error) when (error is IOException or InvalidDataException or DbException or JsonException
            or UnauthorizedAccessException or ArgumentException or InvalidOperationException
            or Microsoft.VisualBasic.FileIO.MalformedLineException or FormatException or ArithmeticException)
        {
            // Expected, user-correctable failures: show the message. They are logged for support without data.
            App.Log.Info("operation", $"{error.GetType().Name}: {error.Message}");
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

    private static TextBlock Label(string text) => new() { Text = text,
        Style = (Style)CarbonDesktop.Resources["WorkspaceBody"] };

    private static TextBlock SectionHeading(string text)
    {
        var heading = new TextBlock { Text = text, Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["WorkspaceSectionHeading"] };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
        return heading;
    }

    private Button Action(string text, Func<Task> action, bool primary = false)
    {
        var button = CreateCommandButton(text, primary);
        button.Click += async (_, _) => await Run(action);
        return button;
    }

    private static Panel Actions(params Button[] buttons)
    {
        var bar = new ActionRow();
        foreach (var button in CarbonButtons.Ordered(buttons, primaryLast: false)) bar.Children.Add(button);
        return bar;
    }

    private StackPanel Show(string section, string heading, BreadcrumbStep[]? parents = null, string? breadcrumbLabel = null,
        bool showProjectTabs = true, Estimate? estimateTabContext = null)
    {
        activeSection = section;
        tabEstimate = estimateTabContext;
        TimeFirstFrame(section);
        // A new page starts with a clear status, so messages from the previous page do not linger.
        // Callers report their outcome after showing the page, so this only clears leftovers.
        Status.Text = "";
        lastExportPath = null;
        OpenExportButton.Visibility = Visibility.Collapsed;
        breadcrumbParents = parents ?? [];
        WorkspaceBreadcrumbs.ItemsSource = breadcrumbParents.Select(step => step.Label).Append(breadcrumbLabel ?? heading).ToArray();
        WorkspaceBreadcrumbs.Visibility = breadcrumbParents.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        hasPendingEdit = null;
        SaveEditor = null;
        FormCommands.Content = null;
        FormCommandBand.Visibility = Visibility.Collapsed;
        Workspace.Content = WorkspacePage(heading, out var page);
        // Runs after the page has finished adding its content.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.High, () => LayoutPage(page));
        ProjectIdentity.Visibility = project is null ? Visibility.Collapsed : Visibility.Visible;
        ProjectTitle.Text = project?.Details.Name ?? "";
        ProjectNumber.Text = string.Join(" · ", new[] { IsBuilder ? project?.Details.Profile.BuilderCode : null, project?.Details.Number }
            .Where(code => !string.IsNullOrEmpty(code)));
        ProjectNumber.Visibility = ProjectNumber.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        SyncProjectTabs(showProjectTabs);
        SetSidebarSelection(section);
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

    private Task NavigateToSection(string section)
    {
        if (busy || section == activeSection) return Task.CompletedTask;
        if (section.StartsWith("rates:", StringComparison.Ordinal))
        {
            var category = section["rates:".Length..];
            if (activeSection == "rates" && category == rateCategory) return Task.CompletedTask;
            return Run(async () =>
            {
                if (activeSection == "rates" || await CanLeave()) await ChooseRateCategory(category);
                else SetSidebarSelection(activeSection);
            });
        }
        return Run(async () =>
        {
            if (!await CanLeave())
            {
                SetSidebarSelection(activeSection);
                SyncProjectTabs();
                return;
            }
            if (section == "dashboard" && HasWorkbook) ShowDashboard();
            else if (section == "details" && project is not null) ShowDetails(project.Details, false);
            else if (section == "project-zoning") ShowProjectZoning();
            else if (section == "estimates" && project is not null) ShowEstimates();
            else if (section == "specifications" && project is not null) ShowSpecifications();
            else if (section == "levels" && project is not null) ShowBuildingSetup();
            else if (section == "elements" && project is not null) ShowElements();
            else if (section == "level-specifications" && project is not null)
                ShowSpecificationOverrides(ReadElementCatalogue(project.Details.Profile.ElementSetup));
            else if (section == "measured-elements" && project is not null) ShowMeasuredElements();
            else if (section == "room-finishes" && project is not null) ShowRoomFinishes();
            else if (section == "materials") ShowBrandedCatalogue(work: false);
            else if (section == "branded-works") ShowBrandedCatalogue(work: true);
            else if (section == "library") ShowResourceLibrary();
            else if (section == "is-standards") ShowIsStandards();
            else if (section == "agreement" && project is not null) ShowAgreement();
            else if (section == "billing" && project is not null) ShowBilling();
            else if (section == "tenders" && project is not null) ShowTenders();
            else if (section is "Company settings" or "Clients" or "Contractors") ShowOffice(section);
            else if (section == "rates") ShowRateCard();
            else if (section == "settings") ShowAppearance();
            else if (section == "bid-register") ShowBidRegister();
            else if (section == "my-rates") ShowMyRates();
            else if (section == "transmittals" && project is not null) ShowTransmittals();
            else if (section == "zoning")
            {
                Show("zoning", "Zoning", showProjectTabs: false);
                Workspace.Content = ZoningPage.CreateContent(AppWindow.Id);
            }
            else if (section == "support") ShowSupport();
            else ShowProjects();
        });
    }

    private void FocusWorkspace(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (dialogOpen) return;
        var focusScope = FormCommandBand.Visibility == Visibility.Visible ? FormCommands : Workspace;
        if (FocusManager.FindFirstFocusableElement(focusScope) is Control first)
            args.Handled = first.Focus(FocusState.Keyboard);
    }

    private async Task<string?> PickOpen(params string[] extensions)
    {
        var picker = new FileOpenPicker(AppWindow.Id);
        foreach (var extension in extensions) picker.FileTypeFilter.Add(extension);
        return (await picker.PickSingleFileAsync())?.Path;
    }

    /// <summary>A suggested name Windows accepts: project codes and party names may hold any character.</summary>
    private static string FileName(string name) => new string(name.Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '-' : c)
        .Take(120).ToArray()).Trim().TrimEnd('.');

    private async Task<string?> PickSave(string extension, string label, string suggested)
    {
        var picker = new FileSavePicker(AppWindow.Id) { SuggestedFileName = FileName(suggested), DefaultFileExtension = extension };
        picker.FileTypeChoices.Add(label, new List<string> { extension });
        return (await picker.PickSaveFileAsync())?.Path;
    }

    private void ShowProjects()
    {
        var page = Show("projects", "Projects");
        page.Children.Add(Actions(Action("New project", CreateProject, true), Action("Open project…", () => ChooseProject(false)),
            Command("Open as read-only…", OpenReadOnly)));
        var resources = WorkspaceSection("Help and recovery");
        resources.Children.Add(Action("Quick start", () =>
        {
            ShowSupport("Quick start");
            return Task.CompletedTask;
        }));
        if (HasWorkbook)
        {
            var current = Action($"Go to {project!.Details.Name}", () =>
            {
                ShowDetails(project.Details, false);
                return Task.CompletedTask;
            });
            page.Children.Add(Actions(current, Command("Close project", CloseProject)));
        }
        var historySection = WorkspaceSection("Recent projects");
        try
        {
            var remember = new CheckBox { Content = "Remember recent projects", IsChecked = history.RememberProjects };
            var recent = new ListView { DisplayMemberPath = "Name", MaxHeight = 260 };
            // A builder files projects by their own code, so the codes are read from each workbook that is still in place.
            var codes = new Dictionary<string, (string Own, string Shared)>(StringComparer.OrdinalIgnoreCase);
            if (IsBuilder) AsTable(recent, Column<RecentProject>("Our code", 1, item => codes.GetValueOrDefault(item.Path).Own ?? ""),
                Column<RecentProject>("Project code", 1, item => codes.GetValueOrDefault(item.Path).Shared ?? ""),
                Column<RecentProject>("Project", 3, item => item.Name));
            else AsTable(recent, Column<RecentProject>("Project", 1, item => item.Name));
            var empty = EmptyState("folder", "");
            AutomationProperties.SetName(recent, "Recent projects");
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
            historySection.Children.Add(remember);
            historySection.Children.Add(empty);
            historySection.Children.Add(recent);
            historySection.Children.Add(Actions(open, archive));
            RefreshRecent();
            UpdateActions();

            void RefreshRecent()
            {
                var items = history.ReadRecent();
                if (IsBuilder)
                {
                    foreach (var item in items)
                        if (ReadCodes(item.Path) is { } found) codes[item.Path] = found;
                    items = items.OrderBy(item => codes.GetValueOrDefault(item.Path).Own is not { Length: > 0 })
                        .ThenBy(item => codes.GetValueOrDefault(item.Path).Own, StringComparer.OrdinalIgnoreCase).ToArray();
                }
                recent.ItemsSource = items;
                recent.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                empty.Visibility = items.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
                ((TextBlock)empty.Children[1]).Text = remember.IsChecked == true ? "No recent projects." : "Recent projects are turned off.";
            }

            void UpdateActions() => open.IsEnabled = archive.IsEnabled = recent.SelectedItem is RecentProject;
        }
        catch (Exception error) when (error is IOException or DbException or UnauthorizedAccessException)
        {
            historySection.Children.Add(Label("Recent projects are unavailable."));
        }
        resources.Children.Add(Actions(Command("Restore backup…", RestoreProject), Command("Restore project package…", RestoreProjectPackage)));
        page.Children.Add(Compose(WorkspaceComposition.MainAndAside, historySection, resources));
    }

    private async Task ChooseProject(bool inspection)
    {
        if (!await CanLeave()) return;
        var file = await PickOpen(ProjectExtension);
        if (file is not null) Open(file, inspection);
    }

    internal async void OpenFromShell(string file)
    {
        await Run(() =>
        {
            Open(file, false);
            return Task.CompletedTask;
        });
    }

    private void Open(string file, bool inspection, RecentProject? recent = null)
    {
        var snapshot = workbook.OpenReadOnly(file);
        if (recent is not null && snapshot.Project.Id != recent.ProjectId)
            throw new InvalidDataException("The selected workbook belongs to a different project.");
        var fileReadOnly = inspection || File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly);
        var checkpointFailed = false;
        if (!fileReadOnly && !recoveryCaptured.Contains(Path.GetFullPath(file)))
        {
            try
            {
                recovery.Capture(file, snapshot.Project.Id);
                recoveryCaptured.Add(Path.GetFullPath(file));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException or InvalidDataException)
            {
                App.Log.Error("recovery checkpoint", error);
                checkpointFailed = true;
            }
        }
        project = fileReadOnly ? snapshot.Project : workbook.Open(file);
        projectPath = file;
        readOnly = fileReadOnly;
        ShowDetails(project.Details, false);
        Status.Text = $"Opened{(readOnly ? " read-only" : "")} · {file}";
        if (checkpointFailed) Status.Text += " · Recovery copy failed. Use Create backup.";
        OpenLinkedDrawing();
        if (project.Details.Number.StartsWith("PRJ-", StringComparison.OrdinalIgnoreCase))
            RecordCommittedNumber(NumberedEntity.Project, project.Details.Number, project.Id);
        history.Record(new RecentProject(file, project.Id, project.Details.Name), recent?.Path);
    }

    private async Task CreateProject()
    {
        if (!await CanLeave()) return;
        var details = new ProjectDetails("", "", "", "");
        // A builder is the contractor on their own projects.
        if (IsBuilder) details = details with { Profile = details.Profile with { Contractor = office.Read().Company.Name } };
        ShowDetails(details, true, creating: true);
    }

    private void ShowDetails(ProjectDetails details, bool editing, bool creating = false)
    {
        var page = Show("details", creating ? "New project" : editing ? "Edit project details" : "Project details",
            creating || !editing ? [new("Projects", ShowProjects)] : ProjectBreadcrumbs(),
            !creating && !editing ? details.Name : null, showProjectTabs: !creating);
        if (!editing)
        {
            if (!readOnly) page.Children.Add(Action("Edit project details", () =>
            {
                ShowDetails(details, true);
                return Task.CompletedTask;
            }, true));
            var files = DetailCard("Workbook", out var filesCard);
            files.Children.Add(Command("Create backup…", BackupProject));
            if (!readOnly) files.Children.Add(Command("Save project as…", DuplicateProject));
            files.Children.Add(Command("Close project", CloseProject));
            var exchange = DetailCard("Import and export", out var exchangeCard);
            exchange.Children.Add(Command("Export project package…", ExportProjectPackage));
            exchange.Children.Add(Command("Export pinned resources…", ExportResourcePackage));
            if (!readOnly) exchange.Children.Add(Command("Import pinned resources…", ImportResourcePackage));
            var p = details.Profile;
            StackPanel Section(string heading, IEnumerable<(string Key, string Value)> rows, ProjectPartyDetails? party = null)
            {
                var body = WorkspaceSection(heading);
                if (PartyLogo(party) is { } logo) body.Children.Add(logo);
                foreach (var (key, value) in rows) body.Children.Add(SummaryRow(key, value));
                return body;
            }
            var projectCard = Section("Identity and site", [("Project name", details.Name), ("Project code", details.Number), .. BuilderCodeRow(details),
                ("Location", details.Location), ("Planning authority", AuthorityName(p.ZoningAuthority))]);
            var scopeCard = Section("Description", [("Scope and exclusions", p.Scope)]);
            var clientCard = Section("Client", [("Client", details.Client), ("Address", p.ClientAddress), ("Contact person", p.ClientContact),
                ("Requisition reference", p.ClientReference), .. PartyRows(p.ClientDirectoryDetails, withAddressAndContact: false)],
                p.ClientDirectoryDetails);
            var contractorCard = Section("Contractor", [("Contractor", p.Contractor), .. PartyRows(p.ContractorDirectoryDetails)], p.ContractorDirectoryDetails);
            var engineerCard = Section("Prepared by", [("Assigned engineer", p.Engineer)]);
            var checkerCard = Section("Checked by", [("Assigned engineer", p.CheckedBy)]);
            page.Children.Add(WorkspaceTabs("Project detail sections",
                ("Overview", Compose(WorkspaceComposition.MainAndAside, projectCard, scopeCard)), ("Client and contractor", SectionLayout(clientCard, contractorCard)),
                ("Property and survey", SectionLayout(ShowProperty(p.Property, p.SiteAddress))), ("Office and engineers", SectionLayout(engineerCard, checkerCard)), ("Files and backups", SectionLayout(filesCard, exchangeCard))));
            return;
        }

        var profile = office.Read();
        var contractors = IsBuilder && profile.Company.Name.Length > 0 ? [.. profile.Contractors, profile.Company] : profile.Contractors;
        var identity = WorkspaceSection("Identity and site");
        var description = WorkspaceSection("Description");
        var clientFields = WorkspaceSection("Client");
        var contractorFields = WorkspaceSection("Contractor");
        var preparerFields = WorkspaceSection("Preparation");
        var checkerFields = WorkspaceSection("Review");
        var property = EditProperty(details.Profile.Property);
        var sections = WorkspaceTabs("Project detail sections",
            ("Overview", Compose(WorkspaceComposition.MainAndAside, identity, description)), ("Client and contractor", SectionLayout(clientFields, contractorFields)),
            ("Property and survey", SectionLayout(property.Sections)), ("Office and engineers", SectionLayout(preparerFields, checkerFields)));
        var name = AddText(identity, "Project name (required)", details.Name);
        AutomationProperties.SetIsRequiredForForm(name, true);
        var number = AddText(identity, "Project code", details.Number);
        var builderCode = IsBuilder ? AddText(identity, "Our code", details.Profile.BuilderCode) : null;
        number.IsReadOnly = creating || details.Number.StartsWith("PRJ-", StringComparison.OrdinalIgnoreCase);
        if (creating) number.PlaceholderText = "Assigned when saved";
        var location = AddText(identity, "Location", details.Location);
        var authorities = Enum.GetValues<PlanningAuthority>();
        var authorityNames = authorities.Select(AuthorityName).ToArray();
        var authority = AddChoice(identity, "Planning authority",
            creating ? "" : AuthorityName(details.Profile.ZoningAuthority), authorityNames);
        AutomationProperties.SetName(authority, "Planning authority");
        AutomationProperties.SetIsRequiredForForm(authority, true);
        authority.PlaceholderText = "Select an authority";
        var site = AddText(property.Sections[0], "Site address", details.Profile.SiteAddress);
        var scope = AddText(description, "Scope and exclusions", details.Profile.Scope);
        scope.AcceptsReturn = true;
        scope.TextWrapping = TextWrapping.Wrap;
        scope.MinHeight = 120;
        var client = AddChoice(clientFields, "Client", details.Client, profile.Clients.Select(item => item.Name));
        var clientDetails = details.Profile.ClientDirectoryDetails;
        var clientSummary = Label(FormatPartyDetails(clientDetails, includeAddressAndContact: creating));
        clientFields.Children.Add(clientSummary);
        var address = creating ? null : AddText(clientFields, "Client address", details.Profile.ClientAddress);
        var contact = creating ? null : AddText(clientFields, "Client contact", details.Profile.ClientContact);
        client.SelectionChanged += (_, _) =>
        {
            clientDetails = FindPartyDetails(profile.Clients, client.SelectedItem as string);
            clientSummary.Text = FormatPartyDetails(clientDetails, includeAddressAndContact: creating);
            if (address is not null) address.Text = clientDetails?.Address ?? "";
            if (contact is not null) contact.Text = clientDetails?.Contact ?? "";
        };
        var reference = AddText(clientFields, "Client requisition reference", details.Profile.ClientReference);
        var contractor = AddChoice(contractorFields, "Contractor", details.Profile.Contractor, contractors.Select(item => item.Name));
        var contractorDetails = details.Profile.ContractorDirectoryDetails;
        var contractorSummary = Label(FormatPartyDetails(contractorDetails));
        contractorFields.Children.Add(contractorSummary);
        contractor.SelectionChanged += (_, _) =>
        {
            contractorDetails = FindPartyDetails(contractors, contractor.SelectedItem as string);
            contractorSummary.Text = FormatPartyDetails(contractorDetails);
        };
        // Engineers come from Company settings. Their designation, discipline, registration and credentials are copied in.
        var engineer = AddChoice(preparerFields, "Prepared by", details.Profile.Engineer, profile.Engineers);
        var checker = AddChoice(checkerFields, "Checked by", details.Profile.CheckedBy, profile.Engineers);
        if (profile.Engineers.Length == 0) preparerFields.Children.Add(Label("Add engineers in Company settings to choose them here."));
        ProjectPerson? Person(ComboBox box, string previousName, ProjectPerson? previous)
        {
            var chosen = (string?)box.SelectedItem ?? "";
            return profile.FindEngineer(chosen)?.Snapshot() ?? (chosen == previousName ? previous : null);
        }
        ProjectPerson? PreparedBy() => Person(engineer, details.Profile.Engineer, details.Profile.PreparedByDetails);
        ProjectPerson? CheckedBy() => Person(checker, details.Profile.CheckedBy, details.Profile.CheckedByDetails);
        int AuthorityIndex() => Array.IndexOf(authorityNames, authority.SelectedItem as string);

        ProjectDetails Read()
        {
            var preparer = (string?)engineer.SelectedItem ?? "";
            var prepared = PreparedBy();
            var unchanged = preparer == details.Profile.Engineer;
            return details with
            {
                Name = name.Text, Number = number.Text, Location = location.Text, Client = (string?)client.SelectedItem ?? "",
                Profile = details.Profile with
                {
                    Contractor = (string?)contractor.SelectedItem ?? "", SiteAddress = site.Text, Scope = scope.Text,
                    BuilderCode = builderCode?.Text ?? details.Profile.BuilderCode,
                    ZoningAuthority = AuthorityIndex() is var authorityIndex && authorityIndex >= 0
                        ? authorities[authorityIndex] : details.Profile.ZoningAuthority,
                    Engineer = preparer, CheckedBy = (string?)checker.SelectedItem ?? "",
                    ClientAddress = address?.Text ?? clientDetails?.Address ?? "",
                    ClientContact = contact?.Text ?? clientDetails?.Contact ?? "", ClientReference = reference.Text,
                    ClientDirectoryDetails = clientDetails is null ? null : clientDetails with
                        { Address = address?.Text ?? clientDetails.Address, Contact = contact?.Text ?? clientDetails.Contact },
                    ContractorDirectoryDetails = contractorDetails,
                    PreparedByDetails = prepared, CheckedByDetails = CheckedBy(),
                    // Kept as single lines for reports and the WPF app. Older projects keep their typed values
                    // until a preparer with a company profile is chosen.
                    Designation = prepared?.Role() ?? (unchanged ? details.Profile.Designation : ""),
                    Registration = prepared?.Qualification() ?? (unchanged ? details.Profile.Registration : "")
                }
            };
        }
        hasPendingEdit = () => property.Changed() || Read() != details;
        SaveEditor = async () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) && sections.SelectedIndex != 0)
            {
                sections.SelectedIndex = 0;
                FocusWhenLoaded(name);
            }
            if (!CheckRequiredName(name, "Enter a project name.")) return;
            if (AuthorityIndex() < 0)
            {
                sections.SelectedIndex = 0;
                ReportStatus("Select a planning authority.");
                FocusWhenLoaded(authority);
                return;
            }
            var input = Read();
            input = (input with { Profile = input.Profile with { Property = property.Read() } }).Validated();
            if (profile.Company.Name.Length > 0)
                input = input with { Profile = input.Profile with { Company = profile.Company.Name, CompanyAddress = profile.Company.Address ?? "",
                    CompanyDirectoryDetails = office.Snapshot(profile.Company) } };
            if (creating)
            {
                var file = await PickSave(ProjectExtension, "ESTI workbook", input.Name);
                if (file is null) return;
                var allocated = numbering.Reserve(NumberedEntity.Project, DateOnly.FromDateTime(DateTime.Now));
                project = workbook.Create(file, input with { Number = allocated });
                projectPath = file;
                readOnly = false;
                RecordCommittedNumber(NumberedEntity.Project, allocated, project.Id);
            }
            else if (project is not null && projectPath is not null)
                project = workbook.Save(projectPath, project with { Details = input });
            if (project is null || projectPath is null) return;
            ShowDetails(project.Details, false);
            Status.Text = $"Saved · {projectPath}";
            history.Record(new RecentProject(projectPath, project.Id, project.Details.Name));
        };
        SetFormActions(Action("Cancel", () =>
        {
            if (project is null) ShowProjects();
            else ShowDetails(project.Details, false);
            return Task.CompletedTask;
        }), Action("Save project", SaveEditor, true));
        page.Children.Add(sections);
        FocusWhenLoaded(name);
    }

    private void RecordCommittedNumber(NumberedEntity entity, string number, string entityId)
    {
        try { numbering.RecordCommitted(entity, number, entityId); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException)
        {
            App.Log.Info("numbering", $"The allocated number was saved with the record, but its audit link could not be written: {error.GetType().Name}.");
        }
    }

    private void SetFormActions(params Button[] buttons)
    {
        var row = new ActionRow();
        foreach (var button in CarbonButtons.Ordered(buttons, primaryLast: true)) row.Children.Add(button);
        row.HorizontalAlignment = HorizontalAlignment.Right;
        FormCommands.Content = row;
        FormCommandBand.Visibility = Visibility.Visible;
    }

    private ProjectPartyDetails? FindPartyDetails(IEnumerable<OfficeContact> entries, string? name)
    {
        var entry = entries.FirstOrDefault(item => item.Name == name);
        return entry is null ? null : office.Snapshot(entry);
    }

    // Snapshot fields in display order. Empty optional fields are skipped so older projects stay compact.
    private static IEnumerable<(string Key, string Value)> PartyRows(ProjectPartyDetails? details, bool withAddressAndContact = true)
    {
        if (details is null) return [];
        (string, string)[] rows =
        [
            ("Legal name", details.LegalName), ("Branch or office", details.Branch),
            ("Address", withAddressAndContact ? details.Address : ""), ("Contact person", withAddressAndContact ? details.Contact : ""),
            ("Designation", details.Designation), ("Email", details.Email), ("Phone", details.Phone), ("Website", details.Website),
            ("GSTIN", details.Gstin), ("PAN", details.Pan), ("Directory reference", details.Reference),
            ("Registration number", details.Registration), ("Registration class or category", details.RegistrationClass),
            ("Registered with", details.RegisteredWith), ("Registration valid until", FormatDate(details.RegistrationValidUntil))
        ];
        return rows.Where(row => !string.IsNullOrWhiteSpace(row.Item2));
    }

    private static string FormatPartyDetails(ProjectPartyDetails? details, bool includeAddressAndContact = true)
    {
        if (details is null) return "No directory details selected.";
        var populated = PartyRows(details, includeAddressAndContact).Select(row => $"{row.Key}  {row.Value}").ToArray();
        return populated.Length == 0 ? "No further details in the directory." : string.Join(Environment.NewLine, populated);
    }

    private static Image? PartyLogo(ProjectPartyDetails? details)
    {
        if (details is null || details.LogoData.Length == 0) return null;
        try
        {
            var bitmap = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
            using var stream = new MemoryStream(Convert.FromBase64String(details.LogoData));
            bitmap.SetSource(stream.AsRandomAccessStream());
            var image = new Image { Source = bitmap, MaxHeight = 96, MaxWidth = 240, HorizontalAlignment = HorizontalAlignment.Left,
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform };
            AutomationProperties.SetName(image, "Logo");
            return image;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    // Keeps a form field left-aligned and stretched up to the readable form width.
    private static Grid FormColumn(FrameworkElement field)
    {
        var column = new Grid { ColumnDefinitions =
        {
            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = Math.Min(FieldWidth.Readable, FieldWidth.For(field)) },
            new ColumnDefinition { Width = new GridLength(0, GridUnitType.Auto) }
        } };
        column.Children.Add(field);
        return column;
    }

    private static TextBox AddText(Panel page, string title, string value)
    {
        var box = new TextBox { Header = title, Text = value ?? "", FontFamily = CarbonDesktop.Font,
            FontSize = CarbonDesktop.BodySize };
        page.Children.Add(page is WorkspaceGrid ? box : FormColumn(box));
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

    private static ComboBox AddChoice(Panel page, string title, string value, IEnumerable<string> options)
    {
        var box = new ComboBox { Header = title, ItemsSource = options.Append(value).Prepend("").Distinct().ToArray(),
            HorizontalAlignment = HorizontalAlignment.Stretch };
        box.SelectedItem = value;
        page.Children.Add(page is WorkspaceGrid ? box : FormColumn(box));
        return box;
    }

    private async void NewProject(object sender, RoutedEventArgs args) => await Run(CreateProject);
    private async void OpenProject(object sender, RoutedEventArgs args) => await Run(() => ChooseProject(false));
    private async void OpenReadOnly(object sender, RoutedEventArgs args) => await Run(() => ChooseProject(true));

    private Button Command(string text, RoutedEventHandler handler)
    {
        var button = CreateCommandButton(text);
        button.Click += handler;
        return button;
    }

    private Button CreateCommandButton(string text, bool primary = false)
    {
        var button = new Button();
        var iconOnly = !primary && CarbonActionIcons.SetIconOnly(button, text);
        if (!iconOnly) CarbonActionIcons.SetLabel(button, text);
        carbonDesktop.StyleButton(button);
        var kind = CarbonButtons.KindOf(text, primary);
        if (iconOnly)
        {
            CarbonButtons.Ghost(button, kind == CarbonButtons.Kind.Danger);
            button.Padding = new Thickness(WorkspaceSpacing.Related);
        }
        else CarbonButtons.Apply(button, kind);
        if (kind == CarbonButtons.Kind.Secondary) button.Tag = "exit";
        return button;
    }

    private async void SaveProject(object sender, RoutedEventArgs args)
    {
        if (SaveEditor is { } save) await Run(save);
    }

    private void InvokeShortcut(KeyboardAcceleratorInvokedEventArgs args, bool enabled, RoutedEventHandler handler)
    {
        if (dialogOpen || !enabled) return;
        args.Handled = true;
        handler(this, new RoutedEventArgs());
    }

    private void NewProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, true, NewProject);
    private void OpenProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, true, OpenProject);
    private void SaveProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, SaveEditor is not null, SaveProject);
    private void DuplicateProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, HasWorkbook && !readOnly, DuplicateProject);
    private void CloseProjectShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) =>
        InvokeShortcut(args, HasWorkbook || SaveEditor is not null, CloseProject);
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
        await Working("Exporting the package…", () => PortableProject.Export(workbook, saved, output));
        Status.Text = $"Exported · {output}";
    });

    private async void RestoreProjectPackage(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (!await CanLeave()) return;
        var package = await PickOpen(".estipkg");
        if (package is null) return;
        var output = await PickSave(ProjectExtension, "ESTI workbook", "Imported project");
        if (output is null) return;
        await Working("Restoring the package…", () => PortableProject.Restore(workbook, package, output));
        Open(output, false);
    });

    private async void ExportResourcePackage(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (projectPath is not { } saved) return;
        var output = await PickSave(".estires", "ESTI resource package", "Project resources");
        if (output is null) return;
        await Working("Exporting resources…", () => DefinitionExchange.ExportResources(output, workbook.OpenReadOnly(saved).Resources));
        Status.Text = $"Exported · {output}";
    });

    private async void ImportResourcePackage(object sender, RoutedEventArgs args) => await Run(async () =>
    {
        if (readOnly || projectPath is not { } saved || project is not { } owner) return;
        var file = await PickOpen(".estires");
        if (file is null) return;
        var definitions = await Working("Reading resources…", () => DefinitionExchange.ImportResources(file));
        workbook.PinResources(saved, owner.Id, definitions);
        Status.Text = $"Imported {definitions.Count:N0} resource versions.";
    });

}
