using System.Text.Json;

namespace Esti.Infrastructure;

/// <summary>
/// A company as ARTO keeps it: one folder with the company's profile, rates and numbering, and the list of its projects.
/// Projects stay separate .esti files; those in the projects folder belong to the company, and others are listed by path.
/// </summary>
public sealed class CompanyWorkspace(string folder, string projectsFolder)
{
    public const string ListFile = "company-projects.json";
    private const string Extension = ".esti";

    private sealed record Listing(string[] Added, string[] Removed);

    public string Folder { get; } = Path.GetFullPath(folder);
    public string ProjectsFolder { get; } = Path.GetFullPath(projectsFolder);
    private string ListPath => Path.Combine(Folder, ListFile);

    public static bool IsCompany(string folder) =>
        File.Exists(Path.Combine(folder, ListFile)) || File.Exists(Path.Combine(folder, "office.json"));

    /// <summary>Starts the project list. An existing list is left as it is.</summary>
    public void Create(IEnumerable<string>? projects = null)
    {
        if (File.Exists(ListPath)) return;
        Write(new((projects ?? []).Select(Stored).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), []));
    }

    /// <summary>Every project of the company, including listed ones whose file is missing.</summary>
    public IReadOnlyList<string> Projects()
    {
        var list = Read();
        var found = Directory.Exists(ProjectsFolder)
            ? Directory.EnumerateFiles(ProjectsFolder, "*" + Extension)
                // The pattern also matches longer extensions that start the same way, such as .estibid.
                .Where(file => Path.GetExtension(file).Equals(Extension, StringComparison.OrdinalIgnoreCase))
            : [];
        var removed = list.Removed.Select(Full).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return list.Added.Select(Full).Concat(found).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(file => !removed.Contains(file)).ToArray();
    }

    public void Add(string project)
    {
        var list = Read();
        var stored = Stored(project);
        Write(new([.. list.Added.Where(item => !Same(item, stored)), stored], list.Removed.Where(item => !Same(item, stored)).ToArray()));
    }

    /// <summary>Takes a project off the company's list. Its file is not touched.</summary>
    public void Remove(string project)
    {
        var list = Read();
        var stored = Stored(project);
        Write(new(list.Added.Where(item => !Same(item, stored)).ToArray(), [.. list.Removed.Where(item => !Same(item, stored)), stored]));
    }

    /// <summary>A file for a new project in the projects folder that no other project has.</summary>
    public string NewProjectPath(params string[] parts)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var name = new string(string.Join(" ", parts.Where(part => !string.IsNullOrWhiteSpace(part)))
            .Select(c => invalid.Contains(c) ? '-' : c).Take(100).ToArray()).Trim().TrimEnd('.');
        if (name.Length == 0) name = "Project";
        Directory.CreateDirectory(ProjectsFolder);
        var path = Path.Combine(ProjectsFolder, name + Extension);
        for (var number = 2; File.Exists(path); number++) path = Path.Combine(ProjectsFolder, $"{name} ({number}){Extension}");
        return path;
    }

    private static bool Same(string left, string right) => left.Equals(right, StringComparison.OrdinalIgnoreCase);

    // Paths inside the company folder are stored relative to it, so the folder can be moved or copied.
    private string Stored(string path)
    {
        var relative = Path.GetRelativePath(Folder, Path.GetFullPath(path));
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? Path.GetFullPath(path) : relative;
    }

    private string Full(string stored) => Path.GetFullPath(stored, Folder);

    private Listing Read()
    {
        if (!File.Exists(ListPath)) return new([], []);
        var list = JsonData.Read<Listing>(ListPath, "company project list");
        return list is { Added: not null, Removed: not null } && list.Added.Concat(list.Removed).All(item => !string.IsNullOrWhiteSpace(item))
            ? list : throw new InvalidDataException($"The company project list file is damaged and was left as it is: {ListPath}");
    }

    private void Write(Listing list)
    {
        Directory.CreateDirectory(Folder);
        var temporary = $"{ListPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(list));
            File.Move(temporary, ListPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
