using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Esti.Infrastructure;

/// <summary>A project kept in the database, and who has it checked out.</summary>
public sealed record SharedProject(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("revision")] int Revision,
    [property: JsonPropertyName("held_by")] string? HeldBy,
    [property: JsonPropertyName("held_on")] string? HeldOn);

/// <summary>A staff member listed in the database, by email and role.</summary>
public sealed record StaffMember(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("role")] string Role)
{
    [JsonIgnore]
    public UserRole? Level => Enum.TryParse<UserRole>(Role, ignoreCase: true, out var level) ? level : null;
}

/// <summary>
/// Shared projects and the staff who may use them. The database enforces one holder at a time, so two PCs cannot
/// overwrite each other, and keeps the previous version of every check-in.
/// </summary>
public sealed partial class OnlineLink
{
    private const string Projects = "rest/v1/esti_project";
    private const string StaffTable = "rest/v1/esti_staff";

    /// <summary>Set by sign-in. Null for a contractor, who only exchanges documents.</summary>
    public UserRole? Role { get; private set; }
    public bool IsStaff => Role is not null;
    public bool CanEdit => Role >= UserRole.Estimator;
    public bool CanManage => Role >= UserRole.Manager;

    public string User => email;

    public async Task<IReadOnlyList<SharedProject>> SharedProjects()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(address, $"{Projects}?select=id,number,name,revision,held_by,held_on&order=number.asc&limit=1000"));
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

    /// <summary>Takes the project, unless someone else holds it, and returns its file and revision.</summary>
    public async Task<(byte[] Content, int Revision)> CheckOut(string id)
    {
        var free = Uri.EscapeDataString($"(held_by.is.null,held_by.eq.\"{email}\")");
        var row = await Change($"id=eq.{Uri.EscapeDataString(id)}&or={free}&select=content,revision",
            new { held_by = email, held_on = Environment.MachineName })
            ?? throw new InvalidOperationException("Someone else has that project checked out.");
        return File_(row);
    }

    /// <summary>The project as it is now, to read. It is not checked out.</summary>
    public async Task<(byte[] Content, int Revision)> Read(string id)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(address, $"{Projects}?select=content,revision&id=eq.{Uri.EscapeDataString(id)}"));
        using var reply = await Send(request);
        return reply.RootElement.GetArrayLength() == 0 ? throw new InvalidOperationException("That project is no longer shared.")
            : File_(reply.RootElement[0]);
    }

    /// <param name="revision">The revision this copy was taken from. An older one is refused.</param>
    public async Task CheckIn(string id, string number, string name, byte[] content, int revision)
    {
        Require(content);
        _ = await Change($"{Held(id)}&revision=eq.{revision}&select=id", new
            {
                number, name, content = Convert.ToBase64String(content), revision = revision + 1,
                held_by = (string?)null, held_on = (string?)null
            })
            ?? throw new InvalidOperationException("Not checked in: the shared project changed since you took this copy, or you no "
                + "longer hold it. Your copy is kept. Release it, check out again and repeat your changes.");
    }

    private static (byte[] Content, int Revision) File_(JsonElement row)
    {
        try { return (Convert.FromBase64String(row.GetProperty("content").GetString() ?? ""), row.GetProperty("revision").GetInt32()); }
        catch (FormatException error) { throw new InvalidDataException("That project is damaged in the database.", error); }
    }

    /// <summary>Frees a project without changing it. The office may free anyone's.</summary>
    public async Task Release(string id)
    {
        var filter = CanManage ? $"id=eq.{Uri.EscapeDataString(id)}" : Held(id);
        _ = await Change($"{filter}&select=id", new { held_by = (string?)null, held_on = (string?)null })
            ?? throw new InvalidOperationException("You do not have this project checked out.");
    }

    public async Task<IReadOnlyList<StaffMember>> Staff()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, $"{StaffTable}?select=email,role&order=email.asc"));
        using var reply = await Send(request);
        return reply.RootElement.Deserialize<StaffMember[]>() ?? [];
    }

    /// <summary>Adds a staff member, or changes the role of one already listed.</summary>
    public async Task SetStaff(string person, UserRole role)
    {
        if (role == UserRole.Administrator) throw new ArgumentException("The setup script names the administrator.");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(address, $"{StaffTable}?on_conflict=email"))
            { Content = JsonContent.Create(new { email = Email(person), role = role.ToString().ToLowerInvariant() }) };
        request.Headers.Add("Prefer", "resolution=merge-duplicates,return=minimal");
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
