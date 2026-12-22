using System.Net;
using System.Text;
using Xunit;

namespace Esti.Infrastructure.Tests;

public sealed class SharedProjectTests
{
    private sealed class Stub(List<string> seen, string changed) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Patch) seen.Add(Uri.UnescapeDataString(request.RequestUri.Query));
            var body = path.StartsWith("/auth/", StringComparison.Ordinal) ? "{\"access_token\":\"t\",\"user\":{\"app_metadata\":{}}}"
                : path.EndsWith("esti_staff", StringComparison.Ordinal) ? "[{\"email\":\"staff@example.test\",\"role\":\"estimator\"}]"
                : changed;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static async Task<OnlineLink> Link(List<string> seen, string changed)
    {
        var link = new OnlineLink(new HttpClient(new Stub(seen, changed)), "http://192.168.1.10:8000", "sb_publishable_test",
            "staff@example.test", "synthetic-pass-1");
        await link.SignIn();
        return link;
    }

    [Fact]
    public async Task CheckOutTakesOnlyAFreeOrOwnProjectAndCheckInNeedsTheHolder()
    {
        var seen = new List<string>();
        var link = await Link(seen, "[{\"content\":\"AQID\",\"revision\":3}]");
        Assert.Equal(UserRole.Estimator, link.Role);
        Assert.True(link.CanEdit);
        Assert.False(link.CanManage);
        var (content, revision) = await link.CheckOut("p1");
        Assert.Equal(new byte[] { 1, 2, 3 }, content);
        await link.CheckIn("p1", "P-1", "Synthetic hall", [4], revision);
        Assert.Contains("or=(held_by.is.null,held_by.eq.\"staff@example.test\")", seen[0]);
        Assert.Contains("id=eq.p1&held_by=eq.staff@example.test&revision=eq.3", seen[1]);
    }

    [Fact]
    public async Task ARefusedChangeIsReported()
    {
        var link = await Link([], "[]");
        await Assert.ThrowsAsync<InvalidOperationException>(() => link.CheckOut("p1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => link.CheckIn("p1", "P-1", "Synthetic hall", [4], 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => link.Release("p1"));
    }

    [Theory]
    [InlineData("http://esti-server:8000", true)]
    [InlineData("http://10.0.0.5:8000", true)]
    [InlineData("http://8.8.8.8", false)]
    [InlineData("http://example.test", false)]
    public void UnencryptedAddressesStayOnTheOfficeNetwork(string address, bool allowed)
    {
        var refused = Record.Exception(() => new OnlineLink(new HttpClient(), address, "k", "a@example.test", "p"));
        Assert.Equal(allowed, refused is null);
    }
}
