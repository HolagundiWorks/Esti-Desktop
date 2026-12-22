using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class RemoteRequestTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("esti-remote-").FullName;

    // Keeps the request table in memory, enough for one office and one remote user.
    private sealed class Database : HttpMessageHandler
    {
        public readonly List<JsonObject> Rows = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancel);
            var query = request.RequestUri!.Query;
            string answer;
            if (request.RequestUri.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal))
                answer = "{\"access_token\":\"t\",\"user\":{\"app_metadata\":{\"esti_office\":" + (body.Contains("office@") ? "true" : "false") + "}}}";
            else
            {
                lock (Rows)
                {
                    var at = query.IndexOf("id=eq.", StringComparison.Ordinal);
                    var found = Rows.Where(row => at < 0 || query[(at + 6)..].StartsWith(row["id"]!.ToString(), StringComparison.Ordinal))
                        .Where(row => !query.Contains("status=eq.pending") || row["status"]!.ToString() == "pending").ToList();
                    if (request.Method == HttpMethod.Post)
                    {
                        var row = JsonNode.Parse(body)!.AsObject();
                        row["status"] = "pending";
                        row["message"] = "";
                        row["created_at"] = DateTimeOffset.UtcNow.ToString("o");
                        Rows.Add(row);
                    }
                    else if (request.Method == HttpMethod.Patch)
                        foreach (var row in found)
                            foreach (var (name, value) in JsonNode.Parse(body)!.AsObject()) row[name] = value?.DeepClone();
                    else if (request.Method == HttpMethod.Delete)
                        foreach (var row in found) Rows.Remove(row);
                    answer = "[" + string.Join(",", request.Method == HttpMethod.Post ? [] : found.Select(row => row.ToJsonString())) + "]";
                }
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task ARemoteUserChecksOutAndInThroughTheOnlineDatabase()
    {
        var company = new CompanyWorkspace(Path.Combine(directory, "office"), Path.Combine(directory, "office", "Projects"));
        Directory.CreateDirectory(company.Folder);
        company.Create();
        var accounts = new CompanyAccounts(company.Folder);
        accounts.Add("Admin", "synthetic-pass-1", true);
        accounts.Add("remote@example.test", "synthetic-pass-2", false);
        var store = new SqliteProjectWorkbook();
        var project = store.Create(company.NewProjectPath("P-1"), new("P-1", "Synthetic hall", "", ""));
        var database = new Database();
        OnlineLink Link(string email) => new(new HttpClient(database), "https://example.test", "sb_publishable_test", email, "synthetic-pass-3");
        var office = Link("office@example.test");
        var remote = Link("remote@example.test");
        var stranger = Link("stranger@example.test");
        foreach (var link in new[] { office, remote, stranger }) await link.SignIn();
        using var server = new OfficeServer(company);

        async Task<byte[]?> Served(OnlineLink link, string action, byte[]? upload = null)
        {
            var asked = link.Ask(action, project.Id, upload, TimeSpan.FromSeconds(20), TimeSpan.FromMilliseconds(20));
            while (!asked.IsCompleted)
            {
                await server.AnswerOnline(office);
                await Task.Delay(10);
            }
            return await asked;
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => Served(stranger, "checkout"));
        var file = await Served(remote, "checkout");
        Assert.Equal("remote@example.test", new CompanyDatabase(company.Folder).Checkout(project.Id)!.User);
        await Served(remote, "checkin", file);
        Assert.Null(new CompanyDatabase(company.Folder).Checkout(project.Id));
        Assert.Empty(database.Rows);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            remote.Ask("projects", "", null, TimeSpan.Zero, TimeSpan.FromMilliseconds(1)));
        Assert.Empty(database.Rows);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(directory, true);
    }
}
