using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Esti.Infrastructure;

/// <summary>Something a remote user asks of the office server.</summary>
public sealed record RemoteRequest(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("party")] string Party,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("project")] string Project,
    [property: JsonPropertyName("computer")] string Computer,
    [property: JsonPropertyName("created_at")] DateTimeOffset CreatedAt);

/// <summary>
/// Requests from ESTI Connector to the office server, left in the online database because neither can reach the other.
/// </summary>
public sealed partial class OnlineLink
{
    private const string Requests = "rest/v1/esti_remote";

    /// <summary>Leaves a request and waits for the office server's answer. The request is removed either way.</summary>
    public async Task<byte[]?> Ask(string action, string project, byte[]? upload = null, TimeSpan? wait = null, TimeSpan? every = null)
    {
        if (upload is { Length: > MaximumFile }) throw new ArgumentException("A project over 20 MB cannot be sent online.");
        var id = Guid.NewGuid();
        using (var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, Requests))
        {
            Content = JsonContent.Create(new
            {
                id, party = email, action, project, computer = Environment.MachineName,
                content = upload is null ? "" : Convert.ToBase64String(upload)
            })
        })
        {
            request.Headers.Add("Prefer", "return=minimal");
            using var sent = await Send(request);
        }
        var until = DateTime.UtcNow + (wait ?? TimeSpan.FromMinutes(2));
        try
        {
            while (true)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, $"{Requests}?select=status,message,content&id=eq.{id}"));
                using var reply = await Send(request);
                if (reply.RootElement.GetArrayLength() == 0) throw new InvalidOperationException("The request is no longer online. Try again.");
                var row = reply.RootElement[0];
                var status = Text(row, "status");
                if (status == "refused") throw new InvalidOperationException(Text(row, "message"));
                if (status == "done") return Bytes(Text(row, "content"));
                if (DateTime.UtcNow > until)
                    throw new InvalidOperationException("The office server did not answer. Check that it is on and answering remote users, then try again.");
                await Task.Delay(every ?? TimeSpan.FromSeconds(3));
            }
        }
        finally { await Forget(id); }
    }

    public async Task<IReadOnlyList<RemoteRequest>> PendingRequests()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address,
            $"{Requests}?select=id,party,action,project,computer,created_at&status=eq.pending&order=created_at.asc&limit=20"));
        using var reply = await Send(request);
        try { return reply.RootElement.Deserialize<RemoteRequest[]>() ?? []; }
        catch (JsonException error) { throw new InvalidOperationException("The online database answered in an unexpected form. Run the current setup script.", error); }
    }

    /// <summary>Takes a waiting request so it is answered once, and returns the file sent with it. False when it was withdrawn.</summary>
    public async Task<(bool Taken, byte[]? Content)> Claim(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, new Uri(address, $"{Requests}?id=eq.{id}&status=eq.pending&select=content"))
            { Content = JsonContent.Create(new { status = "working" }) };
        request.Headers.Add("Prefer", "return=representation");
        using var reply = await Send(request);
        return reply.RootElement.GetArrayLength() == 0 ? (false, null) : (true, Bytes(Text(reply.RootElement[0], "content")));
    }

    public async Task Answer(Guid id, string refusal, byte[]? content)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, new Uri(address, $"{Requests}?id=eq.{id}"))
        {
            Content = JsonContent.Create(new
            {
                status = refusal.Length == 0 ? "done" : "refused", message = refusal,
                content = content is null ? "" : Convert.ToBase64String(content)
            })
        };
        request.Headers.Add("Prefer", "return=minimal");
        using var reply = await Send(request);
    }

    public async Task Forget(Guid id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, new Uri(address, $"{Requests}?id=eq.{id}"));
        using var reply = await Send(request);
    }

    private static string Text(JsonElement row, string name) => row.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    private static byte[]? Bytes(string content)
    {
        try { return content.Length == 0 ? null : Convert.FromBase64String(content); }
        catch (FormatException error) { throw new InvalidDataException("The file received is damaged.", error); }
    }
}
