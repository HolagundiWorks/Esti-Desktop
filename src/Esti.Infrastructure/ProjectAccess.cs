using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>
/// Which users may reach a project through the office server. A project with no entry is open to everyone who signs in; one
/// with an entry only to the users named, and to administrators. It is kept by project identity, so it follows a project
/// that is renamed, moved or restored. It does not guard the files on the server PC.
/// </summary>
public sealed class ProjectAccess(string companyFolder)
{
    public const string FileName = "project-access.json";
    private static readonly Lock Changing = new();
    private readonly string path = Path.Combine(companyFolder, FileName);

    // A damaged file is an error, never an empty list, so it cannot open every project.
    public IReadOnlyDictionary<string, string[]> Read() => File.Exists(path)
        ? JsonData.Read<Dictionary<string, string[]>>(path, "project access") : new Dictionary<string, string[]>();

    public static bool Allows(IReadOnlyDictionary<string, string[]> access, string projectId, CompanyUser user) =>
        user.Administrator || !access.TryGetValue(projectId, out var users)
        || users.Contains(user.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Limits a project to these users. Null opens it to everyone; an empty list leaves only administrators.</summary>
    public void Set(string projectId, IReadOnlyList<string>? users) => Change(access =>
    {
        if (users is null) access.Remove(projectId);
        else access[projectId] = [.. users.Distinct(StringComparer.OrdinalIgnoreCase)];
    });

    /// <summary>Takes a user, or every user, out of the lists, so a later user of the same name does not gain their access.</summary>
    public void Forget(string? user = null)
    {
        if (!File.Exists(path)) return;
        Change(access =>
        {
            foreach (var id in access.Keys.ToArray())
                access[id] = user is null ? [] : [.. access[id].Where(name => !name.Equals(user, StringComparison.OrdinalIgnoreCase))];
        });
    }

    private void Change(Action<Dictionary<string, string[]>> change)
    {
        lock (Changing)
        {
            var access = new Dictionary<string, string[]>(Read());
            change(access);
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(access));
            File.Move(path + ".tmp", path, overwrite: true);
        }
    }
}
