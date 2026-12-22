using System.Net.Http.Json;

namespace Esti.Infrastructure;

/// <summary>The one row of shared company records. Staff read it; managers change it.</summary>
public sealed partial class OnlineLink
{
    private const string CompanyTable = "rest/v1/esti_company";

    public async Task<(string Content, int Revision)?> ReadCompany()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, $"{CompanyTable}?select=content,revision&id=eq.1"));
        using var reply = await Send(request);
        if (reply.RootElement.GetArrayLength() == 0) return null;
        var row = reply.RootElement[0];
        return (row.GetProperty("content").GetString() ?? "", row.GetProperty("revision").GetInt32());
    }

    /// <param name="revision">The revision these records build on; 0 when none are shared yet.</param>
    public async Task WriteCompany(string content, int revision)
    {
        if (content.Length > 28_000_000) throw new ArgumentException("The company records and logos are too large to share.");
        using var request = revision == 0
            ? new HttpRequestMessage(HttpMethod.Post, new Uri(address, CompanyTable))
                { Content = JsonContent.Create(new { id = 1, content }) }
            : new HttpRequestMessage(HttpMethod.Patch, new Uri(address, $"{CompanyTable}?id=eq.1&revision=eq.{revision}&select=revision"))
                { Content = JsonContent.Create(new { content, revision = revision + 1 }) };
        request.Headers.Add("Prefer", "return=representation");
        using var reply = await Send(request);
        if (reply.RootElement.GetArrayLength() == 0)
            throw new InvalidOperationException("Another PC changed the shared company records just now. Sync again.");
    }
}
