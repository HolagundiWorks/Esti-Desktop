using System.Net;
using System.Text.Json;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Records and bills sent from site to a server on this PC, with synthetic data.</summary>
public sealed class SiteRecordTests : IDisposable
{
    private const string Password = "synthetic-password";
    private const string Builder = "Synthetic Builders";
    private static readonly AgreementWork Excavation = new("w-1", "1.1", "Excavation in ordinary soil", "cum", "Synthetic", [], 100m, null) { Quantity = 50 };
    private static readonly AgreementWork Plaster = new("w-2", "2.1", "Cement plaster to walls", "sqft", "Synthetic", [], 40m, null);
    private readonly string folder = Directory.CreateTempSubdirectory("esti-site-test-").FullName;
    private readonly SqliteProjectWorkbook workbook = new();
    private readonly CompanyWorkspace company;
    private readonly string file;
    private readonly string project;

    public SiteRecordTests()
    {
        company = new(Path.Combine(folder, "company"), Path.Combine(folder, "company", "Projects"));
        company.Create();
        var accounts = new CompanyAccounts(company.Folder);
        accounts.Add("admin", Password, UserRole.Administrator);
        accounts.Add("site", Password, UserRole.Estimator);
        accounts.Add("viewer", Password, UserRole.Viewer);
        file = company.NewProjectPath("Synthetic");
        project = workbook.Create(file, new ProjectDetails("P-1", "Synthetic", "", "")).Id;
        var draft = workbook.SaveAgreement(file, project, new(Builder, "2026-Q1", 0, [Excavation, Plaster]), false);
        workbook.SaveAgreement(file, project, draft, true);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }

    private OfficeServer Start() => new(company, workbook, IPAddress.Loopback, 0);
    private static Task<OfficeClient> Connect(OfficeServer server, string user = "site") =>
        OfficeClient.SignIn("127.0.0.1", server.Port, server.Fingerprint, user, Password);

    private static string Payload(string title, string status = "Open", object? source = null) => JsonSerializer.Serialize(new
        { Title = title, Status = status, Date = "2026-12-25", Steps = new[] { "Closed" }, Details = new[] { new SiteDetail("Room", "Hall") }, Source = source ?? new { } });

    private SiteRecord Snag(string title, long changed = 1000, long revision = 0) => new("snag-1", project, "SNAG", changed, "", false, revision, Payload(title));

    private SiteRecord Measured(params BillItem[] items) => new("bill-1", project, SiteProjects.BillKind, 1000, "", false, 0,
        Payload("RA bill 1", "Sent", new SiteBill(Builder, "", "2026-12-25", items)));

    private static MeasurementRow Row(string id, string count, string a, string b, string c = "") => new(id, "Synthetic", false, count, a, b, c, "", "");

    [Fact]
    public async Task A_device_sends_records_and_gets_the_offices_answer()
    {
        using var server = Start();
        var site = await Connect(server);
        var first = await site.ExchangeSite(new(0, [Snag("Crack")]));
        var stored = Assert.Single(first.Records);
        Assert.Equal("site", stored.By);
        Assert.Empty((await site.ExchangeSite(new(first.Since, []))).Records);

        var answered = await (await Connect(server, "admin")).SaveSite(stored with { Payload = Payload("Crack", "Closed") });
        var next = await site.ExchangeSite(new(first.Since, []));
        Assert.Equal("Closed", Assert.Single(next.Records).Content().Status);
        Assert.Equal(answered.Revision, next.Since);
        Assert.Equal("Crack", Assert.Single(await site.SiteRecords(project)).Content().Title);
    }

    [Fact]
    public void Sending_the_same_record_again_changes_nothing()
    {
        var store = new SiteRecords(company.Folder);
        var ids = new HashSet<string> { project };
        var first = store.Exchange(new(0, [Snag("Crack")]), "site", ids);
        Assert.Equal(first.Since, store.Exchange(new(0, [Snag("Crack")]), "site", ids).Since);
    }

    [Fact]
    public void The_later_change_stands_and_the_other_is_kept()
    {
        var store = new SiteRecords(company.Folder);
        var ids = new HashSet<string> { project };
        var first = Assert.Single(store.Exchange(new(0, [Snag("One", 1000)]), "site", ids).Records);
        store.Exchange(new(0, [Snag("Two", 3000, first.Revision)]), "site", ids);
        // Another device changed the first state earlier, but sends it later.
        var late = store.Exchange(new(first.Revision, [Snag("Older", 2000, first.Revision)]), "site", ids);
        Assert.Equal("Two", Assert.Single(late.Records).Content().Title);
        using var db = new SqliteConnection($"Data Source={Path.Combine(company.Folder, SiteRecords.FileName)};Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT count(*) FROM superseded WHERE payload LIKE '%Older%' OR payload LIKE '%One%'";
        Assert.Equal(2L, command.ExecuteScalar());
    }

    [Fact]
    public void A_change_made_on_site_meanwhile_is_not_overwritten_by_the_office()
    {
        var store = new SiteRecords(company.Folder);
        var ids = new HashSet<string> { project };
        var read = Assert.Single(store.Exchange(new(0, [Snag("One")]), "site", ids).Records);
        store.Exchange(new(0, [Snag("Two", 2000, read.Revision)]), "site", ids);
        Assert.Throws<InvalidOperationException>(() => store.Save(read with { Payload = Payload("Office") }, "admin"));
    }

    [Fact]
    public void A_deleted_record_reaches_the_other_devices()
    {
        var store = new SiteRecords(company.Folder);
        var ids = new HashSet<string> { project };
        var first = store.Exchange(new(0, [Snag("One")]), "site", ids);
        store.Exchange(new(0, [Snag("One", 2000, first.Since) with { Deleted = true }]), "site", ids);
        Assert.Empty(store.For(project));
        Assert.True(Assert.Single(store.Exchange(new(first.Since, []), "site", ids).Records).Deleted);
    }

    [Fact]
    public void A_device_ahead_of_a_restored_store_gets_everything()
    {
        var store = new SiteRecords(company.Folder);
        var ids = new HashSet<string> { project };
        store.Exchange(new(0, [Snag("One")]), "site", ids);
        Assert.Single(store.Exchange(new(99, []), "site", ids).Records);
    }

    [Fact]
    public async Task Viewers_other_projects_and_damaged_records_are_refused()
    {
        using var server = Start();
        var viewer = await Connect(server, "viewer");
        await Assert.ThrowsAsync<InvalidOperationException>(() => viewer.ExchangeSite(new(0, [])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => viewer.SiteProjects());
        var site = await Connect(server);
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.ExchangeSite(new(0, [Snag("One") with { Project = "other" }])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.ExchangeSite(new(0, [Snag("One") with { Payload = "not json" }])));
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.ExchangeSite(new(0, [Snag("One") with { Payload = "{}" }])));
        Assert.Empty(new SiteRecords(company.Folder).For(project));
    }

    [Fact]
    public async Task The_site_gets_the_frozen_agreement_and_what_was_billed()
    {
        var bill = SiteProjects.Take(workbook, file, project, Measured(new BillItem("w-1", "excavation", [Row("r1", "2", "3", "2", "1")])));
        workbook.FinaliseBill(file, project, bill, "Synthetic Certifier");
        using var server = Start();
        var sent = Assert.Single(await (await Connect(server)).SiteProjects());
        Assert.Equal(project, sent.Id);
        var agreement = Assert.Single(sent.Agreements);
        Assert.Equal(2, agreement.NextBill);
        var excavation = agreement.Works.Single(work => work.SourceId == "w-1");
        Assert.Equal((12m, 1200m, 50m), (excavation.PreviousQuantity, excavation.PreviousAmount, excavation.AgreedQuantity!.Value));
        Assert.Equal(["Length", "Breadth", "Depth"], excavation.Fields);
        var plaster = agreement.Works.Single(work => work.SourceId == "w-2");
        Assert.Equal(10.76391m, decimal.Round(plaster.Factor, 5));
        Assert.Equal(1200m, Assert.Single(sent.Bills).Amount);
    }

    [Fact]
    public void A_site_bill_becomes_a_draft_the_office_certifies()
    {
        var bill = SiteProjects.Take(workbook, file, project, Measured(new BillItem("w-2", "wall", [Row("r1", "1", "10 ft", "10.5 ft")])));
        Assert.False(bill.Final);
        var agreement = workbook.BillAgreement(file, project, bill);
        var line = BillPricing.Calculate(bill, agreement, workbook.ReadBills(file, project)).Single(item => item.SourceId == "w-2");
        Assert.Equal(105m, decimal.Round(line.ThisQuantity!.Value, 6));
        Assert.Equal(4200m, line.ThisAmount);
        // A second one waits until this draft is dealt with.
        Assert.Throws<InvalidOperationException>(() => SiteProjects.Take(workbook, file, project,
            Measured(new BillItem("w-1", "excavation", [Row("r1", "1", "1", "1", "1")]))));
    }

    [Fact]
    public void Measurements_outside_the_agreement_leave_no_bill_behind()
    {
        Assert.Throws<ArgumentException>(() => SiteProjects.Take(workbook, file, project, Measured(new BillItem("other", "count", [Row("r1", "1", "", "")]))));
        Assert.Throws<InvalidDataException>(() => SiteProjects.Take(workbook, file, project, Measured()));
        Assert.Empty(workbook.ReadBills(file, project));
    }

    [Fact]
    public void A_bill_taken_by_the_office_cannot_be_changed_on_site()
    {
        var store = new SiteRecords(company.Folder);
        var ids = new HashSet<string> { project };
        var read = Assert.Single(store.Exchange(new(0, [Measured(new BillItem("w-2", "wall", [Row("r1", "1", "1", "1")]))]), "site", ids).Records);
        var taken = store.Save(read with { Locked = true, Payload = Payload("RA bill 1", "Taken") }, "admin");
        var reply = store.Exchange(new(taken.Revision, [read with { Changed = long.MaxValue, Payload = Payload("Changed") }]), "site", ids);
        Assert.Equal("Taken", Assert.Single(reply.Records).Content().Status);
        Assert.True(reply.Records[0].Locked);
    }

    [Fact]
    public void A_contractors_phone_bill_is_priced_here_and_can_be_returned_first()
    {
        var records = new SiteRecords(company.Folder);
        // COBIT's phone app adds when it sent the bill. A rate that came along must not count.
        var items = new[] { new { SourceId = "w-1", Template = "excavation", Rate = 999m, Rows = new[] { Row("r-1", "2", "3", "2", "1.5") } } };
        var source = new { Contractor = Builder, AgreementVersion = "", BillDate = "2026-12-25", Sent = 42, Items = items };
        var sent = new SiteRecord("cobit-1", project, SiteProjects.BillKind, 1000, "", false, 0, Payload("RA Bill 1, Synthetic", "Sent", source));
        var held = Assert.Single(records.Exchange(new(0, [sent]), "site", new HashSet<string> { project }).Records);
        var returned = records.Save(held with { Payload = (held.Content() with { Status = "Returned to site", Reply = "Check" }).Text() }, "admin");
        Assert.False(returned.Locked);
        Assert.Equal(42, JsonDocument.Parse(returned.Payload).RootElement.GetProperty("Source").GetProperty("Sent").GetInt32());
        var bill = SiteProjects.Take(workbook, file, project, returned);
        var line = BillPricing.Calculate(bill, workbook.BillAgreement(file, project, bill), workbook.ReadBills(file, project)).Single(one => one.SourceId == "w-1");
        Assert.Equal(18m, line.ThisQuantity);
        Assert.Equal(1800m, line.ThisAmount);
    }

    [Fact]
    public void Site_records_are_in_the_company_backup()
    {
        new SiteRecords(company.Folder).Exchange(new(0, [Snag("One")]), "site", new HashSet<string> { project });
        var zip = Path.Combine(folder, "backup.zip");
        CompanyBackup.Create(company, zip);
        var restored = Path.Combine(folder, "restored");
        CompanyBackup.Restore(zip, restored);
        Assert.Single(new SiteRecords(restored).For(project));
    }

    [Fact]
    public async Task Records_of_a_project_the_user_may_not_reach_are_hidden()
    {
        using var server = Start();
        var site = await Connect(server);
        var record = Assert.Single((await site.ExchangeSite(new(0, [Snag("One")]))).Records);
        new ProjectAccess(company.Folder).Set(project, ["viewer"]);

        Assert.Empty(await site.SiteProjects());
        Assert.Empty((await site.ExchangeSite(new(0, []))).Records);
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.SaveSite(record with { Payload = Payload("One", "Closed") }));
        Assert.Single(await (await Connect(server, "admin")).SiteRecords(project));
    }
}
