using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace Esti.WinUI;

/// <summary>
/// ESTI opens a company: a folder with its profile, rates, numbering and projects. The data folder ESTI has always used is
/// the first company, so nothing moves. The company opened last is opened again at the next start.
/// </summary>
public sealed partial class ProjectWindow
{
    private CompanyWorkspace company = null!;

    private static string LastCompanyFile => Path.Combine(DataFolder(), "company.txt");

    // A portable copy keeps the first company's projects with its data; an installed one keeps them where they can be seen.
    private static string FirstProjectsFolder() => File.Exists(Path.Combine(AppContext.BaseDirectory, "ESTI.portable"))
        ? Path.Combine(DataFolder(), "Projects")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), $"{DataName} Projects");

    private static CompanyWorkspace WorkspaceFor(string folder) => new(folder,
        Path.GetFullPath(folder).Equals(Path.GetFullPath(DataFolder()), StringComparison.OrdinalIgnoreCase)
            ? FirstProjectsFolder() : Path.Combine(folder, "Projects"));

    private void LoadCompany(string folder)
    {
        company = WorkspaceFor(folder);
        office = new OfficeDirectory(Path.Combine(company.Folder, "office.json"));
        contractorRates = new ContractorRateStore(Path.Combine(company.Folder, "contractor-rates.json"));
        numbering = new EntityNumbering(Path.Combine(company.Folder, "numbering.sqlite"));
        rates = new RateCard(Path.Combine(AppContext.BaseDirectory, "Esti_SOR_CSV"), Path.Combine(company.Folder, "RateCards"));
        localCatalogue = new SqliteResourceLibrary(Path.Combine(company.Folder, "local-catalogue.sqlite"));
    }

    /// <summary>The company opened last, or the first one. The first company lists the projects opened before it existed.</summary>
    private void OpenStartingCompany()
    {
        var first = DataFolder();
        var folder = first;
        try
        {
            if (File.Exists(LastCompanyFile) && File.ReadAllText(LastCompanyFile).Trim() is { Length: > 0 } last
                && CompanyWorkspace.IsCompany(last)) folder = last;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            App.Log.Error("company", error);
        }
        LoadCompany(folder);
        try
        {
            if (folder == first) company.Create(history.ReadRecent().Select(item => item.Path));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or System.Data.Common.DbException)
        {
            App.Log.Error("company", error);
        }
    }

    private async Task SwitchCompany(bool create)
    {
        if (create) RequireAdministrator();
        if (!await CanLeave()) return;
        var picked = await new FolderPicker(AppWindow.Id).PickSingleFolderAsync();
        if (picked is null) return;
        var folder = picked.Path;
        if (!create && !CompanyWorkspace.IsCompany(folder))
            throw new InvalidDataException("That folder holds no company. Set one up there with New company… under Administration.");
        if (create)
        {
            if (CompanyWorkspace.IsCompany(folder)) throw new InvalidDataException("That folder already holds a company. Choose Open company…");
            WorkspaceFor(folder).Create();
        }
        await UseCompany(folder);
        if (create) ShowOffice(CompanySection);
    }

    private async Task UseCompany(string folder)
    {
        if (!await CanStopSharing("open another company")) return;
        // A protected company is signed in to before it replaces the open one.
        CompanyUser? user = null;
        if (new CompanyAccounts(folder).Required && (user = await SignIn(folder, "Cancel")) is null) return;
        signedInUser = user;
        project = null;
        projectPath = null;
        readOnly = false;
        sorReference?.Close();
        LoadCompany(folder);
        officeClient = null;
        ResumeSharing();
        Directory.CreateDirectory(DataFolder());
        File.WriteAllText(LastCompanyFile, company.Folder);
        Status.Text = "Ready";
        ShowHome();
        await RunDailyBackup();
    }

    /// <summary>Reads every project of the company. One that is missing or damaged is counted and left out.</summary>
    private IReadOnlyList<ProjectSummary> CompanyProjects(StackPanel page)
    {
        var projects = new List<ProjectSummary>();
        var missing = new List<string>();
        IReadOnlyList<string> files = [];
        try { files = company.Projects(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            App.Log.Error("company", error);
            page.Children.Add(Label(error.Message));
        }
        foreach (var file in files)
        {
            try
            {
                if (File.Exists(file)) projects.Add(ProjectOverview.Read(workbook, file, IsBuilder, TenderResult));
                else missing.Add(file);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
                or System.Data.Common.DbException or System.Text.Json.JsonException or ArgumentException)
            {
                App.Log.Error("company", error);
                missing.Add(file);
            }
        }
        if (missing.Count > 0)
        {
            var section = WorkspaceSection($"{missing.Count} project file(s) missing or unreadable");
            var list = new ListView { ItemsSource = missing, MaxHeight = 120, SelectedIndex = 0 };
            section.Children.Add(list);
            section.Children.Add(Action("Remove from company", () =>
            {
                if (list.SelectedItem is not string file) return Task.CompletedTask;
                company.Remove(file);
                Go(activeSection == "projects" ? "home" : "projects");
                return Task.CompletedTask;
            }));
            page.Children.Add(section);
        }
        return projects.OrderBy(item => item.Code, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>The builder's recorded outcome of a tender; the engineer's office records none.</summary>
    private string TenderResult(string tenderId)
    {
        if (!IsBuilder) return "";
        try { return BidRegister.Read().FirstOrDefault(item => item.TenderId == tenderId)?.Status ?? ""; }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            App.Log.Error("bid-register", error);
            return "";
        }
    }

    /// <summary>Shows the page that completes a workflow stage.</summary>
    private void ShowStage(string section)
    {
        if (project is null) return;
        if (section == "details") ShowDetails(project.Details, false);
        else if (section == "project-zoning") ShowProjectZoning();
        else if (section == "levels") ShowBuildingSetup();
        else if (section == "elements") ShowElements();
        else if (section == "specifications") ShowSpecifications();
        else if (section == "mapper") ShowMapper();
        else if (section == "measured-elements") ShowMeasuredElements();
        else if (section == "estimates") ShowEstimates();
        else if (section == "tenders") ShowTenders();
        else if (section == "agreement") ShowAgreement();
        else if (section == "schedule") ShowSchedule();
        else if (section == "billing") ShowBilling();
        else ShowDashboard();
    }

    private async Task OpenFromCompany(string file, Action then)
    {
        if (!await CanLeave()) return;
        Open(file, false);
        then();
    }
}
