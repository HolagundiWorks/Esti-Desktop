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

    private static string ProductName => IsBuilder ? "ESTI-Builder" : "ESTI";

    private BidRegisterStore BidRegister => new(Path.Combine(DataFolder(), "bid-register.json"));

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

    private void ShowBidRegister()
    {
        var page = Show("bid-register", "Bid register");
        page.Children.Add(Actions(Action("Open tender or bid…", OpenTenderOrBid, true)));
        IReadOnlyList<BidRegisterEntry> stored;
        try { stored = BidRegister.Read(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // This is the start page, so a register that cannot be read must not stop the app.
            App.Log.Error("bid-register", error);
            page.Children.Add(EmptyState("documentation", error.Message));
            return;
        }
        var entries = stored.OrderBy(entry => entry.Status is "Won" or "Lost")
            .ThenBy(entry => entry.OwnCode.Length == 0).ThenBy(entry => entry.OwnCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.DueDate.Length == 0).ThenBy(entry => entry.DueDate, StringComparer.Ordinal).ToArray();
        if (entries.Length == 0)
        {
            page.Children.Add(EmptyState("handshake", "No tenders yet. Open the tender file an engineer's office sent you."));
            return;
        }
        var list = new ListView { ItemsSource = entries, MaxHeight = 420, SelectedIndex = 0 };
        AutomationProperties.SetName(list, "Bid register");
        AsTable(list, Column<BidRegisterEntry>("Our code", 1.5, item => item.OwnCode),
            Column<BidRegisterEntry>("Project code", 1.8, item => item.ProjectCode),
            Column<BidRegisterEntry>("Version", 1.1, item => item.BidVersion == 0 ? "" : $"V{item.BidVersion}"),
            Column<BidRegisterEntry>("Project", 2.5, item => item.Project),
            Column<BidRegisterEntry>("Issued by", 2, item => item.IssuedBy), Column<BidRegisterEntry>("Due", 1.6, item => item.DueDate),
            Column<BidRegisterEntry>("Status", 1.3, item => item.Status),
            Column<BidRegisterEntry>("Amount (₹)", 2, item => item.Amount == 0 ? "" : MeasurementBook.Money(item.Amount), true));
        page.Children.Add(list);
        var selected = WorkspaceSection("Selected tender");
        page.Children.Add(selected);
        var fields = FormFields(selected);
        var status = new ComboBox { Header = "Status of the selected tender", ItemsSource = BidRegisterEntry.Statuses, MinWidth = 220,
            SelectedItem = entries[0].Status };
        fields.Children.Add(status);
        var ownCode = AddText(fields, "Our code for this tender", entries[0].OwnCode);
        list.SelectionChanged += (_, _) =>
        {
            status.SelectedItem = (list.SelectedItem as BidRegisterEntry)?.Status;
            ownCode.Text = (list.SelectedItem as BidRegisterEntry)?.OwnCode ?? "";
        };
        BidRegisterEntry Selected() => list.SelectedItem as BidRegisterEntry ?? throw new ArgumentException("Select a tender.");
        selected.Children.Add(Actions(
            Action("Open bid", () =>
            {
                var entry = Selected();
                if (!File.Exists(entry.Path))
                    throw new ArgumentException($"The file has moved: {entry.Path}. Use Open tender or bid… to locate it.");
                OpenBidFile(entry.Path);
                return Task.CompletedTask;
            }),
            Action("Set status", () =>
            {
                var chosen = status.SelectedItem as string ?? throw new ArgumentException("Choose a status.");
                BidRegister.Record(Selected(), chosen);
                ShowBidRegister();
                ReportStatus($"Status set to {chosen}.");
                return Task.CompletedTask;
            }),
            Action("Set code", () =>
            {
                BidRegister.SetOwnCode(Selected().TenderId, ownCode.Text);
                ShowBidRegister();
                ReportStatus("Your code was saved.");
                return Task.CompletedTask;
            }),
            Action("Remove from register", () =>
            {
                BidRegister.Remove(Selected().TenderId);
                ShowBidRegister();
                ReportStatus("Removed from the register. The tender and bid files are unchanged.");
                return Task.CompletedTask;
            })));
    }

    private void RegisterBid(TenderPackage tender, string path, decimal amount, string? status, int version = 0)
    {
        if (!IsBuilder) return;
        // Looking at the tender again must not replace the entry of a bid already being priced.
        if (path.EndsWith(TenderFiles.TenderExtension, StringComparison.OrdinalIgnoreCase)
            && BidRegister.Read().Any(entry => entry.TenderId == tender.TenderId)) return;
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
            case "Projects":
                items.Add(Page("Projects list", "projects"));
                items.Add(new NavigationViewItemSeparator());
                foreach (var (title, section) in new[]
                {
                    ("Dashboard", "dashboard"), ("Project details", "details"), ("Project zoning", "project-zoning"), ("Building and levels", "levels"),
                    ("Scope of work", "elements"), ("Level specifications", "level-specifications"), ("Measured elements", "measured-elements"), ("Room finishes", "room-finishes"),
                    ("Estimates", "estimates"), ("Contract and rates", "agreement"), ("RA bills", "billing"),
                    ("Transmittals", "transmittals")
                })
                    items.Add(Page(title, section, () => HasWorkbook));
                break;
            case "Bids":
                items.Add(Page("Bid register", "bid-register"));
                items.Add(Command("Open tender or bid…", null, async () => await Run(OpenTenderOrBid)));
                items.Add(Command("Save", "Ctrl+S", () => SaveProject(this, new RoutedEventArgs()), () => SaveEditor is not null));
                items.Add(new NavigationViewItemSeparator());
                items.Add(Page("Settings", "settings", shortcut: "Ctrl+,"));
                items.Add(Command("Exit", "Alt+F4", Close));
                break;
            case "Company":
                items.Add(Page("Company profile", "Company settings"));
                items.Add(Page("Clients", "Clients"));
                break;
            case "Rates":
                items.Add(Page("My rate lists", "my-rates"));
                items.Add(Page("Resource library", "library"));
                items.Add(Page("IS standards", "is-standards"));
                var rateCard = Group("RateCard");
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
