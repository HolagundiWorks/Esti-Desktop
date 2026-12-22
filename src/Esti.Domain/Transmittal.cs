using System.Globalization;

namespace Esti.Domain;

public sealed record TransmittalDocument(string Reference, string Title, string Revision, int Copies);

/// <summary>A record of documents sent to, or received from, another party on a project.</summary>
public sealed record Transmittal(string Id, int Number, string Date, string Direction, string Party, string Attention,
    string Method, string Purpose, string Subject, string Remarks, IReadOnlyList<TransmittalDocument> Documents)
{
    public const int MaximumPerProject = 5_000;
    public const int MaximumDocuments = 200;
    public static IReadOnlyList<string> Directions { get; } = ["Sent", "Received"];
    public static IReadOnlyList<string> Methods { get; } = ["By hand", "Courier", "Post", "Email", "Online portal"];
    public static IReadOnlyList<string> Purposes { get; } = ["For approval", "For information", "For construction", "For tender",
        "For record", "For payment"];

    /// <summary>Who signed for the documents, and when. Both are empty until acknowledged.</summary>
    public string AcknowledgedBy { get; init; } = "";
    public string AcknowledgedDate { get; init; } = "";

    [System.Text.Json.Serialization.JsonIgnore]
    public string Reference => $"TR-{Number:0000}";

    private static bool IsDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public static IReadOnlyList<Transmittal>? Validate(IReadOnlyList<Transmittal>? entries)
    {
        if (entries is null) return null;
        if (entries.Count > MaximumPerProject) throw new ArgumentException($"A project may have up to {MaximumPerProject:N0} transmittals.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var numbers = new HashSet<int>();
        return entries.Select(entry =>
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || !ids.Add(entry.Id) || entry.Number < 1 || !numbers.Add(entry.Number))
                throw new ArgumentException("Each transmittal needs its own number.");
            var value = entry with
            {
                Date = entry.Date?.Trim() ?? "", Party = entry.Party?.Trim() ?? "", Attention = entry.Attention?.Trim() ?? "",
                Subject = entry.Subject?.Trim() ?? "", Remarks = entry.Remarks?.Trim() ?? "",
                AcknowledgedBy = entry.AcknowledgedBy?.Trim() ?? "", AcknowledgedDate = entry.AcknowledgedDate?.Trim() ?? "",
                Documents = (entry.Documents ?? []).Select(document => document with
                {
                    Reference = document.Reference?.Trim() ?? "", Title = document.Title?.Trim() ?? "",
                    Revision = document.Revision?.Trim() ?? ""
                }).ToArray()
            };
            if (!IsDate(value.Date)) throw new ArgumentException("Enter the date as year-month-day, for example 2026-12-22.");
            if (!Directions.Contains(value.Direction) || !Methods.Contains(value.Method) || !Purposes.Contains(value.Purpose))
                throw new ArgumentException("Choose the direction, method and purpose from their lists.");
            if (value.Party.Length == 0 || value.Subject.Length == 0) throw new ArgumentException("Enter the party and the subject.");
            if (value.Documents.Count is 0 or > MaximumDocuments ||
                value.Documents.Any(document => document.Title.Length == 0 || document.Copies < 1))
                throw new ArgumentException($"List 1 to {MaximumDocuments} documents, each with a title and at least one copy.");
            if (value.AcknowledgedDate.Length > 0 && (!IsDate(value.AcknowledgedDate) ||
                string.CompareOrdinal(value.AcknowledgedDate, value.Date) < 0))
                throw new ArgumentException("Enter an acknowledgement date on or after the transmittal date.");
            return value;
        }).ToArray();
    }
}
