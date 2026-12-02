using System.IO;
using System.Text.Json;

namespace Esti.Infrastructure;

public sealed record OfficeContact(string Name, string Contact = "", string Email = "", string Phone = "",
    string Address = "", string Reference = "", string Registration = "");

public sealed record OfficeProfile(OfficeContact Company, string[] Engineers, OfficeContact[] Clients,
    OfficeContact[] Contractors)
{
    public static OfficeProfile Empty { get; } = new(new(""), [], [], []);
}

public sealed class OfficeDirectory(string? path = null)
{
    public OfficeProfile Read()
    {
        if (path is null || !File.Exists(path)) return OfficeProfile.Empty;
        var profile = JsonSerializer.Deserialize<OfficeProfile>(File.ReadAllText(path));
        if (profile?.Company?.Name is null ||
            profile.Engineers is null || profile.Engineers.Any(string.IsNullOrWhiteSpace) ||
            !ValidContacts(profile.Clients) || !ValidContacts(profile.Contractors))
            throw new InvalidDataException("The office directory contains invalid or missing records.");
        return profile;
    }

    private static bool ValidContacts(OfficeContact[]? contacts) =>
        contacts is not null && contacts.All(contact => !string.IsNullOrWhiteSpace(contact?.Name));

    public void Save(OfficeProfile value)
    {
        if (path is null) throw new InvalidOperationException("Office storage is unavailable.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(value));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}
