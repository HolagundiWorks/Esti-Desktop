using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>
/// The office's side of the online sync, against a stand-in for Supabase with synthetic data. How conflicts are settled is
/// tested in tests/SiteSync, where the database does it.
/// </summary>
public sealed class OnlineOfficeTests : IDisposable
{
    private const string Password = "synthetic-password";
    private const string Key = "sb_publishable_synthetic";
    private readonly string folder = Directory.CreateTempSubdirectory("esti-online-test-").FullName;
    private readonly SqliteProjectWorkbook workbook = new();
    private readonly CompanyWorkspace company;
    private readonly CompanyAccounts accounts;
    private readonly SiteRecords store;
    private readonly string file;
    private readonly string project;
    private readonly StandIn online = new();

    public OnlineOfficeTests()
    {
        company = new(Path.Combine(folder, "company"), Path.Combine(folder, "company", "Projects"));
        company.Create();
        accounts = new(company.Folder);
        accounts.Add("admin", Password, UserRole.Administrator);
        accounts.Add("asha", Password, UserRole.Estimator);
        accounts.Add("ravi", Password, UserRole.Estimator);
        file = company.NewProjectPath("Synthetic");
        project = workbook.Create(file, new ProjectDetails("P-1", "Synthetic", "", "")).Id;
        store = new(company.Folder);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }

    private Task<OnlineOffice> Connect() =>
        OnlineOffice.Connect(company, workbook, "https://synthetic.supabase.co/", Key, "office@example.com", Password, online);

    private static string Payload(string title, string status = "Open", string reply = "") => JsonSerializer.Serialize(
        new { Title = title, Status = status, Date = "2026-12-25", Steps = new[] { "Closed" }, Details = Array.Empty<SiteDetail>(), Reply = reply, Source = new { } });

    private SiteRecord Snag(string title, string id = "snag-1", long changed = 1000, long revision = 0) =>
        new(id, project, "SNAG", changed, "", false, revision, Payload(title));

    // A phone on the office Wi-Fi.
    private SiteExchange OnWifi(long since, params SiteRecord[] records) => store.Exchange(new(since, records), "asha", new HashSet<string> { project });

    private string Title(string id = "snag-1") => store.For(project).Single(record => record.Id == id).Content().Title;

    [Fact]
    public async Task Nothing_leaves_the_office_until_a_project_is_put_online()
    {
        using var office = await Connect();
        OnWifi(0, Snag("Crack"));
        await office.Sync();
        Assert.Empty(online.Records);
        Assert.Empty(online.Projects);

        await office.PutOnline(project, ["asha"]);
        await office.Sync();
        Assert.Equal("Crack", Assert.Single(online.Records).Value.Content().Title);
        Assert.Equal(["asha"], online.Projects[project]);
        Assert.Equal("asha", online.Senders.Single());
        Assert.Equal(0, store.WaitingCount());
    }

    [Fact]
    public async Task What_a_phone_changed_online_reaches_the_office_and_its_wifi()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        var seen = OnWifi(0, Snag("Crack")).Since;
        await office.Sync();
        online.Change("snag-1", record => record with { Payload = Payload("Wider crack"), By = "ravi" });
        await office.Sync();
        Assert.Equal("Wider crack", Title());
        Assert.Equal("Wider crack", Assert.Single(OnWifi(seen).Records).Content().Title);
        // It came from there, so it is not sent back.
        var changes = online.Last;
        await office.Sync();
        Assert.Equal(changes, online.Last);
    }

    [Fact]
    public async Task An_office_reply_goes_online_with_what_the_office_had_seen()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        OnWifi(0, Snag("Crack"));
        await office.Sync();
        online.Change("snag-1", record => record with { Payload = Payload("Wider crack") });
        await office.Sync();
        var held = Assert.Single(store.For(project));
        store.Save(held with { Payload = Payload("Wider crack", "Closed", "Done") }, "admin");
        await office.Sync();
        var stands = online.Records["snag-1"];
        Assert.Equal(("Closed", "Done"), (stands.Content().Status, stands.Content().Reply));
        Assert.Equal(2, online.Bases[^1]);
        Assert.Equal("Closed", Assert.Single(store.For(project)).Content().Status);
    }

    [Fact]
    public async Task A_change_made_while_the_internet_is_down_goes_out_later_in_order()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        await office.Sync();
        online.Down = true;
        var first = Assert.Single(OnWifi(0, Snag("One")).Records);
        OnWifi(first.Revision, Snag("Two", changed: 2000, revision: first.Revision));
        store.Save(Assert.Single(store.For(project)) with { Payload = Payload("Two", "Closed") }, "admin");
        await Assert.ThrowsAsync<IOException>(office.Sync);
        Assert.Equal(3, store.WaitingCount());

        online.Down = false;
        await office.Sync();
        // Each was changed from the one before it, though none had an answer when it was made.
        Assert.Equal([0L, 1L, 2L], online.Bases);
        Assert.Equal("Closed", online.Records["snag-1"].Content().Status);
        Assert.Equal(0, store.WaitingCount());
    }

    [Fact]
    public async Task A_bill_that_changed_online_meanwhile_is_not_locked()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        OnWifi(0, Snag("Bill as sent"));
        await office.Sync();
        online.Change("snag-1", record => record with { Payload = Payload("Bill corrected") });
        store.Save(Assert.Single(store.For(project)) with { Locked = true, Payload = Payload("Bill as sent", "Taken") }, "admin");
        await office.Sync();
        Assert.Contains("changed on site", Assert.Single(store.Waiting(refused: true)).Refused);
        // The state that stands online comes with the next sync.
        await office.Sync();
        var held = Assert.Single(store.For(project));
        Assert.Equal((false, "Bill corrected"), (held.Locked, held.Content().Title));
        store.DismissRefused();
        Assert.Empty(store.Waiting(refused: true));
    }

    [Fact]
    public async Task A_locked_bill_already_here_is_locked_online_too()
    {
        OnWifi(0, Snag("Bill"));
        store.Save(Assert.Single(store.For(project)) with { Locked = true }, "admin");
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        await office.Sync();
        Assert.True(online.Records["snag-1"].Locked);
        Assert.Empty(store.Waiting(refused: true));
    }

    [Fact]
    public async Task One_record_the_database_refuses_does_not_hold_back_the_others()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        online.Refused = "snag-2";
        OnWifi(0, Snag("One"), Snag("Two", "snag-2"), Snag("Three", "snag-3"));
        await office.Sync();
        Assert.Equal(["snag-1", "snag-3"], online.Records.Keys.Order());
        Assert.Equal("snag-2", Assert.Single(store.Waiting(refused: true)).Record.Id);
        Assert.Equal("Two", Title("snag-2"));
    }

    [Fact]
    public async Task Losing_the_office_role_refuses_nothing_and_says_so()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        await office.Sync();
        online.Office = false;
        OnWifi(0, Snag("One"));
        await Assert.ThrowsAnyAsync<InvalidOperationException>(office.Sync);
        Assert.Equal(1, store.WaitingCount());
        Assert.Empty(store.Waiting(refused: true));
    }

    [Fact]
    public async Task A_restored_or_replaced_database_gets_everything_again()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        OnWifi(0, Snag("One"), Snag("Two", "snag-2"));
        await office.Sync();
        online.Replace();
        await office.Sync();
        Assert.Equal(["One", "Two"], online.Records.Values.Select(record => record.Content().Title).Order());
        Assert.Equal(["asha"], online.Projects[project]);
        Assert.Equal(2, store.For(project).Count);
    }

    [Fact]
    public async Task Someone_removed_in_the_office_loses_the_project_online()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha", "ravi"]);
        new ProjectAccess(company.Folder).Set(project, ["asha", "ravi"]);
        await office.Sync();
        Assert.Equal(["asha", "ravi"], online.Projects[project]);
        new ProjectAccess(company.Folder).Set(project, ["asha"]);
        await office.Sync();
        Assert.Equal(["asha"], online.Projects[project]);
        accounts.Remove("asha");
        await office.Sync();
        Assert.Empty(online.Projects[project]);
    }

    [Fact]
    public async Task A_project_is_sent_again_only_when_it_changed()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        await office.Sync();
        await office.Sync();
        Assert.Equal(1, online.Published);
        var draft = workbook.SaveAgreement(file, project, new("Synthetic Builders", "2026-Q1", 0,
            [new("w-1", "1.1", "Excavation in ordinary soil", "cum", "Synthetic", [], 100m, null) { Quantity = 50 }]), false);
        workbook.SaveAgreement(file, project, draft, true);
        await office.Sync();
        Assert.Equal(2, online.Published);
    }

    [Fact]
    public async Task Taking_a_project_offline_keeps_its_later_changes_here()
    {
        using var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        await office.TakeOffline(project);
        OnWifi(0, Snag("One"));
        await office.Sync();
        Assert.Empty(online.Records);
        Assert.Equal("One", Title());
    }

    [Fact]
    public async Task The_sign_in_goes_on_after_a_restart_and_is_not_in_the_backup()
    {
        (await Connect()).Dispose();
        using (var again = OnlineOffice.Resume(company, workbook, online)!) await again.Sync();
        Assert.Equal(2, online.SignIns);
        Assert.DoesNotContain(Password, File.ReadAllText(Path.Combine(company.Folder, OnlineOffice.FileName)));

        var zip = Path.Combine(folder, "backup.zip");
        CompanyBackup.Create(company, zip);
        var restored = new CompanyWorkspace(Path.Combine(folder, "restored"), Path.Combine(folder, "restored", "Projects"));
        CompanyBackup.Restore(zip, restored.Folder);
        Assert.NotNull(OnlineOffice.Read(restored.Folder));
        Assert.Null(OnlineOffice.Resume(restored, workbook, online));
    }

    [Fact]
    public async Task Stopping_forgets_the_database_and_keeps_the_records()
    {
        var office = await Connect();
        await office.PutOnline(project, ["asha"]);
        OnWifi(0, Snag("One"));
        office.Dispose();
        OnlineOffice.Stop(company.Folder);
        Assert.Null(OnlineOffice.Read(company.Folder));
        Assert.Empty(store.OnlineProjects());
        Assert.Equal(0, store.WaitingCount());
        Assert.Equal("One", Title());
    }

    [Fact]
    public async Task Only_the_office_user_can_connect()
    {
        online.Office = false;
        await Assert.ThrowsAsync<OnlineSignInException>(Connect);
        Assert.Null(OnlineOffice.Read(company.Folder));
        Assert.Null(OnlineOffice.Resume(company, workbook, online));
    }

    [Fact]
    public void Secret_keys_and_open_connections_are_turned_away()
    {
        static string Token(string role) => $"e30.{Convert.ToBase64String(Encoding.UTF8.GetBytes($$"""{"role":"{{role}}"}""")).TrimEnd('=')}.synthetic";
        Assert.Contains("secret", Assert.Throws<ArgumentException>(() => OnlineClient.CheckedKey("sb_secret_" + "synthetic")).Message);
        Assert.Contains("secret", Assert.Throws<ArgumentException>(() => OnlineClient.CheckedKey(Token("service_role"))).Message);
        Assert.Throws<ArgumentException>(() => OnlineClient.CheckedKey("something"));
        Assert.Equal(Key, OnlineClient.CheckedKey($" {Key} "));
        Assert.Equal(Token("anon"), OnlineClient.CheckedKey(Token("anon")));
        Assert.Throws<ArgumentException>(() => OnlineClient.CheckedAddress("http://synthetic.supabase.co"));
        Assert.Throws<ArgumentException>(() => OnlineClient.CheckedAddress("synthetic"));
        Assert.Equal("https://synthetic.supabase.co/", OnlineClient.CheckedAddress("https://synthetic.supabase.co/rest/v1").ToString());
    }

    [Fact]
    public void A_store_made_before_the_online_sync_is_opened_with_its_records()
    {
        OnWifi(0, Snag("One"));
        using (var db = new SqliteConnection($"Data Source={Path.Combine(company.Folder, SiteRecords.FileName)};Pooling=False"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "DROP TABLE online_state; DROP TABLE online_project; DROP TABLE online_seen; DROP TABLE online_waiting; PRAGMA user_version=1";
            command.ExecuteNonQuery();
        }
        Assert.Equal("One", Title());
        Assert.Empty(store.OnlineProjects());
    }

    /// <summary>Answers as site-sync.sql does, but lets any change by someone up to date or not simply stand.</summary>
    private sealed class StandIn : HttpMessageHandler
    {
        public Dictionary<string, SiteRecord> Records { get; private set; } = [];
        public Dictionary<string, string[]> Projects { get; private set; } = [];
        public List<string> Senders { get; } = [];
        public List<long> Bases { get; } = [];
        public long Last { get; private set; }
        public int Published { get; private set; }
        public int SignIns { get; private set; }
        public bool Down { get; set; }
        public bool Office { get; set; } = true;
        public string? Refused { get; set; }
        private string store = "first";

        public void Replace() => (Records, Projects, Last, store) = ([], [], 0, "second");
        public void Change(string id, Func<SiteRecord, SiteRecord> change) => Records[id] = change(Records[id]) with { Revision = ++Last };

        private sealed class Refusal(string message) : Exception(message);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            if (Down) throw new HttpRequestException("synthetic");
            Assert.Equal(Key, request.Headers.GetValues("apikey").Single());
            var sent = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancel))!;
            var name = request.RequestUri!.Segments[^1];
            if (name == "token")
            {
                if (request.RequestUri.Query.Contains("refresh")) Assert.Equal($"refresh-{SignIns}", sent["refresh_token"]!.GetValue<string>());
                SignIns++;
                return Reply(new { access_token = $"access-{SignIns}", refresh_token = $"refresh-{SignIns}", expires_in = 3600 });
            }
            if (request.Headers.Authorization?.Parameter != $"access-{SignIns}") return Reply(new { code = "PGRST301", message = "JWT expired" }, HttpStatusCode.Unauthorized);
            try { return Answer(name, sent); }
            catch (Refusal error) { return Reply(new { code = "P0001", message = error.Message }, HttpStatusCode.BadRequest); }
        }

        private HttpResponseMessage Answer(string name, JsonNode sent)
        {
            if (name == "arto_me") return Reply(new { Name = "Office", Office });
            if (!Office) throw new Refusal("Only the office can do this.");
            switch (name)
            {
                case "arto_sync":
                    var request = sent["request"]!;
                    var records = request["Records"].Deserialize<SiteRecord[]>()!;
                    var since = request["Since"]!.GetValue<long>();
                    if (records.Any(record => record.Id == Refused)) throw new Refusal("A site record is not valid.");
                    if (records.Length > 0) Senders.Add(request["For"]!.GetValue<string>());
                    foreach (var record in records) Store(record with { By = Senders[^1], Locked = false });
                    return Reply(new OnlineAnswer(Last, store, Records.Values.Where(record => record.Revision > (since > Last ? 0 : since)
                        || records.Any(one => one.Id == record.Id)).OrderBy(record => record.Revision).ToArray()));
                case "arto_office_save":
                    var saved = sent["request"]!["Records"].Deserialize<SiteRecord[]>()!.Single();
                    if (saved.Locked != Records[saved.Id].Locked && saved.Revision != Records[saved.Id].Revision) throw new Refusal("This record changed on site. Reopen it.");
                    Store(saved);
                    return Reply(new[] { Records[saved.Id] });
                case "arto_office_publish":
                    Published++;
                    Projects[sent["content"]!["Id"]!.GetValue<string>()] = sent["people"].Deserialize<string[]>()!;
                    return new(HttpStatusCode.NoContent);
                case "arto_office_withdraw":
                    Projects.Remove(sent["project_id"]!.GetValue<string>());
                    return new(HttpStatusCode.NoContent);
                default: return Reply(new { code = "PGRST202", message = name }, HttpStatusCode.NotFound);
            }
        }

        private void Store(SiteRecord record)
        {
            Assert.True(Projects.ContainsKey(record.Project));
            Bases.Add(record.Revision);
            if (Records.TryGetValue(record.Id, out var held) && held.Payload == record.Payload && held.Locked == record.Locked && held.Deleted == record.Deleted) return;
            Records[record.Id] = record with { Revision = ++Last };
        }

        private static HttpResponseMessage Reply(object content, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(JsonSerializer.Serialize(content), Encoding.UTF8, "application/json") };
    }
}
