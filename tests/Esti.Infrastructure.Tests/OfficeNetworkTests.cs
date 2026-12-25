using System.Net;
using Esti.Domain;
using Esti.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>A server and its clients on this PC only, with synthetic users and projects.</summary>
public sealed class OfficeNetworkTests : IDisposable
{
    private const string Password = "synthetic-password";
    private readonly string folder = Directory.CreateTempSubdirectory("esti-office-test-").FullName;
    private readonly SqliteProjectWorkbook workbook = new();
    private readonly CompanyWorkspace company;
    private readonly string projectFile;

    public OfficeNetworkTests()
    {
        company = new(Path.Combine(folder, "company"), Path.Combine(folder, "company", "Projects"));
        company.Create();
        var accounts = new CompanyAccounts(company.Folder);
        accounts.Add("admin", Password, UserRole.Administrator);
        accounts.Add("first", Password, UserRole.Estimator);
        accounts.Add("second", Password, UserRole.Estimator);
        accounts.Add("viewer", Password, UserRole.Viewer);
        projectFile = company.NewProjectPath("Synthetic");
        workbook.Create(projectFile, new ProjectDetails("P-1", "Synthetic", "", ""));
    }

    private OfficeServer Start() => new(company, workbook, IPAddress.Loopback, 0);

    private static Task<OfficeClient> Connect(OfficeServer server, string user) =>
        OfficeClient.SignIn("127.0.0.1", server.Port, server.Fingerprint, user, Password);

    private string Rename(byte[] file, string name)
    {
        var copy = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".esti");
        File.WriteAllBytes(copy, file);
        var project = workbook.Open(copy);
        workbook.Save(copy, project with { Details = project.Details with { Name = name } });
        SqliteConnection.ClearAllPools();
        return copy;
    }

    [Fact]
    public void Sharing_needs_sign_in()
    {
        var open = new CompanyWorkspace(Path.Combine(folder, "open"), Path.Combine(folder, "open", "Projects"));
        open.Create();
        Assert.Throws<InvalidOperationException>(() => new OfficeServer(open, workbook, IPAddress.Loopback, 0));
    }

    [Fact]
    public async Task A_client_confirms_the_fingerprint_and_signs_in()
    {
        using var server = Start();
        Assert.Equal(server.Fingerprint, await OfficeClient.ReadFingerprint("127.0.0.1", server.Port));
        var client = await Connect(server, "first");
        Assert.Equal(UserRole.Estimator, client.Role);
        Assert.Equal("Synthetic", Assert.Single(await client.Projects()).Name);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OfficeClient.SignIn("127.0.0.1", server.Port, server.Fingerprint, "first", "wrong-password"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OfficeClient.SignIn("127.0.0.1", server.Port, "0000", "first", Password));
    }

    [Fact]
    public async Task One_person_takes_a_project_out_and_sends_it_back()
    {
        using var server = Start();
        var first = await Connect(server, "first");
        var second = await Connect(server, "second");

        var file = await first.TakeOut("Synthetic");
        Assert.Equal("first", Assert.Single(await second.Projects()).TakenBy);
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.TakeOut("Synthetic"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.Return("Synthetic", file));
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.Release("Synthetic"));

        await first.Return("Synthetic", File.ReadAllBytes(Rename(file, "Changed by first")));
        Assert.Equal("", Assert.Single(await second.Projects()).TakenBy);
        Assert.Equal("Changed by first", workbook.OpenReadOnly(projectFile).Project.Details.Name);
        Assert.Single(Directory.GetFiles(Path.Combine(company.Folder, "server-backups")));
    }

    [Fact]
    public async Task A_copy_changed_on_the_server_is_not_overwritten()
    {
        using var server = Start();
        var client = await Connect(server, "first");
        var file = await client.TakeOut("Synthetic");
        var project = workbook.Open(projectFile);
        workbook.Save(projectFile, project with { Details = project.Details with { Name = "Changed on the server" } });
        SqliteConnection.ClearAllPools();

        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Return("Synthetic", file));
        Assert.Equal("Changed on the server", workbook.OpenReadOnly(projectFile).Project.Details.Name);
    }

    [Fact]
    public async Task A_viewer_reads_and_other_files_are_refused()
    {
        using var server = Start();
        var viewer = await Connect(server, "viewer");
        Assert.NotEmpty(await viewer.Read("Synthetic"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => viewer.TakeOut("Synthetic"));

        var client = await Connect(server, "first");
        await client.TakeOut("Synthetic");
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Return("Synthetic", [1, 2, 3]));
        var other = Path.Combine(folder, "other.esti");
        workbook.Create(other, new ProjectDetails("P-2", "Other", "", ""));
        SqliteConnection.ClearAllPools();
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Return("Synthetic", File.ReadAllBytes(other)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Add("..\\escape", File.ReadAllBytes(other)));
        await client.Add("Other", File.ReadAllBytes(other));
        Assert.Equal(2, (await client.Projects()).Count);
    }

    [Fact]
    public async Task Repeated_wrong_passwords_lock_sign_in_for_a_while()
    {
        using var server = Start();
        Task<OfficeClient> Try(string password) =>
            OfficeClient.SignIn("127.0.0.1", server.Port, server.Fingerprint, "first", password);
        for (var guess = 0; guess < 5; guess++)
            await Assert.ThrowsAsync<InvalidOperationException>(() => Try("wrong-password"));
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Try(Password));
        Assert.Contains("Too many", refused.Message);
    }

    [Fact]
    public async Task Removing_a_user_ends_their_session()
    {
        using var server = Start();
        var client = await Connect(server, "second");
        new CompanyAccounts(company.Folder).Remove("second");
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.Projects());
    }

    [Fact]
    public async Task A_limited_project_is_hidden_from_other_users()
    {
        using var server = Start();
        var access = new ProjectAccess(company.Folder);
        var id = workbook.OpenReadOnly(projectFile).Project.Id;
        var (admin, first, second) = (await Connect(server, "admin"), await Connect(server, "first"), await Connect(server, "second"));

        access.Set(id, ["First"]);
        Assert.Single(await admin.Projects());
        Assert.Single(await first.Projects());
        Assert.Empty(await second.Projects());
        await first.TakeOut("Synthetic");
        foreach (var refused in new Func<Task>[] { () => second.Read("Synthetic"), () => second.TakeOut("Synthetic"), () => second.Release("Synthetic") })
            Assert.DoesNotContain("first", (await Assert.ThrowsAsync<InvalidOperationException>(refused)).Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.Add("Synthetic", File.ReadAllBytes(projectFile)));

        access.Set(id, []);
        Assert.Empty(await first.Projects());
        Assert.Single(await admin.Projects());
        access.Set(id, null);
        Assert.Single(await second.Projects());

        File.WriteAllText(Path.Combine(company.Folder, ProjectAccess.FileName), "{ damaged");
        await Assert.ThrowsAsync<InvalidOperationException>(() => second.Projects());
    }

    [Fact]
    public void Removing_a_user_takes_away_their_project_access()
    {
        var access = new ProjectAccess(company.Folder);
        access.Set("p", ["first", "second"]);
        var accounts = new CompanyAccounts(company.Folder);
        accounts.Remove("second");
        Assert.Equal(["first"], access.Read()["p"]);
        accounts.TurnOff();
        Assert.Empty(access.Read()["p"]);
    }

    [Fact]
    public async Task Activity_is_kept_after_the_server_stops_and_in_a_backup()
    {
        using (var server = Start())
        {
            var first = await Connect(server, "first");
            var file = await first.TakeOut("Synthetic");
            await first.Return("Synthetic", file);
            await first.TakeOut("Synthetic");
            await (await Connect(server, "admin")).Release("Synthetic");
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                OfficeClient.SignIn("127.0.0.1", server.Port, server.Fingerprint, "secret typed here", "wrong-password"));
        }
        var events = new OfficeLog(company.Folder).Latest(20);
        Assert.Equal(["Failed sign-in", "Released for first", "Signed in", "Took out", "Sent back", "Took out", "Signed in"],
            events.Select(item => item.Action));
        Assert.Equal("", events[0].User);
        Assert.Equal(("first", "Synthetic", "127.0.0.1"), (events[3].User, events[3].Project, events[3].From));

        new ProjectAccess(company.Folder).Set("p", ["first"]);
        var zip = Path.Combine(folder, "backup.zip");
        CompanyBackup.Create(company, zip);
        var restored = Path.Combine(folder, "restored");
        CompanyBackup.Restore(zip, restored);
        Assert.Equal(events.Count, new OfficeLog(restored).Latest(20).Count);
        Assert.Equal(["first"], new ProjectAccess(restored).Read()["p"]);
    }

    private static OfficeContact Contact(string id, string name, string logo = "") => new(name) { Id = id, Number = "N-" + id, Logo = logo };

    [Fact]
    public async Task Company_records_reach_a_connected_pc_and_follow_changes()
    {
        var main = new OfficeDirectory(Path.Combine(company.Folder, "office.json"));
        var image = Path.Combine(folder, "logo.png");
        File.WriteAllBytes(image, [1, 2, 3]);
        var logo = main.ImportLogo(image);
        main.Save(new(new("Synthetic Office") { Logo = logo }, ["Engineer"], [Contact("c1", "Client one")], [Contact("k1", "Builder one")]));
        var line = new ContractorRateLine("1.1", "Work", "m3", 100.25m);
        new ContractorRateStore(Path.Combine(company.Folder, "contractor-rates.json")).Publish("k1", "", [line], 0);
        Directory.CreateDirectory(Path.Combine(company.Folder, "RateCards"));
        File.WriteAllText(Path.Combine(company.Folder, "RateCards", "2026-Q2.json"),
            System.Text.Json.JsonSerializer.Serialize(new RateCardReview("2026-Q2", "2026-Q1", 0, [])));

        var other = Directory.CreateDirectory(Path.Combine(folder, "other-pc")).FullName;
        var there = new OfficeDirectory(Path.Combine(other, "office.json"));
        there.Save(new(new("Before"), [], [], []));
        static MapperGroup Group(string name) => new(name, [], []);
        new MapperGroupStore(Path.Combine(company.Folder, OfficeRecords.MapperGroupsFile)).Save(Group("Office group"));
        new LinkChainStore(Path.Combine(company.Folder, OfficeRecords.LinkChainsFile)).Save(new("Finishes", false, [new("Plaster", "wall", -1, 1, LinkOpenings.ThisFace)]));
        var groups = new MapperGroupStore(Path.Combine(other, OfficeRecords.MapperGroupsFile));
        groups.Save(Group("Own group"));
        using var server = Start();
        var client = await Connect(server, "first");

        var content = await client.Records("");
        Assert.Empty(OfficeRecords.Apply(other, content!, client.Fingerprint, client.Address));
        Assert.Equal("Client one", Assert.Single(there.Read().Clients).Name);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(there.LogoPath(there.Read().Company.Logo)!));
        var rates = new ContractorRateStore(Path.Combine(other, "contractor-rates.json"));
        Assert.Equal(100.25m, Assert.Single(Assert.Single(rates.Versions("k1")).Lines).Rate);
        Assert.True(File.Exists(Path.Combine(other, "RateCards", "2026-Q2.json")));
        string[] Kept(string name) => Directory.GetFiles(Path.Combine(other, OfficeRecords.KeptFolder), name, SearchOption.AllDirectories);
        Assert.Contains("Before", File.ReadAllText(Assert.Single(Kept("office.json"))));
        Assert.Equal("Office group", Assert.Single(groups.Read()).Name);
        Assert.Contains("Own group", File.ReadAllText(Assert.Single(Kept(OfficeRecords.MapperGroupsFile))));
        Assert.Equal("Finishes", Assert.Single(new LinkChainStore(Path.Combine(other, OfficeRecords.LinkChainsFile)).Read()).Name);

        // Nothing is sent while nothing changed; a change in ARTO Administration then arrives, and no second copy is set aside.
        var held = OfficeRecords.Link(other)!.Version;
        Assert.Null(await client.Records(held));
        main.Update(profile => profile with { Clients = [.. profile.Clients, Contact("c2", "Client two")] });
        File.WriteAllText(Path.Combine(other, "RateCards", "2026-Q2.json"),
            System.Text.Json.JsonSerializer.Serialize(new RateCardReview("2026-Q2", "2026-Q1", 5, [])));
        Assert.Equal(["2026-Q2"], OfficeRecords.Apply(other, (await client.Records(held))!, client.Fingerprint, client.Address));
        Assert.Equal(2, there.Read().Clients.Length);
        Assert.Single(Directory.GetDirectories(Path.Combine(other, OfficeRecords.KeptFolder)));

        OfficeRecords.Unlink(other);
        Assert.Null(OfficeRecords.Link(other));
        Assert.Equal(2, there.Read().Clients.Length);
    }

    [Fact]
    public void A_server_without_libraries_leaves_them_and_the_first_with_them_sets_them_aside()
    {
        var other = Directory.CreateDirectory(Path.Combine(folder, "other-pc")).FullName;
        var groups = new MapperGroupStore(Path.Combine(other, OfficeRecords.MapperGroupsFile));
        groups.Save(new("Own group", [], []));
        var records = new OfficeRecords(OfficeProfile.Empty with { Company = new("Synthetic Office") }, [], [], []);
        static byte[] Bytes(OfficeRecords value) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(value);
        OfficeRecords.Apply(other, Bytes(records), "F", "server");
        Assert.False(OfficeRecords.Link(other)!.Libraries);
        Assert.Equal("Own group", Assert.Single(groups.Read()).Name);

        OfficeRecords.Apply(other, Bytes(records with { MappedItems = [], MapperGroups = [], LinkChains = [] }), "F", "server");
        Assert.True(OfficeRecords.Link(other)!.Libraries);
        Assert.Empty(groups.Read());
        Assert.Contains("Own group", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(other, OfficeRecords.KeptFolder), "*", SearchOption.AllDirectories))));
        Assert.Throws<InvalidDataException>(() => OfficeRecords.Apply(other, Bytes(records with { LinkChains = [new("", false, [])] }), "F", "server"));
    }

    [Fact]
    public async Task Rates_are_published_on_the_server_without_overwriting_newer_ones()
    {
        new OfficeDirectory(Path.Combine(company.Folder, "office.json")).Save(new(new("Synthetic Office"), [], [], [Contact("k1", "Builder one")]));
        using var server = Start();
        var first = await Connect(server, "first");
        ContractorRateLine[] lines = [new("1.1", "Work", "m3", 90m)];
        Assert.Equal(1, await first.PublishRates("k1", new("agreed", lines, 0)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.PublishRates("k1", new("", lines, 0)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.PublishRates("unknown", new("", lines, 0)));
        var viewer = await Connect(server, "viewer");
        await Assert.ThrowsAsync<InvalidOperationException>(() => viewer.PublishRates("k1", new("", lines, 1)));
        Assert.Single(new ContractorRateStore(Path.Combine(company.Folder, "contractor-rates.json")).Versions("k1"));
        Assert.Contains(new OfficeLog(company.Folder).Latest(9), item => item.Action == "Published rates v1 for Builder one");
    }

    [Fact]
    public void Records_that_are_damaged_or_for_the_main_pc_change_nothing()
    {
        var other = Directory.CreateDirectory(Path.Combine(folder, "other-pc")).FullName;
        var there = new OfficeDirectory(Path.Combine(other, "office.json"));
        there.Save(new(new("Before"), [], [], []));
        byte[] Records(Dictionary<string, byte[]> logos, OfficeProfile? profile = null) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            new OfficeRecords(profile ?? OfficeProfile.Empty, [], [], logos));
        foreach (var bad in new[] { "{}"u8.ToArray(), "x"u8.ToArray(), Records(new() { ["../escape.png"] = [1] }),
                     Records([], OfficeProfile.Empty with { Clients = [new("")] }) })
            Assert.Throws<InvalidDataException>(() => OfficeRecords.Apply(other, bad, "F", "server"));
        File.WriteAllText(Path.Combine(other, OfficeCertificate.FileName), "");
        Assert.Throws<InvalidOperationException>(() => OfficeRecords.Apply(other, Records([]), "F", "server"));
        Assert.Equal("Before", there.Read().Company.Name);
        Assert.Null(OfficeRecords.Link(other));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(folder, recursive: true);
    }
}
