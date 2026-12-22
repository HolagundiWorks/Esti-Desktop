using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Esti.Infrastructure;

/// <summary>A project kept in the database, and who has it checked out.</summary>
public sealed record SharedProject(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("held_by")] string? HeldBy,
    [property: JsonPropertyName("held_on")] string? HeldOn);

/// <summary>
/// Shared projects and the staff who may use them. The database enforces one holder at a time, so two PCs cannot
/// overwrite each other, and keeps the previous version of every check-in.
/// </summary>
public sealed partial class OnlineLink
{
    private const string Projects = "rest/v1/esti_project";
    private const string StaffTable = "rest/v1/esti_staff";

    /// <summary>True after sign-in for the office and for the people it lists as staff.</summary>
    public bool IsStaff { get; private set; }

    public string User => email;

    public async Task<IReadOnlyList<SharedProject>> SharedProjects()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(address, $"{Projects}?select=id,number,name,held_by,held_on&order=number.asc&limit=1000"));
        using var reply = await Send(request);
        try { return reply.RootElement.Deserialize<SharedProject[]>() ?? []; }
        catch (JsonException error) { throw new InvalidOperationException("The database answered in an unexpected form. Run the current setup script.", error); }
    }

    public async Task AddProject(string id, string number, string name, byte[] content)
    {
        Require(content);
        if ((await SharedProjects()).Any(item => item.Id == id))
            throw new InvalidOperationException("That project is already shared. Check it out to change it.");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, Projects))
            { Content = JsonContent.Create(new { id, number, name, content = Convert.ToBase64String(content) }) };
        request.Headers.Add("Prefer", "return=minimal");
        using var reply = await Send(request);
    }

    /// <summary>Takes the project, unless someone else holds it, and returns its file.</summary>
    public async Task<byte[]> CheckOut(string id)
    {
        var free = Uri.EscapeDataString($"(held_by.is.null,held_by.eq.\"{email}\")");
        var row = await Change($"id=eq.{Uri.EscapeDataString(id)}&or={free}&select=content",
            new { held_by = email, held_on = Environment.MachineName })
            ?? throw new InvalidOperationException("Someone else has that project checked out.");
        try { return Convert.FromBase64String(row.GetProperty("content").GetString() ?? ""); }
        catch (FormatException error) { throw new InvalidDataException("That project is damaged in the database.", error); }
    }

    public async Task CheckIn(string id, string number, string name, byte[] content)
    {
        Require(content);
        _ = await Change($"{Held(id)}&select=id",
            new { number, name, content = Convert.ToBase64String(content), held_by = (string?)null, held_on = (string?)null })
            ?? throw new InvalidOperationException("You do not have this project checked out.");
    }

    /// <summary>Frees a project without changing it. The office may free anyone's.</summary>
    public async Task Release(string id)
    {
        var filter = IsOffice ? $"id=eq.{Uri.EscapeDataString(id)}" : Held(id);
        _ = await Change($"{filter}&select=id", new { held_by = (string?)null, held_on = (string?)null })
            ?? throw new InvalidOperationException("You do not have this project checked out.");
    }

    public async Task<IReadOnlyList<string>> Staff()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, $"{StaffTable}?select=email&order=email.asc"));
        using var reply = await Send(request);
        return reply.RootElement.EnumerateArray().Select(row => row.GetProperty("email").GetString() ?? "").ToArray();
    }

    public async Task AddStaff(string person)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, StaffTable))
            { Content = JsonContent.Create(new { email = Email(person) }) };
        request.Headers.Add("Prefer", "return=minimal");
        using var reply = await Send(request);
    }

    public async Task RemoveStaff(string person)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete,
            new Uri(address, $"{StaffTable}?email=eq.{Uri.EscapeDataString(Email(person))}"));
        using var reply = await Send(request);
    }

    private string Held(string id) => $"id=eq.{Uri.EscapeDataString(id)}&held_by=eq.{Uri.EscapeDataString(email)}";

    // The first row changed, or null when the filter matched none.
    private async Task<JsonElement?> Change(string query, object values)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, new Uri(address, $"{Projects}?{query}"))
            { Content = JsonContent.Create(values) };
        request.Headers.Add("Prefer", "return=representation");
        using var reply = await Send(request);
        return reply.RootElement.GetArrayLength() == 0 ? null : reply.RootElement[0].Clone();
    }

    private static void Require(byte[] content)
    {
        if (content.Length == 0 || content.Length > MaximumFile) throw new ArgumentException("A shared project file can be up to 20 MB.");
    }
}
