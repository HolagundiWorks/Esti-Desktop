using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class CompanySyncTests
{
    private static OfficeContact Client(string id, string name, string phone = "") => new(name, Phone: phone) { Id = id };
    private static OfficeProfile Office(params OfficeContact[] clients) => new(new("Synthetic Office"), [], clients, []);

    [Fact]
    public void ChangesOnEitherSideAreKept()
    {
        var last = Office(Client("1", "Alpha"), Client("2", "Beta"));
        var local = Office(Client("1", "Alpha", "111"), Client("2", "Beta"), Client("3", "Gamma"));
        var shared = Office(Client("1", "Alpha"), Client("4", "Delta"));

        var (result, conflicts) = OfficeMerge.Merge(last, local, shared);

        Assert.Empty(conflicts);
        Assert.Equal(["Alpha", "Delta", "Gamma"], result.Clients.Select(item => item.Name));
        Assert.Equal("111", result.Clients[0].Phone);
    }

    [Fact]
    public void TheSharedRecordWinsWhenBothSidesChangedIt()
    {
        var (result, conflicts) = OfficeMerge.Merge(Office(Client("1", "Alpha")),
            Office(Client("1", "Alpha", "111")), Office(Client("1", "Alpha", "222")));

        Assert.Equal("222", Assert.Single(result.Clients).Phone);
        Assert.Equal(["Alpha"], conflicts);
    }

    private sealed class Database : HttpMessageHandler
    {
        public string? Content;
        public int Revision;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var path = request.RequestUri!.AbsolutePath;
            string body;
            if (path.StartsWith("/auth/", StringComparison.Ordinal)) body = "{\"access_token\":\"t\",\"user\":{\"app_metadata\":{\"esti_office\":true}}}";
            else
            {
                if (request.Method != HttpMethod.Get)
                {
                    using var sent = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancel));
                    Content = sent.RootElement.GetProperty("content").GetString();
                    Revision++;
                }
                body = Content is null ? "[]" : JsonSerializer.Serialize(new[] { new { content = Content, revision = Revision } });
            }
            return new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task ASecondPcReceivesWhatTheFirstSent()
    {
        var root = Directory.CreateTempSubdirectory("esti-sync-").FullName;
        try
        {
            var database = new Database();
            var link = new OnlineLink(new HttpClient(database), "https://example.test", "k", "office@example.test", "synthetic-pass-1");
            await link.SignIn();
            (CompanySync Sync, OfficeDirectory Office) Pc(string name)
            {
                var folder = Path.Combine(root, name);
                var office = new OfficeDirectory(Path.Combine(folder, "office.json"));
                return (new CompanySync(folder, office), office);
            }
            var first = Pc("first");
            var second = Pc("second");
            first.Office.Save(Office(Client("1", "Alpha")));

            Assert.True((await first.Sync.Run(link, "db")).Sent);
            var received = await second.Sync.Run(link, "db");

            Assert.True(received.Received);
            Assert.False(received.Sent);
            Assert.Equal("Alpha", Assert.Single(second.Office.Read().Clients).Name);
            var again = await first.Sync.Run(link, "db");
            Assert.False(again.Received || again.Sent);
            Assert.Equal(1, database.Revision);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
