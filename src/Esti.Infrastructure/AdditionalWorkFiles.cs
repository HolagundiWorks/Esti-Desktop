using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>The .estiwork file that carries an additional work request to the office and its decision back.</summary>
public static class AdditionalWorkFiles
{
    public const string Extension = ".estiwork";
    private const string Format = "esti-additional-work-1";

    private sealed record WorkFile(string Format, string ProjectCode, AdditionalWork Work);

    public static void Write(string path, string projectCode, AdditionalWork work)
    {
        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporary, JsonSerializer.SerializeToUtf8Bytes(new WorkFile(Format, projectCode, work)));
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    /// <summary>Reads a file for the project with this code; a file for another project is refused.</summary>
    public static AdditionalWork Read(string path, string projectCode)
    {
        if (new FileInfo(path).Length > TenderFiles.MaximumBytes) throw new InvalidDataException("The file exceeds 16 MiB.");
        WorkFile? file;
        try { file = JsonSerializer.Deserialize<WorkFile>(File.ReadAllBytes(path)); }
        catch (JsonException error) { throw new InvalidDataException("The file is not a readable additional work file.", error); }
        if (file is not { Format: Format, Work: not null }) throw new InvalidDataException("This is not an ESTI additional work file.");
        if (!string.Equals(file.ProjectCode, projectCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"This file is for project {file.ProjectCode}, not {projectCode}.");
        AdditionalWork.Validate([file.Work]);
        return file.Work;
    }
}
