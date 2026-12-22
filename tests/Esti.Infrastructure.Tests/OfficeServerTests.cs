using System.Net;
using Esti.Domain;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class OfficeServerTests : IDisposable
{
    private const string Password = "synthetic-pass-1";
    private readonly string directory = Directory.CreateTempSubdirectory("esti-office-").FullName;

    [Fact]
    public async Task OneUserAtATimeChecksAProjectOutAndBackIn()
    {
        var company = new CompanyWorkspace(Path.Combine(directory, "company"), Path.Combine(directory, "company", "Projects"));
        Directory.CreateDirectory(company.Folder);
        company.Create();
        var accounts = new CompanyAccounts(company.Folder);
        accounts.Add("Asha", Password, true);
        accounts.Add("Ravi", Password, false);
        var store = new SqliteProjectWorkbook();
        var shared = company.NewProjectPath("P-1");
        var project = store.Create(shared, new("P-1", "Synthetic hall", "", ""));
        using var server = new OfficeServer(company);
        server.Start(IPAddress.Loopback, 0);
        OfficeClient Client(string user, string password = Password, string? code = null) =>
            new("127.0.0.1", server.Port, code ?? server.Code.ToLowerInvariant(), user, password);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Client("Asha", code: "0000-0000-0000-0000-0000").Projects());
        await Assert.ThrowsAsync<InvalidOperationException>(() => Client("Asha", "wrong-password").Projects());
        Assert.Equal("Synthetic hall", Assert.Single(await Client("Asha").Projects()).Name);

        var copy = Path.Combine(directory, "ravi", "copy.esti");
        await Client("Ravi").CheckOut(project.Id, copy);
        Assert.Equal("Ravi", Assert.Single(await Client("Asha").Projects()).HeldBy);
        var other = Path.Combine(directory, "asha.esti");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Client("Asha").CheckOut(project.Id, other));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Client("Asha").CheckIn(project.Id, copy));

        var mine = store.Open(copy);
        store.Save(copy, mine with { Details = mine.Details with { Name = "Synthetic hall, revised" } });
        await Client("Ravi").CheckIn(project.Id, copy);
        Assert.False(File.Exists(copy));
        Assert.Equal("Synthetic hall, revised", store.Open(shared).Details.Name);
        Assert.Single(Directory.GetFiles(Path.Combine(company.Folder, OfficeServer.BackupFolder)));
        Assert.Equal("", Assert.Single(await Client("Asha").Projects()).HeldBy);
        Assert.Contains(new CompanyDatabase(company.Folder).Activity(), entry => entry is { User: "Ravi", Action: "Checked in" });
    }

    [Fact]
    public async Task ADifferentProjectCannotBeCheckedInAndAnAdministratorCanFreeOne()
    {
        var company = new CompanyWorkspace(Path.Combine(directory, "office"), Path.Combine(directory, "office", "Projects"));
        Directory.CreateDirectory(company.Folder);
        company.Create();
        var accounts = new CompanyAccounts(company.Folder);
        accounts.Add("Asha", Password, true);
        accounts.Add("Ravi", Password, false);
        var store = new SqliteProjectWorkbook();
        var project = store.Create(company.NewProjectPath("P-2"), new("P-2", "Synthetic school", "", ""));
        using var server = new OfficeServer(company);
        server.Start(IPAddress.Loopback, 0);
        var ravi = new OfficeClient("127.0.0.1", server.Port, server.Code, "Ravi", Password);

        var copy = Path.Combine(directory, "copy.esti");
        await ravi.CheckOut(project.Id, copy);
        var wrong = Path.Combine(directory, "wrong.esti");
        store.Create(wrong, new("X", "Another", "", ""));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ravi.CheckIn(project.Id, wrong));
        Assert.True(File.Exists(wrong));
        await new OfficeClient("127.0.0.1", server.Port, server.Code, "Asha", Password).Release(project.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ravi.CheckIn(project.Id, copy));
    }

    [Fact]
    public void SharingNeedsSignIn()
    {
        using var server = new OfficeServer(new CompanyWorkspace(directory, directory));
        Assert.Throws<InvalidOperationException>(() => server.Start(IPAddress.Loopback, 0));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, true);
    }
}
