using System.Text.Json;
using Esti.Domain;

namespace Esti.Infrastructure;

/// <summary>A running bill as its sender priced it.</summary>
public sealed record RunningBillFile(string Format, string ProjectCode, RaBill Bill, IReadOnlyList<BillLine> Lines);

/// <summary>The .estibill file that carries a contractor's running bill and its measurements to the office.</summary>
public static class RunningBillFiles
{
    public const string Extension = ".estibill";
    private const string Format = "esti-running-bill-1";
    private const int MaximumLines = 5_000;

    public static void Write(string path, string projectCode, RaBill bill, IReadOnlyList<BillLine> lines, CompanyKey? signer = null) =>
        SignedFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(new RunningBillFile(Format, projectCode, bill, lines)), signer);

    /// <summary>Reads a bill for the project with this code; a bill for another project is refused.</summary>
    public static (RunningBillFile File, FileSigner? Signer) Read(string path, string projectCode)
    {
        var (content, signer) = SignedFile.Read(path);
        RunningBillFile? file;
        try { file = JsonSerializer.Deserialize<RunningBillFile>(content); }
        catch (JsonException error) { throw new InvalidDataException("The file is not a readable running bill.", error); }
        if (file is not { Format: Format, Bill: not null, Lines: not null }) throw new InvalidDataException("This is not an ESTI running bill file.");
        var bill = file.Bill;
        if (string.IsNullOrWhiteSpace(bill.Contractor) || bill.BillDate is null || bill.Items is not { Count: <= MaximumLines }
            || file.Lines.Count > MaximumLines || file.Lines.Any(line => line?.SourceId is null || line.Specification is null || line.Unit is null)
            || bill.Items.Any(item => item?.SourceId is null || item.Template is null || item.Rows is null)
            || bill.Items.Select(item => item.SourceId).Distinct().Count() != bill.Items.Count)
            throw new InvalidDataException("The running bill in this file is damaged.");
        if (!string.Equals(file.ProjectCode, projectCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"This bill is for project {file.ProjectCode}, not {projectCode}.");
        return (file, signer);
    }
}
