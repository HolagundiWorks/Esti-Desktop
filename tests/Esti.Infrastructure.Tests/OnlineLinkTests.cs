using System.Net;
using System.Text;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class OnlineLinkTests
{
    private sealed class Stub(Func<HttpRequestMessage, string, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var (status, body) = answer(request, request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancel));
            return new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static OnlineLink Link(Func<HttpRequestMessage, string, (HttpStatusCode, string)> answer, string key = "sb_publishable_test") =>
        new(new HttpClient(new Stub(answer)), "https://example.test", key, "Builder@Example.test", "synthetic-pass-1");

    [Fact]
    public async Task AContractorSendsOnlyAsThemselves()
    {
        var sent = "";
        var link = Link((request, body) =>
        {
            if (request.RequestUri!.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal))
                return (HttpStatusCode.OK, """{"access_token":"t","user":{"app_metadata":{}}}""");
            Assert.Equal("Bearer t", request.Headers.Authorization!.ToString());
            sent = body;
            return (HttpStatusCode.Created, "");
        });
        await link.SignIn();
        await link.Upload("someone.else@example.test", "bid.estibid", [1, 2, 3]);
        Assert.False(link.IsOffice);
        Assert.Contains("\"party\":\"builder@example.test\"", sent);
        Assert.Contains("\"from_office\":false", sent);
    }

    [Fact]
    public async Task TheOfficeReadsAndDownloads()
    {
        var link = Link((request, _) => request.RequestUri!.AbsolutePath.StartsWith("/auth/", StringComparison.Ordinal)
            ? (HttpStatusCode.OK, """{"access_token":"t","user":{"app_metadata":{"esti_office":true}}}""")
            : request.RequestUri.Query.Contains("select=content")
                ? (HttpStatusCode.OK, """[{"content":"AQID"}]""")
                : (HttpStatusCode.OK, """[{"id":"6f9619ff-8b86-d011-b42d-00c04fc964ff","party":"a@example.test","from_office":false,"name":"bid.estibid","sent_at":"2026-12-22T10:00:00+00:00"}]"""));
        await link.SignIn();
        Assert.True(link.IsOffice);
        var document = Assert.Single(await link.Documents());
        Assert.Equal("bid.estibid", document.Name);
        Assert.Equal(new byte[] { 1, 2, 3 }, await link.Download(document.Id));
    }

    [Fact]
    public async Task SecretKeysPlainAddressesAndRefusalsAreRejected()
    {
        var serviceRole = "eyJh." + Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"role":"service_role"}""")).TrimEnd('=') + ".sig";
        Assert.Throws<ArgumentException>(() => Link((_, _) => default, "sb_secret_abc"));
        Assert.Throws<ArgumentException>(() => Link((_, _) => default, serviceRole));
        Assert.Throws<ArgumentException>(() => new OnlineLink(new HttpClient(), "http://example.test", "k", "a@example.test", "p"));
        Assert.Throws<ArgumentException>(() => OnlineLink.SetupScript("a'; drop table x;--@example.test"));
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Link((_, _) => (HttpStatusCode.BadRequest, """{"error_description":"Invalid login credentials"}""")).SignIn());
        Assert.Contains("Invalid login credentials", refused.Message);
    }
}
