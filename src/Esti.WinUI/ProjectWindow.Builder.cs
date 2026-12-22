using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Esti.WinUI;

/// <summary>
/// ESTI-Builder is the contractor's edition of the same application: company profile, the engineers' offices it bids to,
/// a register of tenders, its own versioned rate lists and the bid workspace. It keeps its data apart from ESTI's.
/// </summary>
public sealed partial class ProjectWindow
{
    private const string OwnRatesId = "self";

    internal static bool IsBuilder { get; } = Environment.GetCommandLineArgs().Skip(1).Contains("--builder")
        || File.Exists(Path.Combine(AppContext.BaseDirectory, "builder.mode"));

    private static string ProductName => IsServer ? "ESTI-Server" : IsBuilder ? "ESTI-Builder" : "ESTI";

    private BidRegisterStore BidRegister => new(Path.Combine(company.Folder, "bid-register.json"));

    private OfficeContact OwnCompany()
    {
        var name = office.Read().Company.Name;
        return new OfficeContact(name.Length > 0 ? name : "My company") { Id = OwnRatesId };
    }

    private IEnumerable<(string, string)> BuilderCodeRow(ProjectDetails details) =>
        IsBuilder ? [("Our code", details.Profile.BuilderCode)] : [];

    private (string Own, string Shared)? ReadCodes(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var details = workbook.OpenReadOnly(path).Project.Details;
            return (details.Profile.BuilderCode, details.Number);
        }
        // A workbook that cannot be read still stays in the list; opening it reports why.
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
            or System.Data.Common.DbException) { return null; }
    }

    private void ShowMyRates()
    {
        var page = Show("my-rates", "My rate lists");
        page.Children.Add(Label("Publish a new version whenever your rates change. Earlier versions are kept, and a bid can take rates from any of them."));
        page.Children.Add(ContractorRateSection(OwnCompany()));
    }

    /// <summary>Returns to whichever page opened the rate editor.</summary>
    private void ReturnFromRates(OfficeContact contact)
    {
        if (contact.Id == OwnRatesId) ShowMyRates();
        else ShowOffice("Contractors", contact);
    }

    private BreadcrumbStep[] RateParents(OfficeContact contact) => contact.Id == OwnRatesId
        ? [new("My rate lists", ShowMyRates)] : [new("Contractors", () => ShowOffice("Contractors", contact))];

    /// <summary>The tenders received into the open project, and the bid priced for each.</summary>
    private void ShowBuilderTenders(string? selected)
    {
        if (project is not { } owner || projectPath is not { } path) return;
        var tenders = workbook.ReadTenders(path, owner.Id);
        var page = Show("tenders", "Tenders and bids", ProjectBreadcrumbs());
        page.Children.Add(Actions(Action("Open tender…", OpenTender, tenders.Count == 0)));
        if (tenders.Count == 0)
        {
            page.Children.Add(EmptyState("handshake", "No tender in this project. Open the tender package the engineer's office sent you."));
            return;
        }
        var choices = tenders.Select(record => new TenderChoice(record,
            $"{record.Package.EstimateName} · revision {record.Package.Revision}" +
            (record.Package.DueDate.Length > 0 ? $" · due {record.Package.DueDate}" : ""))).ToArray();
        var picker = new ComboBox { Header = "Tender", ItemsSource = choices, DisplayMemberPath = "Label", MinWidth = 420 };
        picker.SelectedItem = choices.FirstOrDefault(choice => choice.Record.Package.TenderId == selected) ?? choices[0];
        picker.SelectionChanged += async (_, _) => await Run(async () =>
        {
            if (picker.SelectedItem is TenderChoice choice && await CanLeave()) ShowTenders(choice.Record.Package.TenderId);
        });
        page.Children.Add(picker);
        var tender = ((TenderChoice)picker.SelectedItem).Record;
        var package = tender.Package;
        var bid = tender.Bids.FirstOrDefault();
        var entry = BidRegister.Read().FirstOrDefault(item => item.TenderId == package.TenderId);

        var details = WorkspaceSection("Tender");
        details.Children.Add(SummaryRow("Issued by", package.IssuedBy));
        details.Children.Add(SummaryRow("Bids due", package.DueDate));
        details.Children.Add(SummaryRow("Instructions", package.Instructions));
        details.Children.Add(SummaryRow("Items", Number(package.Items.Count)));
        var priced = WorkspaceSection("Your bid");
        priced.Children.Add(SummaryRow("Version submitted", bid is { Version: > 0 } ? $"V{bid.Version}" : "Not submitted"));
        priced.Children.Add(SummaryRow("Amount on tender quantities (₹)",
            bid is null ? "" : MeasurementBook.Money(TenderProjects.Amount(package, bid))));
        priced.Children.Add(SummaryRow("Status", entry?.Status ?? "Received"));
        priced.Children.Add(Actions(Action(readOnly ? "View bid" : "Price bid", () => { ShowBid(tender); return Task.CompletedTask; }, true)));
        page.Children.Add(Compose(WorkspaceComposition.Paired, details, priced));
        if (!readOnly && entry?.Status == "Won" && bid is not null)
        {
            var next = WorkspaceSection("Start the work");
            next.Children.Add(Label("Your bid rates become a draft agreement schedule for you to check and freeze."));
            next.Children.Add(Actions(Action("Set up agreement", () => { Award(tender, bid); return Task.CompletedTask; }, true)));
            page.Children.Add(next);
        }

        if (readOnly || entry is null) return;
        var result = WorkspaceSection("Result");
        var fields = FormFields(result);
        var status = new ComboBox { Header = "Status of this tender", ItemsSource = BidRegisterEntry.Statuses, MinWidth = 220,
            SelectedItem = entry.Status };
        fields.Children.Add(status);
        result.Children.Add(Actions(Action("Set status", () =>
        {
            var chosen = status.SelectedItem as string ?? throw new ArgumentException("Choose a status.");
            BidRegister.Record(entry, chosen);
            ShowTenders(package.TenderId);
            ReportStatus($"Status set to {chosen}.");
            return Task.CompletedTask;
        })));
        page.Children.Add(result);
    }

    private void BuilderHome(StackPanel page, IReadOnlyList<ProjectSummary> projects)
    {
        IReadOnlyList<BidRegisterEntry> stored = [];
        string? damaged = null;
        try { stored = BidRegister.Read(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // This is the start page, so a register that cannot be read must not stop the app.
            App.Log.Error("bid-register", error);
            damaged = error.Message;
        }
        var bidding = WorkspaceSection("Bidding");
        bidding.Children.Add(SummaryRow("Tenders to price", Number(stored.Count(item => item.Status is "Received" or "Draft"))));
        bidding.Children.Add(SummaryRow("Bids awaiting result", Number(stored.Count(item => item.Status == "Submitted"))));
        bidding.Children.Add(SummaryRow("Value awaiting result (₹)",
            MeasurementBook.Money(stored.Where(item => item.Status == "Submitted").Sum(item => item.Amount))));
        bidding.Children.Add(SummaryRow("Won / lost",
            $"{Number(stored.Count(item => item.Status == "Won"))} / {Number(stored.Count(item => item.Status == "Lost"))}"));
        bidding.Children.Add(SummaryRow("Value won (₹)",
            MeasurementBook.Money(stored.Where(item => item.Status == "Won").Sum(item => item.Amount))));
        var work = WorkspaceSection("Projects");
        work.Children.Add(SummaryRow("Projects", Number(projects.Count)));
        work.Children.Add(SummaryRow("Draft RA bills", Number(projects.Sum(item => item.DraftBills))));
        work.Children.Add(SummaryRow("Final RA bills", Number(projects.Sum(item => item.FinalBills))));
        work.Children.Add(SummaryRow("Transmittals not acknowledged", Number(projects.Sum(item => item.Unacknowledged))));
        page.Children.Add(Compose(WorkspaceComposition.Paired, bidding, work));
        if (damaged is not null) page.Children.Add(EmptyState("documentation", damaged));
    }

    private void BuilderTenderList(StackPanel page, IReadOnlyList<ProjectSummary> projects)
    {
        IReadOnlyList<BidRegisterEntry> stored;
        try { stored = BidRegister.Read(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            App.Log.Error("bid-register", error);
            page.Children.Add(EmptyState("documentation", error.Message));
            return;
        }
        // The builder's own code is kept on the project; older register entries carry their own.
        var own = projects.ToDictionary(item => item.Path, item => item.OwnCode, StringComparer.OrdinalIgnoreCase);
        var entries = stored.Select(item => own.GetValueOrDefault(item.Path) is { Length: > 0 } code ? item with { OwnCode = code } : item)
            .OrderBy(entry => entry.Status is "Won" or "Lost")
            .ThenBy(entry => entry.OwnCode.Length == 0).ThenBy(entry => entry.OwnCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.DueDate.Length == 0).ThenBy(entry => entry.DueDate, StringComparer.Ordinal).ToArray();
        if (entries.Length == 0)
        {
            page.Children.Add(EmptyState("handshake", "No tenders yet. Open the tender package an engineer's office sent you."));
            return;
        }
        var list = new ListView { ItemsSource = entries, MaxHeight = 360, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Tenders");
        AsTable(list, Column<BidRegisterEntry>("Our code", 1.5, item => item.OwnCode),
            Column<BidRegisterEntry>("Project code", 1.8, item => item.ProjectCode),
            Column<BidRegisterEntry>("Version", 1.1, item => item.BidVersion == 0 ? "" : $"V{item.BidVersion}"),
            Column<BidRegisterEntry>("Project", 2.5, item => item.Project),
            Column<BidRegisterEntry>("Issued by", 2, item => item.IssuedBy), Column<BidRegisterEntry>("Bids due", 1.6, item => item.DueDate),
            Column<BidRegisterEntry>("Status", 1.3, item => item.Status),
            Column<BidRegisterEntry>("Amount (₹)", 2, item => item.Amount == 0 ? "" : MeasurementBook.Money(item.Amount), true));
        page.Children.Add(list);
        BidRegisterEntry Selected() => list.SelectedItem as BidRegisterEntry ?? throw new ArgumentException("Select a tender.");
        page.Children.Add(Actions(
            Action("Open tender in project", async () =>
            {
                var entry = Selected();
                if (!File.Exists(entry.Path))
                    throw new ArgumentException($"The file has moved: {entry.Path}. Use Add existing project… or Open tender… to locate it.");
                if (!await CanLeave()) return;
                if (entry.Path.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase))
                {
                    Open(entry.Path, false);
                    ShowTenders(entry.TenderId);
                }
                // Entries from before tenders lived in projects point at the tender or bid file.
                else await ImportTender(entry.Path);
            }),
            Action("Remove from list", () =>
            {
                BidRegister.Remove(Selected().TenderId);
                ShowCompanyTenders();
                ReportStatus("Removed from the list. Project files are unchanged.");
                return Task.CompletedTask;
            })));
    }

    private void RegisterBid(TenderPackage tender, string path, decimal amount, string? status, int version = 0)
    {
        BidRegister.Record(new BidRegisterEntry(tender.TenderId, tender.ProjectName, tender.EstimateName, tender.Revision,
            tender.IssuedBy, tender.DueDate, "Received", amount, path, default)
            { ProjectCode = tender.ProjectCode, BidVersion = version }, status);
    }

    /// <summary>The bid page's rate filler: a version of the builder's own list and the button that applies it.</summary>
    private StackPanel OwnRatesSection(Action<ContractorRateVersion> apply)
    {
        var section = WorkspaceSection("My rates");
        var versions = contractorRates.Versions(OwnRatesId).Reverse().ToArray();
        if (versions.Length == 0)
        {
            section.Children.Add(Label("Publish a rate list under Rates > My rate lists to fill rates here."));
            return section;
        }
        var picker = new ComboBox { Header = "Rate list version", ItemsSource = versions,
            DisplayMemberPath = nameof(ContractorRateVersion.Label), SelectedIndex = 0, MinWidth = 300 };
        section.Children.Add(picker);
        section.Children.Add(Action("Apply my rates", () =>
        {
            if (picker.SelectedItem is ContractorRateVersion version) apply(version);
            return Task.CompletedTask;
        }));
        return section;
    }

    private void BuildBuilderMenu(string menu, IList<object> items)
    {
        switch (menu)
        {
            case "Company":
                foreach (var (title, section) in new[] { ("Dashboard", "home"), ("Projects", "projects"), ("Tenders", "company-tenders"),
                    ("Transmittals", "company-documents"), ("Schedule", "company-schedule") }) items.Add(Page(title, section));
                items.Add(new NavigationViewItemSeparator());
                items.Add(Command("Open tender…", null, async () => await Run(OpenTender)));
                items.Add(Command("New project", "Ctrl+N", () => NewProject(this, new RoutedEventArgs())));
                items.Add(Command("Add existing project…", "Ctrl+O", () => OpenProject(this, new RoutedEventArgs())));
                items.Add(new NavigationViewItemSeparator());
                items.Add(Page("Company profile", "Company settings"));
                items.Add(Page("Clients", "Clients"));
                items.Add(Page("Online link", "online"));
                items.Add(Page("Users and sign-in", "users"));
                items.Add(Command("Lock", null, async () => await Run(Lock)));
                items.Add(new NavigationViewItemSeparator());
                items.Add(Command("Open company…", null, async () => await Run(() => SwitchCompany(create: false))));
                items.Add(Command("New company…", null, async () => await Run(() => SwitchCompany(create: true))));
                items.Add(Page("Settings", "settings", shortcut: "Ctrl+,"));
                items.Add(Command("Exit", "Alt+F4", Close));
                break;
            case "Project":
                items.Add(Command("Save", "Ctrl+S", () => SaveProject(this, new RoutedEventArgs()), () => SaveEditor is not null));
                items.Add(Command("Close project", "Ctrl+W", () => CloseProject(this, new RoutedEventArgs()),
                    () => HasWorkbook || SaveEditor is not null));
                items.Add(new NavigationViewItemSeparator());
                foreach (var (title, section) in new[]
                {
                    ("Project dashboard", "dashboard"), ("Project details", "details"), ("Tenders and bids", "tenders"), ("Project zoning", "project-zoning"),
                    ("Building and levels", "levels"), ("Scope of work", "elements"), ("Level specifications", "level-specifications"),
                    ("Measured elements", "measured-elements"), ("Room finishes", "room-finishes"),
                    ("Estimates", "estimates"), ("Schedule", "schedule"), ("Agreement schedule", "agreement"), ("RA bills", "billing"), ("Additional work", "additional-work"), ("Transmittals", "transmittals")
                })
                    items.Add(Page(title, section, () => HasWorkbook));
                break;
            case "Stores":
                foreach (var (title, section) in new[] { ("Purchase orders", "stores-orders"), ("Stock", "stores-stock"),
                    ("Items and warehouses", "stores-items") }) items.Add(Page(title, section));
                break;
            case "Rates":
                items.Add(Page("My rate lists", "my-rates"));
                items.Add(Page("Resource library", "library"));
                items.Add(Page("IS standards", "is-standards"));
                items.Add(Page("Market rates", "market-rates"));
                var rateCard = Group("PWD rates");
                foreach (var (title, category) in new[] { ("Materials", "Materials"), ("Work items", "Works"), ("Notes", "Notes"),
                    ("Labour", "Labour"), ("Hire charges", "Hire charges") })
                    rateCard.MenuItems.Add(Page(title, $"rates:{category}"));
                rateCard.IsExpanded = true;
                items.Add(rateCard);
                break;
            case "Help":
                items.Add(Topic("ESTI-Builder guide", "ESTI-Builder guide", "F1"));
                items.Add(Topic("Privacy", "Privacy"));
                items.Add(Page("Support and about", "support"));
                break;
        }
    }
}
