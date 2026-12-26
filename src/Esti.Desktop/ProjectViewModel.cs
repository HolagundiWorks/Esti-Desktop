using System.Collections.ObjectModel;
using System.Data.Common;
using System.IO;
using System.Text.Json;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Esti.Application;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace Esti.Desktop;

public sealed partial class ProjectViewModel : ObservableObject
{
    private readonly IProjectWorkbook workbooks;
    private readonly IProjectHistory history;
    private readonly IResourceLibrary library;
    private readonly ILogger<ProjectViewModel> logger;

    public ProjectViewModel(IProjectWorkbook workbooks, IProjectHistory history, IResourceLibrary library,
        ILogger<ProjectViewModel> logger, OfficeDirectory? office = null)
    {
        this.workbooks = workbooks;
        this.history = history;
        this.library = library;
        this.logger = logger;
        Office = office ?? new();
        UpdateHistory(() => RememberProjects = history.RememberProjects);
    }

    internal OfficeDirectory Office { get; }
    internal IReadOnlyList<AgreementSchedule> ReadAgreements() =>
        project is null || path is null ? [] : workbooks.ReadAgreements(path, project.Id).SelectMany(item => item.FrozenVersions()).ToArray();

    internal Action<WorkDefinition>? RateCardPin()
    {
        if (!CanEditWorkbook() || path is not { } file || project is not { } owner) return null;
        return resource =>
        {
            workbooks.PinResource(file, owner.Id, resource);
            PinnedResources = workbooks.OpenReadOnly(file).Resources;
        };
    }

    internal void OpenAgreement(RateCard card)
    {
        if (project is null || path is null) return;
        TryWorkbookAction(() => _ = new AgreementWorkspace(workbooks, card, path, project.Id,
            Office.Read(), Contractor, ReadOnly).ShowInWorkspace());
    }
    [ObservableProperty] private IReadOnlyList<string> clientChoices = [];
    [ObservableProperty] private IReadOnlyList<string> contractorChoices = [];
    [ObservableProperty] private IReadOnlyList<string> preparerChoices = [];
    [ObservableProperty] private IReadOnlyList<string> checkerChoices = [];

    [ObservableProperty] private bool rememberProjects;
    [ObservableProperty] private IReadOnlyList<RecentProject> recentProjects = [];

    private void UpdateHistory(Action action)
    {
        try
        {
            action();
            RecentProjects = history.ReadRecent();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DbException)
        {
            Status = "Local project history is unavailable.";
        }
    }

    [RelayCommand]
    private void ToggleHistory() => UpdateHistory(() =>
    {
        history.SetRememberProjects(!RememberProjects);
        RememberProjects = !RememberProjects;
    });

    private static bool HasEntry(RecentProject? entry) => entry is not null;

    [RelayCommand(CanExecute = nameof(HasEntry))]
    private void ArchiveRecent(RecentProject entry) => UpdateHistory(() => history.Archive(entry.Path));

    [RelayCommand(CanExecute = nameof(HasEntry))]
    private void OpenRecent(RecentProject entry)
    {
        var candidate = entry.Path;
        if (!File.Exists(candidate))
        {
            var dialog = new OpenFileDialog { Title = "Locate moved project", Filter = WorkbookFilter };
            if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true)
                return;
            candidate = dialog.FileName;
        }
        OpenWorkbook(candidate, entry);
    }
    private const string WorkbookFilter = "ARTO projects (*.esti)|*.esti";
    private const string BackupFilter = "ARTO backups (*.estibak)|*.estibak";
    private static readonly ProjectDetails EmptyDetails = new("", "", "", "");
    private Project? project;
    private string? path;

    public ObservableCollection<Estimate> Estimates { get; } = [];
    [ObservableProperty] private IReadOnlyList<WorkDefinition> pinnedResources = [];

    [RelayCommand]
    private void BrowseResources()
    {
        TryWorkbookAction(() =>
        {
            Action<WorkDefinition>? pin = null;
            if (CanEditWorkbook())
                pin = resource =>
                {
                    workbooks.PinResource(path!, project!.Id, resource);
                    PinnedResources = workbooks.OpenReadOnly(path!).Resources;
                    Status = $"Pinned · {resource.Label}";
                };
            _ = new ResourceLibraryWindow(library, pin).ShowInWorkspace();
        });
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateBackupCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportProjectPackageCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportResourcePackageCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportResourcePackageCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(NewEstimateCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditEstimateCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenDraftCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenPricingCommand))]
    private bool projectSaved;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveProjectCommand))]
    [NotifyPropertyChangedFor(nameof(CanEditProjectDetails))]
    [NotifyCanExecuteChangedFor(nameof(NewEstimateCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportResourcePackageCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditEstimateCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateProjectCommand))]
    private bool readOnly;

    private bool CanSaveProject() => ProjectActive && !ReadOnly && EditingProject;
    public bool CanEditProjectDetails => ProjectActive && !ReadOnly && !EditingProject;
    private bool CanEditWorkbook() => ProjectSaved && !ReadOnly;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EditEstimateCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenDraftCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenPricingCommand))]
    private Estimate? selectedEstimate;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveProjectCommand))]
    [NotifyCanExecuteChangedFor(nameof(CloseProjectCommand))]
    [NotifyPropertyChangedFor(nameof(CanEditProjectDetails))]
    private bool projectActive;

    [ObservableProperty] private string projectNumber = "";
    [ObservableProperty] private string projectName = "";
    [ObservableProperty] private string projectLocation = "";
    [ObservableProperty] private string projectClient = "";
    [ObservableProperty] private string status = "Ready";
    [ObservableProperty] private int selectedProjectTab;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditProjectDetails))]
    [NotifyCanExecuteChangedFor(nameof(SaveProjectCommand))]
    private bool editingProject;
    [ObservableProperty] private string contractor = "";

    [ObservableProperty] private string siteAddress = "";
    [ObservableProperty] private string scope = "";
    [ObservableProperty] private string clientAddress = "";
    [ObservableProperty] private string clientContact = "";
    [ObservableProperty] private string clientReference = "";
    [ObservableProperty] private string company = "";
    [ObservableProperty] private string companyAddress = "";
    [ObservableProperty] private string engineer = "";
    [ObservableProperty] private string designation = "";
    [ObservableProperty] private string registration = "";
    [ObservableProperty] private string checkedBy = "";
    [ObservableProperty] private string sanctionReference = "";
    [ObservableProperty] private string rateBasis = "";

    private ProjectDetails Details => new(ProjectNumber, ProjectName, ProjectLocation, ProjectClient)
    {
        Profile = new ProjectProfile(SiteAddress, Scope, ClientAddress, ClientContact, ClientReference, Company, CompanyAddress, Engineer, Designation, Registration, CheckedBy, SanctionReference, RateBasis)
        {
            Contractor = Contractor,
            Property = project?.Details.Profile.Property ?? new(),
            Zoning = project?.Details.Profile.Zoning,
            ZoningAuthority = project?.Details.Profile.ZoningAuthority ?? PlanningAuthority.Hospet,
            HampiZoning = project?.Details.Profile.HampiZoning,
            BbmpZoning = project?.Details.Profile.BbmpZoning,
            BelagaviZoning = project?.Details.Profile.BelagaviZoning,
            HubballiDharwadZoning = project?.Details.Profile.HubballiDharwadZoning,
            Specifications = project?.Details.Profile.Specifications,
            BuildingSetup = project?.Details.Profile.BuildingSetup,
            ElementSetup = project?.Details.Profile.ElementSetup,
            MeasuredElements = project?.Details.Profile.MeasuredElements,
            MeasuredElementTypes = project?.Details.Profile.MeasuredElementTypes,
            WallOpeningTypes = project?.Details.Profile.WallOpeningTypes,
            RoomFinishes = project?.Details.Profile.RoomFinishes,
            CadTakeoffImports = project?.Details.Profile.CadTakeoffImports,
            CadTakeoffDrawings = project?.Details.Profile.CadTakeoffDrawings,
            CadDrawing = project?.Details.Profile.CadDrawing,
            Sync = project?.Details.Profile.Sync,
            AdoptedStandards = project?.Details.Profile.AdoptedStandards,
            SpecificationsFrozenAt = project?.Details.Profile.SpecificationsFrozenAt,
            ClientDirectoryDetails = project?.Details.Client == ProjectClient
                ? project.Details.Profile.ClientDirectoryDetails is { } client
                    ? client with { Address = ClientAddress, Contact = ClientContact } : null
                : null,
            ContractorDirectoryDetails = project?.Details.Profile.Contractor == Contractor
                ? project.Details.Profile.ContractorDirectoryDetails : null,
            CompanyDirectoryDetails = project?.Details.Profile.CompanyDirectoryDetails,
            // The WPF app edits names as text; keep copied engineer details while the name is unchanged.
            PreparedByDetails = project?.Details.Profile.Engineer == Engineer ? project.Details.Profile.PreparedByDetails : null,
            CheckedByDetails = project?.Details.Profile.CheckedBy == CheckedBy ? project.Details.Profile.CheckedByDetails : null
        }
    };

    [RelayCommand]
    private void BeginProjectEdit()
    {
        if (!CanEditProjectDetails) return;
        if (TryWorkbookAction(LoadOfficeChoices)) EditingProject = true;
    }

    private void LoadOfficeChoices()
    {
        var office = Office.Read();
        ClientChoices = IncludeCurrent(office.Clients.Select(contact => contact.Name), ProjectClient);
        ContractorChoices = IncludeCurrent(office.Contractors.Select(contact => contact.Name), Contractor);
        PreparerChoices = IncludeCurrent(office.Engineers, Engineer);
        CheckerChoices = IncludeCurrent(office.Engineers, CheckedBy);
    }

    private static string[] IncludeCurrent(IEnumerable<string> names, string current) =>
        names.Append(current).Prepend("").Distinct(StringComparer.Ordinal).ToArray();

    [RelayCommand]
    private void CancelProjectEdit()
    {
        if (project is null) Load(null, null, [], "Ready", active: false);
        else
        {
            ApplyDetails(project.Details);
            EditingProject = false;
        }
    }

    [RelayCommand]
    private void NewProject()
    {
        if (ConfirmDiscard())
            TryWorkbookAction(() =>
            {
                LoadOfficeChoices();
                Load(null, null, [], "New project");
            });
    }

    [RelayCommand]
    private void OpenProject() => ChooseWorkbook(false);

    [RelayCommand]
    private void OpenProjectReadOnly() => ChooseWorkbook(true);

    private void ChooseWorkbook(bool readOnly)
    {
        var dialog = new OpenFileDialog { Filter = WorkbookFilter, CheckFileExists = true };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true || !ConfirmDiscard())
            return;

        OpenWorkbook(dialog.FileName, readOnly: readOnly);
    }

    internal void OpenWorkbook(string filePath, RecentProject? previous = null, bool readOnly = false)
    {
        TryWorkbookAction(() =>
        {
            readOnly |= File.GetAttributes(filePath).HasFlag(FileAttributes.ReadOnly);
            if (!readOnly)
                workbooks.Open(filePath);
            var view = workbooks.OpenReadOnly(filePath);
            var opened = view.Project;
            if (previous is not null && opened.Id != previous.ProjectId)
                throw new InvalidDataException("This file belongs to a different project. Choose the original workbook.");
            Load(opened, filePath, view.Estimates, readOnly ? "Opened read-only" : "Opened", readOnly: readOnly);
            PinnedResources = view.Resources;
            RecordRecent(opened, filePath, previous?.Path);
        });
    }

    [RelayCommand(CanExecute = nameof(ProjectActive))]
    private void CloseProject()
    {
        if (ConfirmDiscard())
            Load(null, null, [], "Ready", active: false);
    }

    [RelayCommand(CanExecute = nameof(CanSaveProject))]
    private void SaveProject()
    {
        TryWorkbookAction(() =>
        {
            var details = Details.Validated();
            var office = Office.Read();
            if (office.Company.Name.Length > 0)
                details = details with { Profile = details.Profile with
                    { Company = office.Company.Name, CompanyAddress = office.Company.Address ?? "",
                      CompanyDirectoryDetails = Office.Snapshot(office.Company) } };
            if (project is null)
            {
                var destination = ChooseDestination(WorkbookFilter, ".esti");
                if (destination is null)
                    return;

                var created = workbooks.Create(destination, details);
                Load(created, destination, [], "Saved");
                RecordRecent(created, destination);
                return;
            }

            var currentPath = path!;
            var saved = workbooks.Save(currentPath, project with { Details = details });
            project = saved;
            ApplyDetails(saved.Details);
            EditingProject = false;
            Status = $"Saved · {currentPath}";
            RecordRecent(saved, currentPath);
        });
    }

    private void RecordRecent(Project saved, string filePath, string? previousPath = null) =>
        UpdateHistory(() => history.Record(new RecentProject(filePath, saved.Id, saved.Details.Name), previousPath));

    [RelayCommand(CanExecute = nameof(CanEditWorkbook))]
    private void DuplicateProject()
    {
        var destination = ChooseDestination(WorkbookFilter, ".esti", Path.GetFileNameWithoutExtension(path) + " copy");
        if (destination is null)
            return;
        TryWorkbookAction(() =>
        {
            workbooks.Duplicate(path!, destination, project! with { Details = Details });
            OpenWorkbook(destination);
        });
    }

    [RelayCommand(CanExecute = nameof(ProjectSaved))]
    private void CreateBackup()
    {
        var destination = ChooseDestination(BackupFilter, ".estibak", Path.GetFileNameWithoutExtension(path));
        if (destination is null)
            return;

        TryWorkbookAction(() =>
        {
            workbooks.CopySnapshot(path!, destination);
            Status = $"Backed up saved project · {destination}";
        });
    }

    [RelayCommand]
    private void RestoreBackup()
    {
        var dialog = new OpenFileDialog { Filter = BackupFilter, CheckFileExists = true };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true)
            return;

        var destination = ChooseDestination(WorkbookFilter, ".esti", "Restored project");
        if (destination is null)
            return;

        TryWorkbookAction(() =>
        {
            workbooks.CopySnapshot(dialog.FileName, destination);
            Status = $"Restored project copy · {destination}";
        });
    }

    [RelayCommand(CanExecute = nameof(ProjectSaved))]
    private void ExportProjectPackage()
    {
        var destination = ChooseDestination("ARTO project package (*.estipkg)|*.estipkg", ".estipkg",
            Path.GetFileNameWithoutExtension(path));
        if (destination is null) return;
        TryWorkbookAction(() =>
        {
            PortableProject.Export(workbooks,path!,destination);
            Status = $"Exported saved project package · {destination}";
        });
    }

    [RelayCommand]
    private void RestoreProjectPackage()
    {
        var dialog = new OpenFileDialog { Filter = "ARTO project package (*.estipkg)|*.estipkg", CheckFileExists = true };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true) return;
        var destination = ChooseDestination(WorkbookFilter,".esti","Imported project");
        if (destination is null) return;
        TryWorkbookAction(() =>
        {
            PortableProject.Restore(workbooks,dialog.FileName,destination);
            Status = $"Restored project package · {destination}";
        });
    }

    private const string ResourcePackageFilter = "ARTO resource package (*.estires)|*.estires";

    [RelayCommand(CanExecute = nameof(ProjectSaved))]
    private void ExportResourcePackage()
    {
        var destination = ChooseDestination(ResourcePackageFilter,".estires","Project resources");
        if (destination is null) return;
        TryWorkbookAction(() =>
        {
            DefinitionExchange.ExportResources(destination,workbooks.OpenReadOnly(path!).Resources);
            Status = $"Exported project resources · {destination}";
        });
    }

    [RelayCommand(CanExecute = nameof(CanEditWorkbook))]
    private void ImportResourcePackage()
    {
        var dialog = new OpenFileDialog { Filter = ResourcePackageFilter };
        if (dialog.ShowDialog(System.Windows.Application.Current.MainWindow) != true) return;
        TryWorkbookAction(() =>
        {
            var resources = DefinitionExchange.ImportResources(dialog.FileName);
            workbooks.PinResources(path!,project!.Id,resources);
            PinnedResources = workbooks.OpenReadOnly(path!).Resources;
            Status = $"Imported {resources.Count} resource versions";
        });
    }

    [RelayCommand(CanExecute = nameof(CanEditWorkbook))]
    private void NewEstimate() => ShowEstimateEditor(null);

    private bool CanEditEstimate() => CanEditWorkbook() && SelectedEstimate is not null;

    private bool CanOpenDraft() => ProjectSaved && SelectedEstimate is not null;

    [RelayCommand(CanExecute = nameof(CanOpenDraft))]
    private void OpenDraft()
    {
        if (path is not string filePath || project is not { } owner || SelectedEstimate is not { } estimate)
            return;
        TryWorkbookAction(() =>
        {
            var draft = workbooks.ReadDraft(filePath, owner.Id, estimate.Id);
            Func<DraftEstimate, DraftEstimate>? save = ReadOnly ? null :
                changed => workbooks.SaveDraft(filePath, owner.Id, estimate.Id, changed);
            var editor = new DraftEstimateWindow(draft, workbooks.OpenReadOnly(filePath).Resources, save)
            {
                Title = $"{estimate.Details.Name} · Estimate"
            };
            editor.ConfigureDrawings(workbooks, filePath, owner.Id, !ReadOnly);
            editor.ConfigureWorkflow(async () =>
            {
                var picker = new ResourceLibraryWindow(library,null,DraftEstimateWindow.IsWorkChoice);
                if (!await picker.ShowInWorkspace() || picker.SelectedDefinition is not { } selected) return null;
                workbooks.PinResource(filePath, owner.Id, selected);
                PinnedResources = workbooks.OpenReadOnly(filePath).Resources;
                return selected;
            }, async itemId =>
            {
                await new PricingWindow(workbooks,filePath,owner,estimate,ReadOnly,itemId).ShowInWorkspace();
                return workbooks.ReadDraft(filePath,owner.Id,estimate.Id);
            });
            _ = editor.ShowInWorkspace();
        });
    }

    [RelayCommand(CanExecute = nameof(CanOpenDraft))]
    private void OpenPricing()
    {
        if (path is not string filePath || project is not { } owner || SelectedEstimate is not { } estimate)
            return;
        TryWorkbookAction(() => _ = new PricingWindow(workbooks, filePath, owner, estimate, ReadOnly).ShowInWorkspace());
    }

    [RelayCommand(CanExecute = nameof(CanEditEstimate))]
    private void EditEstimate() => ShowEstimateEditor(SelectedEstimate);

    private void ShowEstimateEditor(Estimate? existing)
    {
        var editor = new EstimateEditor(existing?.Details, (owner, details) => TryWorkbookAction(() =>
        {
            var saved = existing is not null ? workbooks.SaveEstimate(path!, existing with { Details = details })
                : project!.Details.Profile.SpecificationsFrozenAt is not null
                    ? workbooks.CreateEstimateFromSpecifications(path!, project, details)
                    : workbooks.CreateEstimate(path!, project.Id, details);
            if (existing is null)
                Estimates.Add(saved);
            else
                Estimates[Estimates.IndexOf(existing)] = saved;

            SelectedEstimate = saved;
            Status = $"Saved estimate · {saved.Details.Name}";
        }, owner));
        _ = editor.ShowInWorkspace();
    }

    private static string? ChooseDestination(string filter, string extension, string? fileName = null)
    {
        var dialog = new SaveFileDialog
        {
            Filter = filter, DefaultExt = extension, AddExtension = true,
            OverwritePrompt = false, FileName = fileName ?? ""
        };
        return dialog.ShowDialog(System.Windows.Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public bool ConfirmDiscard()
    {
        if (!ProjectActive || Details == (project?.Details ?? EmptyDetails))
            return true;

        return MessageBox.Show(System.Windows.Application.Current.MainWindow, "Discard unsaved project changes?",
            "ARTO", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private void Load(Project? value, string? filePath, IReadOnlyList<Estimate> estimates, string action,
        bool active = true, bool readOnly = false)
    {
        project = value;
        path = filePath;
        ApplyDetails(value?.Details ?? EmptyDetails);
        SelectedEstimate = null;
        PinnedResources = [];
        Estimates.Clear();
        foreach (var estimate in estimates)
            Estimates.Add(estimate);

        ProjectSaved = value is not null;
        ReadOnly = readOnly;
        ProjectActive = active;
        EditingProject = active && value is null && !readOnly;
        SelectedProjectTab = 0;
        Status = filePath is null ? action : $"{action} · {filePath}";
    }

    private void ApplyDetails(ProjectDetails details)
    {
        ProjectNumber = details.Number;
        ProjectName = details.Name;
        ProjectLocation = details.Location;
        ProjectClient = details.Client;
        SiteAddress = details.Profile.SiteAddress;
        Scope = details.Profile.Scope;
        ClientAddress = details.Profile.ClientAddress;
        ClientContact = details.Profile.ClientContact;
        ClientReference = details.Profile.ClientReference;
        Company = details.Profile.Company;
        CompanyAddress = details.Profile.CompanyAddress;
        Engineer = details.Profile.Engineer;
        Designation = details.Profile.Designation;
        Registration = details.Profile.Registration;
        CheckedBy = details.Profile.CheckedBy;
        SanctionReference = details.Profile.SanctionReference;
        RateBasis = details.Profile.RateBasis;
        Contractor = details.Profile.Contractor;
    }

    private bool TryWorkbookAction(Action action, Window? owner = null)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException
            or UnauthorizedAccessException or InvalidOperationException or DbException or JsonException)
        {
            logger.LogWarning(error, "Project workbook operation failed");
            var message = error switch
            {
                Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 5 or 6 } =>
                    "Another operation has locked this workbook. Finish that operation and retry.",
                Microsoft.Data.Sqlite.SqliteException { SqliteErrorCode: 8 } =>
                    "Write access is unavailable. Reopen the workbook with Open as read-only, or restore a backup to a writable folder.",
                DbException => "ARTO could not read or write the project database. If the workbook is damaged, restore a backup to a new file.",
                _ => error.Message
            };
            MessageBox.Show(owner ?? System.Windows.Application.Current.MainWindow, message,
                "ARTO", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }
}
