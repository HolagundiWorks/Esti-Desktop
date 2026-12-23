using System.Globalization;
using System.Text.Json.Serialization;

namespace Esti.Domain;

public enum AdditionalWorkStatus { Draft, Submitted, Checked, Approved, Rejected }

/// <summary>
/// One item of additional work. A negative quantity omits agreed work. The office may check a different quantity or rate,
/// or refuse the line, without altering what the contractor asked for.
/// </summary>
public sealed record AdditionalWorkLine(string SourceId, string Code, string Specification, string Unit, decimal Quantity, decimal Rate)
{
    public string Measurement { get; init; } = "";
    public decimal? CheckedQuantity { get; init; }
    public decimal? CheckedRate { get; init; }
    public bool Refused { get; init; }
    public string Remark { get; init; } = "";

    [JsonIgnore] public decimal AcceptedQuantity => Refused ? 0 : CheckedQuantity ?? Quantity;
    [JsonIgnore] public decimal AcceptedRate => CheckedRate ?? Rate;
    [JsonIgnore] public decimal Amount => MoneyRounding.Round(AcceptedQuantity * AcceptedRate);
}

/// <summary>
/// A request to add to, or omit from, a contractor's agreed work: raised by the contractor, checked by the office and
/// approved by the client. Only approved work reaches a running bill.
/// </summary>
public sealed record AdditionalWork(string Id, int Number, string Contractor, string Date, string Subject, string Reason,
    string Instruction, IReadOnlyList<AdditionalWorkLine> Lines)
{
    public const int MaximumPerProject = 2_000;
    public const int MaximumLines = 500;

    public AdditionalWorkStatus Status { get; init; }
    public string CheckedBy { get; init; } = "";
    public string CheckRemarks { get; init; } = "";
    public string ClientName { get; init; } = "";
    public string ClientDate { get; init; } = "";
    public string ClientReference { get; init; } = "";
    /// <summary>How the last imported file arrived: who signed it, or that it was unsigned.</summary>
    public string FileSource { get; init; } = "";

    [JsonIgnore] public string Reference => $"AW-{Number:0000}";
    [JsonIgnore] public decimal Amount => Lines.Sum(line => line.Amount);

    public AdditionalWork Submit() => Status is AdditionalWorkStatus.Draft
        ? Lines.Count > 0 ? this with { Status = AdditionalWorkStatus.Submitted }
            : throw new InvalidOperationException("Add at least one item before submitting.")
        : throw new InvalidOperationException($"{Reference} has already been submitted.");

    public AdditionalWork Check(string by, string remarks) =>
        Status is not (AdditionalWorkStatus.Submitted or AdditionalWorkStatus.Checked)
            ? throw new InvalidOperationException("Only submitted work can be checked.")
            : string.IsNullOrWhiteSpace(by) ? throw new ArgumentException("Enter who checked it.")
            : this with { Status = AdditionalWorkStatus.Checked, CheckedBy = by.Trim(), CheckRemarks = remarks.Trim() };

    public AdditionalWork Decide(bool approve, string name, string date, string reference)
    {
        if (Status != AdditionalWorkStatus.Checked) throw new InvalidOperationException("Check the work before recording the client's decision.");
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(reference))
            throw new ArgumentException("Enter who at the client decided, and the letter or reference.");
        if (!IsDate(date.Trim())) throw new ArgumentException("Enter the decision date as year-month-day.");
        return this with
        {
            Status = approve ? AdditionalWorkStatus.Approved : AdditionalWorkStatus.Rejected,
            ClientName = name.Trim(), ClientDate = date.Trim(), ClientReference = reference.Trim()
        };
    }

    /// <summary>
    /// The request to keep when a file arrives for one already held (<paramref name="held"/>), or not yet held. The office
    /// takes a contractor's submission; the contractor takes the office's decision on what they submitted.
    /// </summary>
    public static AdditionalWork Receive(AdditionalWork? held, AdditionalWork file, bool contractor)
    {
        if (contractor)
        {
            if (held is null) throw new InvalidOperationException($"{file.Reference} was not raised in this project.");
            if (file.Status < AdditionalWorkStatus.Checked) throw new InvalidOperationException("The file holds no decision yet.");
            return held.Status is AdditionalWorkStatus.Submitted or AdditionalWorkStatus.Checked ? file
                : throw new InvalidOperationException($"{held.Reference} is {held.Status.ToString().ToLowerInvariant()} and takes no decision.");
        }
        if (file.Status != AdditionalWorkStatus.Submitted) throw new InvalidOperationException("The file is not a submission to check.");
        return held is null || held.Status == AdditionalWorkStatus.Submitted ? file
            : throw new InvalidOperationException($"{held.Reference} has already been checked.");
    }

    /// <summary>The agreement as it stands with the contractor's approved additional work: what a running bill may measure.</summary>
    public static AgreementSchedule Apply(AgreementSchedule agreement, IEnumerable<AdditionalWork>? requests)
    {
        var approved = (requests ?? []).Where(item => item.Status == AdditionalWorkStatus.Approved
            && item.Contractor.Equals(agreement.Contractor, StringComparison.OrdinalIgnoreCase)).OrderBy(item => item.Number).ToArray();
        if (approved.Length == 0) return agreement;
        var works = agreement.Works.ToList();
        foreach (var request in approved)
            foreach (var line in request.Lines.Where(line => line.AcceptedQuantity != 0))
            {
                var at = works.FindIndex(work => work.SourceId == line.SourceId);
                if (at < 0 && line.Code.Length > 0)
                    at = works.FindIndex(work => work.Code.Equals(line.Code, StringComparison.OrdinalIgnoreCase) && work.Unit == line.Unit);
                if (at >= 0)
                {
                    // Where no quantity was agreed there is nothing to add to.
                    if (works[at].Quantity is { } quantity) works[at] = works[at] with { Quantity = quantity + line.AcceptedQuantity };
                }
                else if (line.AcceptedQuantity > 0)
                    works.Add(new AgreementWork(line.SourceId, line.Code, line.Specification, line.Unit, request.Reference, [], null, line.AcceptedRate)
                    {
                        Quantity = line.AcceptedQuantity, Additional = true, Reference = $"{request.Reference} · {request.ClientReference}"
                    });
            }
        return agreement with { Works = works };
    }

    private static bool IsDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public static IReadOnlyList<AdditionalWork>? Validate(IReadOnlyList<AdditionalWork>? entries)
    {
        if (entries is null) return null;
        if (entries.Count > MaximumPerProject) throw new ArgumentException($"A project may have up to {MaximumPerProject:N0} additional work requests.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var numbers = new HashSet<(string, int)>();
        foreach (var entry in entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Id) || !ids.Add(entry.Id) || entry.Number < 1
                || string.IsNullOrWhiteSpace(entry.Contractor) || !numbers.Add((entry.Contractor.ToUpperInvariant(), entry.Number)))
                throw new ArgumentException("Each additional work request needs a contractor and its own number.");
            if (!IsDate(entry.Date)) throw new ArgumentException("Enter the date as year-month-day.");
            if (string.IsNullOrWhiteSpace(entry.Subject) || string.IsNullOrWhiteSpace(entry.Reason))
                throw new ArgumentException("Enter the subject and the reason.");
            if (!Enum.IsDefined(entry.Status) || entry.Lines is null || entry.Lines.Count > MaximumLines
                || entry.Lines.Any(line => line is null || string.IsNullOrWhiteSpace(line.SourceId) || string.IsNullOrWhiteSpace(line.Specification)
                    || string.IsNullOrWhiteSpace(line.Unit) || line.Quantity == 0 || line.Rate < 0 || line.CheckedRate < 0))
                throw new ArgumentException("Each item needs a description, unit, quantity and a rate of zero or more.");
        }
        return entries;
    }
}
