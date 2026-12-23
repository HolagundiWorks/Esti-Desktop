using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>The .estiwork file that carries an additional work request to the office and its decision back.</summary>
public static class AdditionalWorkFiles
{
    public const string Extension = ".estiwork";
    private const string Format = "esti-additional-work-1";

    private sealed record WorkFile(string Format, string ProjectCode, AdditionalWork Work);

    public static void Write(string path, string projectCode, AdditionalWork work, CompanyKey? signer = null) =>
        SignedFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(new WorkFile(Format, projectCode, work with { FileSource = "" })), signer);

    public static AdditionalWork Read(string path, string projectCode) => Read(path, projectCode, out _);

    /// <summary>Reads a file for the project with this code; a file for another project is refused.
    /// <paramref name="signer"/> is null for an unsigned file.</summary>
    public static AdditionalWork Read(string path, string projectCode, out FileSigner? signer)
    {
        (var content, signer) = SignedFile.Read(path);
        WorkFile? file;
        try { file = JsonSerializer.Deserialize<WorkFile>(content); }
        catch (JsonException error) { throw new InvalidDataException("The file is not a readable additional work file.", error); }
        if (file is not { Format: Format, Work: not null }) throw new InvalidDataException("This is not an ESTI additional work file.");
        if (!string.Equals(file.ProjectCode, projectCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"This file is for project {file.ProjectCode}, not {projectCode}.");
        AdditionalWork.Validate([file.Work]);
        return file.Work;
    }
}
