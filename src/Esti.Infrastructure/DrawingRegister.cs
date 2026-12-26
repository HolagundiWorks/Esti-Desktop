using System.Text.Json;
using Esti.Domain;
using Esti.Infrastructure.Reports;

namespace Esti.Infrastructure;

/// <summary>A sheet of the drawing tree, as ARTO Sheets keeps it.</summary>
public sealed record RegisteredSheet(string Number, string Title, string Group, string Revision, string Date)
{
    /// <summary>The transmittals that carried this revision, such as TR-0002.</summary>
    public string SentIn { get; init; } = "";
}

/// <param name="Files">A PDF for each of <paramref name="Sheets"/>, in that order, then the whole set.</param>
public sealed record SheetIssue(string Revision, string Date, IReadOnlyList<string> Sheets, string Folder, IReadOnlyList<string> Files);

/// <summary>What was written for a transmittal, and the listed drawings that had no PDF to go with them.</summary>
public sealed record TransmittalPackage(string Folder, string Cover, int Drawings, IReadOnlyList<string> Missing);

/// <summary>
/// ARTO's view of the drawing tree. ARTO Sheets makes the sheets and issues them; ARTO reads them from the drawing
/// database, opens the issued PDFs where they lie in the project folder, and sends them with a transmittal.
/// </summary>
public sealed class DrawingRegister
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
    private sealed record Revision(string Code, string Date);
    private sealed record SheetRow(string Number, string Title, string? Group, IReadOnlyList<Revision>? Revisions);

    public string Folder { get; }
    public IReadOnlyList<RegisteredSheet> Sheets { get; }
    public IReadOnlyList<SheetIssue> Issues { get; }

    private DrawingRegister(string folder, IReadOnlyList<RegisteredSheet> sheets, IReadOnlyList<SheetIssue> issues) =>
        (Folder, Sheets, Issues) = (folder, sheets, issues);

    /// <param name="database">The drawing database in the project folder.</param>
    public static DrawingRegister Read(string database, IReadOnlyList<Transmittal>? transmittals = null)
    {
        using var db = DrawingDatabase.Connect(database);
        using var transaction = db.BeginTransaction();
        var rows = DrawingDatabase.Read(db, transaction);
        IEnumerable<T> Of<T>(string section) => rows.Where(r => r.Key.StartsWith(section, StringComparison.Ordinal))
            .OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => JsonSerializer.Deserialize<T>(r.Value, Options)
                ?? throw new InvalidDataException("A row of the drawing database is empty."));
        try
        {
            var sheets = Of<SheetRow>("sheet/").Where(s => !string.IsNullOrWhiteSpace(s.Number)).Select(s =>
            {
                var latest = s.Revisions is { Count: > 0 } all ? all[^1] : new Revision("", "");
                var sent = (transmittals ?? []).Where(t => t.Direction == "Sent" && t.Documents.Any(d => Same(d.Reference, s.Number)
                    && Same(d.Revision, latest.Code))).Select(t => t.Reference);
                return new RegisteredSheet(s.Number, s.Title ?? "", s.Group ?? "", latest.Code ?? "", latest.Date ?? "") { SentIn = string.Join(", ", sent) };
            }).OrderBy(s => s.Group, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Number, StringComparer.OrdinalIgnoreCase).ToList();
            var issues = Of<SheetIssue>("issue/").Where(i => i.Sheets is not null && i.Files is not null && i.Folder is not null).ToList();
            return new(Path.GetDirectoryName(Path.GetFullPath(database))!, sheets, issues);
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("The drawing database holds something ARTO cannot read. " + error.Message, error);
        }
    }

    private static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The PDF issued for a sheet at a revision, when it is still there. The row is checked, since it could say
    /// anything: only a PDF inside the project folder is given.
    /// </summary>
    public string? Pdf(string number, string revision)
    {
        foreach (var issue in Issues.Reverse().Where(i => Same(i.Revision, revision)))
        {
            var index = issue.Sheets.ToList().FindIndex(s => Same(s, number));
            if (index < 0 || index >= issue.Files.Count) continue;
            var file = issue.Files[index];
            if (file is null || Path.GetFileName(file) != file || !file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) continue;
            var path = Path.GetFullPath(Path.Combine(Folder, issue.Folder, file));
            if (path.StartsWith(Folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                && File.Exists(path)) return path;
        }
        return null;
    }

    /// <summary>
    /// Writes the transmittal and copies of the drawings it lists into Transmittals\TR-0001 in the project folder, so
    /// what was sent stays as it was sent. A package is never written over.
    /// </summary>
    public TransmittalPackage Send(Transmittal transmittal, ReportDocument cover)
    {
        var drawings = new List<string>();
        var missing = new List<string>();
        foreach (var document in transmittal.Documents)
        {
            if (Pdf(document.Reference, document.Revision) is { } file) drawings.Add(file);
            // Only a sheet of the tree is expected to have a file; other documents travel as they are.
            else if (Sheets.Any(s => Same(s.Number, document.Reference))) missing.Add($"{document.Reference} {document.Revision}".Trim());
        }

        var parent = Path.Combine(Folder, "Transmittals");
        Directory.CreateDirectory(parent);
        var target = Path.Combine(parent, transmittal.Reference);
        for (var i = 2; Directory.Exists(target); i++) target = Path.Combine(parent, $"{transmittal.Reference} ({i})");
        // Built aside and moved into place, so a failure leaves nothing half made.
        var making = Path.Combine(parent, "." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(making);
        var name = transmittal.Reference + " transmittal.pdf";
        try
        {
            ReportWriter.Write(Path.Combine(making, name), cover);
            foreach (var file in drawings.Distinct(StringComparer.OrdinalIgnoreCase))
                File.Copy(file, Path.Combine(making, Path.GetFileName(file)));
            Directory.Move(making, target);
        }
        catch
        {
            Directory.Delete(making, true);
            throw;
        }
        return new(target, Path.Combine(target, name), drawings.Count, missing);
    }
}
