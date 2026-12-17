using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

public sealed record ByloProjectDetails(string ProjectName, string ClientName, string Pid, string Ward,
    string Area, string City, string Village);

public sealed record ByloProjectFile(int Version, ByloProjectDetails Details, string Authority,
    Dictionary<string, ProjectZoningDraft> Forms)
{
    public const int CurrentVersion = 1;
    public const string Extension = ".bylo";
    private const int MaxFileSize = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static async Task<ByloProjectFile> LoadAsync(string path)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        if (stream.Length > MaxFileSize) throw new InvalidDataException("The BYLO project file exceeds 1 MB.");
        var project = await JsonSerializer.DeserializeAsync<ByloProjectFile>(stream, Json);
        if (project is not { Version: CurrentVersion, Details: not null, Authority: not null, Forms: not null }
            || project.Forms.Values.Any(form => form?.Values is null || form.Values.Values.Any(value => value is null)))
            throw new InvalidDataException("This BYLO project file is invalid or uses an unsupported version.");
        return project;
    }

    public async Task SaveAsync(string path)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(this, Json);
        if (bytes.Length > MaxFileSize) throw new InvalidDataException("The BYLO project file exceeds 1 MB.");
        path = Path.GetFullPath(path);
        var staging = Path.Combine(Path.GetDirectoryName(path)!, $".bylo-{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            {
                await stream.WriteAsync(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(staging, path, overwrite: true);
        }
        finally { File.Delete(staging); }
    }
}
